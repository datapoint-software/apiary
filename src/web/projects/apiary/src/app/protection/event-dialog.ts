import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Banner, Button, I18n, Status, TranslatePipe } from '@datapoint/apiary-ui';
import { ProtectionRuleView, RouteProtectionSummary, SecurityEventView } from '../api/models';
import { timeAgo, utcDateTime } from '../api/time-ago';
import { Auth } from '../auth/auth';
import { WriteLock } from '../cluster/write-lock';
import { routeLabel } from '../routes/route-label';
import { levelNames, levelTone, outcomeNames, outcomeTones, protectionById } from './protection-catalog';

export interface EventDialogData {
  readonly event: SecurityEventView;
  readonly why: string;
  readonly route: RouteProtectionSummary | null;
  readonly rules: readonly ProtectionRuleView[];
}

export type EventChoice = 'ban' | 'allow';

const unexemptable = new Set(['manual', 'deny', 'list', 'path', 'forwarded']);
const instructionLike = /ignore|instruction|assistant|system prompt/i;

@Component({
  selector: 'ap-event-dialog',
  imports: [Banner, Button, Status, WriteLock, RouterLink, TranslatePipe],
  templateUrl: './event-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EventDialog {
  protected readonly dialog = inject<DialogRef<EventChoice>>(DialogRef);
  protected readonly data = inject<EventDialogData>(DIALOG_DATA);
  private readonly i18n = inject(I18n);
  private readonly auth = inject(Auth);
  protected readonly event = this.data.event;
  protected readonly outcomeNames = outcomeNames;
  protected readonly outcomeTones = outcomeTones;
  protected readonly heading = computed(() => {
    const texts = { wouldBlock: 'Would have blocked {ago}', allowed: 'Allowed by an exception {ago}' } as const;
    const text = this.event.outcome === 'wouldBlock' || this.event.outcome === 'allowed' ? texts[this.event.outcome] : 'Blocked {ago}';
    return this.i18n.t(text, { ago: timeAgo(this.event.lastAt) });
  });
  protected readonly time = `${utcDateTime(this.event.lastAt)} UTC`;
  protected readonly routeText = this.data.route ? routeLabel(this.data.route) : '';
  protected readonly routeTone = this.data.route ? levelTone(this.data.route.level, this.data.route.mode) : 'off';
  protected readonly routeLevel = this.data.route ? levelNames[this.data.route.level] : '';
  protected readonly help = protectionById(this.event.reason)?.help ?? '';
  protected readonly looksLikeInstructions = instructionLike.test(`${this.event.visitorSupplied.path} ${this.event.visitorSupplied.userAgent ?? ''}`);
  protected readonly canBan = this.auth.canOperate() && this.event.reason !== 'manual';
  protected readonly canAllow = this.auth.canOperate() && this.data.route !== null && this.event.outcome !== 'allowed' && !unexemptable.has(this.event.reason);
}
