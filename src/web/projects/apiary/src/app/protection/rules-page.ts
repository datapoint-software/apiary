import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Button, Confirmer, EmptyState, I18n, Icon, PageHead, Status, Toaster, TranslatePipe, Tone } from '@datapoint/apiary-ui';
import { Plus } from 'lucide';
import { Api } from '../api/api';
import { ProtectionRuleView, ProtectionView } from '../api/models';
import { reloadEvery } from '../api/reload-every';
import { utcDateTime } from '../api/time-ago';
import { Auth } from '../auth/auth';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { rulePrefix } from './protection-catalog';
import { RuleDialog, RuleDialogData } from './rule-dialog';

interface RuleRow {
  readonly rule: ProtectionRuleView;
  readonly when: string;
  readonly scope: string;
  readonly action: string;
  readonly tone: Tone;
  readonly state: string;
  readonly matches: number;
  readonly ends: string;
}

const actionNames: Readonly<Record<ProtectionRuleView['action'], string>> = {
  block: 'Block',
  ban: 'Block and ban',
  challenge: 'Challenge',
};

@Component({
  selector: 'ap-rules-page',
  imports: [PageHead, EmptyState, Status, Button, Icon, WriteLock, TranslatePipe],
  templateUrl: './rules-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RulesPage {
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly confirmer = inject(Confirmer);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  protected readonly auth = inject(Auth);
  protected readonly plusIcon = Plus;
  protected readonly rules = httpResource<ProtectionRuleView[]>(() => this.api.query('protection.list-rules'), { defaultValue: [] });
  private readonly protection = httpResource<ProtectionView>(() => this.api.query('protection.get'));
  private readonly refresh = reloadEvery(this.rules);
  private readonly view = computed(() => (this.protection.hasValue() ? this.protection.value() : undefined));
  protected readonly rows = computed<readonly RuleRow[]>(() => this.rules.value().map((rule) => this.row(rule)));

  protected async add(): Promise<void> {
    await this.edit(null);
  }

  protected async edit(rule: ProtectionRuleView | null): Promise<void> {
    const name = await openDialog<string, RuleDialogData>(this.dialog, RuleDialog, { rule, projects: this.view()?.projects ?? [] });
    if (name) {
      this.toaster.show(this.i18n.t('Every replica uses it within seconds.'), { heading: this.i18n.t(rule ? 'Rule saved' : 'Rule added') });
    }
  }

  protected async remove(rule: ProtectionRuleView): Promise<void> {
    const removed = await this.confirmer.confirm({
      heading: this.i18n.t('Remove {name}?', { name: rule.name }),
      text: this.i18n.t('Requests it matches are no longer blocked by it, on every replica.'),
      confirm: this.i18n.t('Remove rule'),
      busy: this.i18n.t('Removing…'),
      action: () => this.api.send('protection.remove-rule', { id: rule.id }),
    });
    if (removed) {
      this.toaster.show(this.i18n.t('{name} removed.', { name: rule.name }));
    }
  }

  private row(rule: ProtectionRuleView): RuleRow {
    return {
      rule,
      when: this.when(rule),
      scope: this.scope(rule),
      action: this.i18n.t(actionNames[rule.action]),
      tone: rule.monitor ? 'info' : 'ok',
      state: this.i18n.t(rule.monitor ? 'Only logging' : 'On'),
      matches: this.view()?.stats.matchesByReason[rulePrefix + rule.id] ?? 0,
      ends: rule.until ? utcDateTime(rule.until).slice(0, 10) : this.i18n.t('Never'),
    };
  }

  private when(rule: ProtectionRuleView): string {
    const path = rule.pathMode === 'regex' ? `~ ${rule.path}` : `${rule.path}*`;
    const header = rule.header ? ` · ${rule.header} ∋ ${rule.headerValue ?? ''}` : '';
    return `${rule.method ?? this.i18n.t('Any')} ${path}${header}`;
  }

  private scope(rule: ProtectionRuleView): string {
    const project = this.view()?.projects.find((p) => p.projectId === rule.projectId);
    return project ? this.i18n.t('Project {name}', { name: project.name }) : this.i18n.t('Every route');
  }
}
