import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Button, EmptyState, I18n, PageHead, Status, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionRuleView, ProtectionView, SecurityEventView } from '../api/models';
import { reloadEvery } from '../api/reload-every';
import { timeAgo } from '../api/time-ago';
import { routeLabel } from '../routes/route-label';
import { openDialog } from '../shell/open-dialog';
import { BanDialog, BanDialogData } from './ban-dialog';
import { EventChoice, EventDialog, EventDialogData } from './event-dialog';
import { ExceptionDialog, ExceptionDialogData } from './exception-dialog';
import { ProtectionBanners } from './protection-banners';
import { outcomeNames, outcomeTones, reasonText } from './protection-catalog';

export type EventFilter = 'all' | 'blocked' | 'wouldBlock' | 'allowed';

export interface EventRow {
  readonly event: SecurityEventView;
  readonly ago: string;
  readonly host: string;
  readonly why: string;
}

const blockedOutcomes = new Set(['blocked', 'banned', 'challenged']);

export function matchesFilter(event: SecurityEventView, filter: EventFilter): boolean {
  if (filter === 'all') {
    return true;
  }
  return filter === 'blocked' ? blockedOutcomes.has(event.outcome) : event.outcome === filter;
}

@Component({
  selector: 'ap-security-events',
  imports: [PageHead, ProtectionBanners, EmptyState, Status, Button, TranslatePipe],
  templateUrl: './security-events.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SecurityEvents {
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  protected readonly filters: readonly (readonly [EventFilter, string])[] = [
    ['all', 'All'],
    ['blocked', 'Blocked'],
    ['wouldBlock', 'Would block'],
    ['allowed', 'Allowed by exception'],
  ];
  protected readonly outcomeNames = outcomeNames;
  protected readonly outcomeTones = outcomeTones;
  protected readonly filter = signal<EventFilter>('all');
  protected readonly routeId = signal('');
  protected readonly reference = signal('');
  protected readonly events = httpResource<SecurityEventView[]>(() => this.api.query('protection.list-events'), { defaultValue: [] });
  protected readonly protection = httpResource<ProtectionView>(() => this.api.query('protection.get'));
  private readonly rules = httpResource<ProtectionRuleView[]>(() => this.api.query('protection.list-rules'), { defaultValue: [] });
  private readonly refresh = reloadEvery(this.events);
  protected readonly view = computed(() => (this.protection.hasValue() ? this.protection.value() : undefined));
  private readonly routeLabels = computed(() => new Map((this.view()?.routes ?? []).map((r) => [r.routeId, routeLabel(r)])));
  protected readonly routeChoices = computed(() => {
    const ids = new Set(this.events.value().map((e) => e.routeId).filter((id): id is string => id !== null));
    return [...ids].map((id) => ({ id, label: this.routeLabels().get(id) ?? id }));
  });
  protected readonly rows = computed<readonly EventRow[]>(() => {
    const reference = this.reference().trim().toLowerCase();
    const now = Date.now();
    return this.events
      .value()
      .filter((e) => matchesFilter(e, this.filter()) && (!this.routeId() || e.routeId === this.routeId()) && (!reference || e.reference === reference))
      .map((event) => ({
        event,
        ago: timeAgo(event.lastAt, now),
        host: event.routeId ? (this.routeLabels().get(event.routeId) ?? '–') : '–',
        why: this.why(event.reason),
      }));
  });
  protected readonly isFiltered = computed(() => this.filter() !== 'all' || !!this.routeId() || !!this.reference().trim());

  protected setRoute(event: Event): void {
    this.routeId.set((event.target as HTMLSelectElement).value);
  }

  protected setReference(event: Event): void {
    this.reference.set((event.target as HTMLInputElement).value);
  }

  protected async open(row: EventRow): Promise<void> {
    const view = this.view();
    const summary = view?.routes.find((r) => r.routeId === row.event.routeId);
    const choice = await openDialog<EventChoice, EventDialogData>(this.dialog, EventDialog, { event: row.event, why: row.why, route: summary ?? null, rules: this.rules.value() });
    if (choice === 'ban') {
      await this.ban(row.event.address);
      return;
    }
    if (choice === 'allow' && summary) {
      await this.allow(row.event, summary.routeId, routeLabel(summary));
    }
  }

  private async ban(address: string): Promise<void> {
    const banned = await openDialog<string, BanDialogData>(this.dialog, BanDialog, { address });
    if (banned) {
      this.toaster.show(this.i18n.t('{address} is blocked on every route, on every replica.', { address: banned }), { heading: this.i18n.t('Banned') });
    }
  }

  private async allow(event: SecurityEventView, routeId: string, label: string): Promise<void> {
    const data: ExceptionDialogData = { routeId, label, rules: this.rules.value(), skip: event.reason, path: event.visitorSupplied.path.split('?')[0], address: event.address };
    const added = await openDialog<boolean, ExceptionDialogData>(this.dialog, ExceptionDialog, data);
    if (added) {
      this.toaster.show(this.i18n.t('Matching requests to {route} skip it from now on, on every replica.', { route: label }), { heading: this.i18n.t('Exception added') });
    }
  }

  private why(reason: string): string {
    const text = reasonText(reason, this.rules.value());
    return this.i18n.t(text.text, { name: text.name ?? '' });
  }
}
