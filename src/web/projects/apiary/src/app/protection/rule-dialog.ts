import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, CalendarButton, ErrorSummary, Field, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProjectProtectionView, ProtectionRuleView } from '../api/models';
import { utcDateTime } from '../api/time-ago';
import { endOfDay } from './deny-dialog';
import { RuleModel, ruleRules } from './rule-rules';

export interface RuleDialogData {
  readonly rule: ProtectionRuleView | null;
  readonly projects: readonly ProjectProtectionView[];
}

const newRule: RuleModel = {
  name: '',
  projectId: '',
  method: '',
  pathMode: 'prefix',
  path: '/',
  header: '',
  headerValue: '',
  action: 'block',
  monitor: true,
  until: '',
};

function modelOf(rule: ProtectionRuleView | null): RuleModel {
  if (!rule) {
    return newRule;
  }
  const { name, pathMode, path, action, monitor } = rule;
  return {
    name,
    pathMode,
    path,
    action,
    monitor,
    projectId: rule.projectId ?? '',
    method: rule.method ?? '',
    header: rule.header ?? '',
    headerValue: rule.headerValue ?? '',
    until: rule.until ? utcDateTime(rule.until).slice(0, 10) : '',
  };
}

@Component({
  selector: 'ap-rule-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, CalendarButton, TranslatePipe],
  templateUrl: './rule-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RuleDialog {
  protected readonly dialog = inject<DialogRef<string>>(DialogRef);
  protected readonly data = inject<RuleDialogData>(DIALOG_DATA);
  private readonly api = inject(Api);
  protected readonly today = Date.now();
  protected readonly methods = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE'];
  private readonly model = signal<RuleModel>(modelOf(this.data.rule));
  protected readonly rule = form(this.model, ruleRules);

  protected async save(apForm: Form): Promise<void> {
    const value = this.model();
    const saved = await apForm.submit(async () => {
      try {
        await this.persist(value);
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.rule);
      }
    });
    if (saved) {
      this.dialog.close(value.name.trim());
    }
  }

  private persist(value: RuleModel): Promise<unknown> {
    const body = {
      name: value.name.trim(),
      projectId: value.projectId || null,
      method: value.method || null,
      pathMode: value.pathMode,
      path: value.path.trim(),
      header: value.header.trim() || null,
      headerValue: value.header.trim() ? value.headerValue.trim() : null,
      action: value.action,
      monitor: value.monitor,
      until: value.until.trim() ? endOfDay(value.until) : null,
    };
    const existing = this.data.rule;
    return existing ? this.api.send('protection.update-rule', { id: existing.id, ...body }) : this.api.send<string>('protection.add-rule', body);
  }
}
