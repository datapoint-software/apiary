import { Dialog } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiProblem, Banner, Button, ErrorMessages, I18n, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionView } from '../api/models';
import { timeAgo, utcDateTime } from '../api/time-ago';
import { Auth } from '../auth/auth';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { ActiveAttack, activeAttacks } from './attack-scopes';
import { TurnOnDialog } from './turn-on-dialog';

@Component({
  selector: 'ap-protection-banners',
  imports: [Banner, Button, WriteLock, RouterLink, TranslatePipe],
  templateUrl: './protection-banners.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display: contents' },
})
export class ProtectionBanners {
  readonly view = input.required<ProtectionView>();
  readonly showAttacks = input(true);
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly messages = inject(ErrorMessages);
  protected readonly auth = inject(Auth);
  protected readonly attacks = computed(() => (this.showAttacks() ? activeAttacks(this.view()) : []));
  protected readonly isMonitoringUpgrade = computed(() => this.view().mode === 'monitor' && this.view().upgrade !== null);
  protected readonly upgradeText = computed(() => {
    const view = this.view();
    return this.i18n.t(
      'Since the upgrade to {version} {ago}, Apiary logs what it would block instead of blocking it: {requests} requests from {addresses} addresses so far. Look at Security events, allow anything that should get through, then turn protection on. Routes added since the upgrade are already protected.',
      {
        version: view.upgrade?.version ?? '',
        ago: view.upgrade ? timeAgo(view.upgrade.at) : '',
        requests: view.stats.wouldBlock.toLocaleString(),
        addresses: view.stats.addresses.toLocaleString(),
      },
    );
  });

  protected heading(attack: ActiveAttack): string {
    const until = utcDateTime(attack.attack.until).slice(11);
    if (attack.scope === 'cluster') {
      return this.i18n.t('Under attack for every route until {until} UTC', { until });
    }
    const text = attack.scope === 'project' ? 'Under attack for project {name} until {until} UTC' : 'Under attack for {name} until {until} UTC';
    return this.i18n.t(text, { name: attack.name, until });
  }

  protected attackText(attack: ActiveAttack): string {
    return this.i18n.t(
      'Turned on {ago} by {by}. Browsers see a short challenge, datacenter networks are blocked and limits are tighter. It ends by itself.',
      { ago: timeAgo(attack.attack.at), by: attack.attack.by ?? this.i18n.t('someone') },
    );
  }

  protected async end(attack: ActiveAttack): Promise<void> {
    try {
      await (attack.scope === 'cluster'
        ? this.api.send('protection.end-cluster-attack')
        : this.api.send('protection.end-attack', { scope: attack.scope, id: attack.id }));
      this.toaster.show(this.i18n.t('Under attack ended. Routes are back to their own levels on every replica.'));
    } catch (problem) {
      this.toaster.show(this.messages.describe((problem as ApiProblem).code), { tone: 'error' });
    }
  }

  protected async turnOn(): Promise<void> {
    const turnedOn = await openDialog<boolean, ProtectionView>(this.dialog, TurnOnDialog, this.view());
    if (turnedOn) {
      this.toaster.show(this.i18n.t('Routes now block what they used to log. Applied on every replica.'), { heading: this.i18n.t('Protection on') });
    }
  }
}
