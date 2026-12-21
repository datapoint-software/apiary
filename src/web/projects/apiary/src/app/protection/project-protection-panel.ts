import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiProblem, Banner, Button, ErrorMessages, I18n, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionLevel, ProtectionView } from '../api/models';
import { utcDateTime } from '../api/time-ago';
import { Auth } from '../auth/auth';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { AttackDialog, AttackDialogData } from './attack-dialog';
import { LevelCards } from './level-cards';
import { LevelChange } from './level-change';
import { isActive, levelNames } from './protection-catalog';

@Component({
  selector: 'ap-project-protection-panel',
  imports: [LevelCards, Banner, Button, WriteLock, RouterLink, TranslatePipe],
  templateUrl: './project-protection-panel.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectProtectionPanel {
  readonly projectId = input.required<string>();
  readonly name = input.required<string>();
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly messages = inject(ErrorMessages);
  private readonly levelChange = inject(LevelChange);
  protected readonly auth = inject(Auth);
  protected readonly protection = httpResource<ProtectionView>(() => this.api.query('protection.get'));
  private readonly view = computed(() => (this.protection.hasValue() ? this.protection.value() : undefined));
  protected readonly project = computed(() => this.view()?.projects.find((p) => p.projectId === this.projectId()));
  protected readonly follows = computed(() => !this.project()?.level);
  protected readonly clusterLevel = computed(() => this.i18n.t(levelNames[this.view()?.level ?? 'standard']));
  protected readonly ownRoutes = computed(
    () => this.view()?.routes.filter((r) => r.projectId === this.projectId() && r.levelSource === 'route').length ?? 0,
  );
  protected readonly ownRoutesText = computed(() =>
    this.ownRoutes() ? this.i18n.plural(this.ownRoutes(), '{count} route has its own level.', '{count} routes have their own level.') : '',
  );
  protected readonly attackUntil = computed(() => {
    const attack = this.project()?.attack;
    return isActive(attack) ? utcDateTime(attack.until).slice(11) : null;
  });

  protected readonly applyLevel = (level: ProtectionLevel | null) =>
    this.levelChange.apply({
      label: this.name(),
      before: this.project()?.level ?? null,
      next: level,
      send: (next) => this.api.send('protection.set-project', { projectId: this.projectId(), level: next, mode: this.project()?.mode ?? null }),
    });

  protected async follow(): Promise<void> {
    if (!this.follows()) {
      await this.applyLevel(null);
    }
  }

  protected async own(): Promise<void> {
    if (this.follows()) {
      await this.applyLevel(this.view()?.level ?? 'standard');
    }
  }

  protected async startAttack(): Promise<void> {
    const choice = { value: `project:${this.projectId()}`, label: this.i18n.t('Project {name}', { name: this.name() }) };
    await openDialog<boolean, AttackDialogData>(this.dialog, AttackDialog, { choices: [choice], preset: choice.value });
  }

  protected async endAttack(): Promise<void> {
    try {
      await this.api.send('protection.end-attack', { scope: 'project', id: this.projectId() });
      this.toaster.show(this.i18n.t('{name} uses its own level again.', { name: this.name() }), { heading: this.i18n.t('Under attack ended') });
    } catch (problem) {
      this.toaster.show(this.messages.describe((problem as ApiProblem).code), { tone: 'error' });
    }
  }
}
