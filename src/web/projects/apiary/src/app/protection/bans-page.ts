import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ApiProblem, Banner, Button, Confirmer, EmptyState, ErrorMessages, I18n, Icon, PageHead, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Ban } from 'lucide';
import { Api } from '../api/api';
import { BanView, DenyEntryView, ProtectionRuleView, ProtectionView } from '../api/models';
import { reloadEvery } from '../api/reload-every';
import { timeAgo, utcDateTime } from '../api/time-ago';
import { Auth } from '../auth/auth';
import { WriteLock } from '../cluster/write-lock';
import { routeLabel } from '../routes/route-label';
import { openDialog } from '../shell/open-dialog';
import { BanDialog, BanDialogData } from './ban-dialog';
import { DenyDialog } from './deny-dialog';
import { reasonText } from './protection-catalog';

interface BanRow {
  readonly ban: BanView;
  readonly why: string;
  readonly detail: string;
  readonly seenOn: string;
  readonly ends: string;
}

interface DenyRow {
  readonly entry: DenyEntryView;
  readonly added: string;
  readonly ends: string;
}

const day = 24 * 60 * 60_000;

@Component({
  selector: 'ap-bans-page',
  imports: [PageHead, Banner, EmptyState, Button, Icon, WriteLock, TranslatePipe],
  templateUrl: './bans-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BansPage {
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly confirmer = inject(Confirmer);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly messages = inject(ErrorMessages);
  protected readonly auth = inject(Auth);
  protected readonly banIcon = Ban;
  protected readonly bans = httpResource<BanView[]>(() => this.api.query('protection.list-bans'), { defaultValue: [] });
  protected readonly denyList = httpResource<DenyEntryView[]>(() => this.api.query('protection.list-deny'), { defaultValue: [] });
  private readonly protection = httpResource<ProtectionView>(() => this.api.query('protection.get'));
  private readonly rules = httpResource<ProtectionRuleView[]>(() => this.api.query('protection.list-rules'), { defaultValue: [] });
  private readonly refresh = reloadEvery(this.bans);
  protected readonly isMonitoring = computed(() => this.protection.hasValue() && this.protection.value().mode === 'monitor');
  private readonly routeLabels = computed(() => new Map((this.protection.hasValue() ? this.protection.value().routes : []).map((r) => [r.routeId, routeLabel(r)])));
  protected readonly banRows = computed<readonly BanRow[]>(() => {
    const now = Date.now();
    return this.bans.value().map((ban) => ({
      ban,
      why: this.why(ban.reason),
      detail: this.detail(ban, now),
      seenOn: ban.routeId ? (this.routeLabels().get(ban.routeId) ?? '–') : this.i18n.t('All routes'),
      ends: this.ends(ban.until, now),
    }));
  });
  protected readonly denyRows = computed<readonly DenyRow[]>(() =>
    this.denyList.value().map((entry) => ({
      entry,
      added: this.i18n.t('{ago} by {by}', { ago: timeAgo(entry.at), by: entry.by ?? '–' }),
      ends: entry.until ? utcDateTime(entry.until).slice(0, 10) : this.i18n.t('Never'),
    })),
  );

  protected async addBan(): Promise<void> {
    const banned = await openDialog<string, BanDialogData>(this.dialog, BanDialog, { address: '' });
    if (banned) {
      this.toaster.show(this.i18n.t('{address} is blocked on every route, on every replica.', { address: banned }), { heading: this.i18n.t('Banned') });
    }
  }

  protected async lift(ban: BanView): Promise<void> {
    try {
      await this.api.send('protection.lift-ban', { network: ban.network });
      this.toaster.show(this.i18n.t('{address} can reach every route again. Its next ban starts short again.', { address: ban.network }), { heading: this.i18n.t('Ban lifted') });
    } catch (problem) {
      this.toaster.show(this.messages.describe((problem as ApiProblem).code), { tone: 'error' });
    }
  }

  protected async addDeny(): Promise<void> {
    const range = await openDialog<string, null>(this.dialog, DenyDialog, null);
    if (range) {
      this.toaster.show(this.i18n.t('{range} never reaches any route now, on every replica.', { range }), { heading: this.i18n.t('Added to deny list') });
    }
  }

  protected async removeDeny(entry: DenyEntryView): Promise<void> {
    const removed = await this.confirmer.confirm({
      heading: this.i18n.t('Remove {range} from the deny list?', { range: entry.range }),
      text: this.i18n.t('It can reach your routes again, subject to their protection.'),
      confirm: this.i18n.t('Remove from deny list'),
      busy: this.i18n.t('Removing…'),
      action: () => this.api.send('protection.remove-deny', { id: entry.id }),
    });
    if (removed) {
      this.toaster.show(this.i18n.t('{range} removed.', { range: entry.range }));
    }
  }

  private why(reason: string): string {
    const text = reasonText(reason, this.rules.value());
    return this.i18n.t(text.text, { name: text.name ?? '' });
  }

  private detail(ban: BanView, now: number): string {
    if (ban.reason === 'manual') {
      return ban.note ? this.i18n.t('By {by}: {note}', { by: ban.by ?? '–', note: ban.note }) : this.i18n.t('By {by}', { by: ban.by ?? '–' });
    }
    return ban.strikes > 1 ? this.i18n.t('Banned {count} times today', { count: ban.strikes }) : this.i18n.t('Banned {ago}', { ago: timeAgo(ban.at, now) });
  }

  private ends(until: string, now: number): string {
    return Date.parse(until) - now < day ? this.i18n.t('At {time} UTC', { time: utcDateTime(until).slice(11) }) : utcDateTime(until).slice(0, 10);
  }
}
