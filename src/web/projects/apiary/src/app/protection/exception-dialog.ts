import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, ErrorSummary, Field, Form, I18n, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionRuleView } from '../api/models';
import { ExceptionModel, exceptionRules, linesOf } from './exception-rules';
import { protectionById, protections, rulePrefix } from './protection-catalog';

export interface ExceptionDialogData {
  readonly routeId: string;
  readonly label: string;
  readonly rules: readonly ProtectionRuleView[];
  readonly skip?: string;
  readonly path?: string;
  readonly address?: string;
}

interface SkipChoice {
  readonly value: string;
  readonly label: string;
}

@Component({
  selector: 'ap-exception-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, TranslatePipe],
  templateUrl: './exception-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExceptionDialog {
  protected readonly dialog = inject<DialogRef<boolean>>(DialogRef);
  protected readonly data = inject<ExceptionDialogData>(DIALOG_DATA);
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);
  private readonly preset = this.data.skip && (protectionById(this.data.skip) || this.data.skip.startsWith(rulePrefix)) ? this.data.skip : 'all';
  private readonly model = signal<ExceptionModel>({ skip: this.preset, kind: 'path', path: this.data.path || '/', addresses: this.data.address ?? '', note: '' });
  protected readonly exception = form(this.model, exceptionRules);
  protected readonly choices = computed<readonly SkipChoice[]>(() => [
    { value: 'all', label: this.i18n.t('Every protection') },
    ...protections.map((p) => ({ value: p.id, label: this.i18n.t(p.name) })),
    ...this.data.rules.map((r) => ({ value: rulePrefix + r.id, label: this.i18n.t('Rule: {name}', { name: r.name }) })),
  ]);
  protected readonly isPath = computed(() => this.model().kind === 'path');
  protected readonly skipHelp = computed(() =>
    this.model().skip === this.data.skip && this.preset !== 'all'
      ? 'The protection that blocked the request. Skipping only it keeps the others.'
      : 'Skip one protection where you can: the others keep checking.',
  );

  protected async add(apForm: Form): Promise<void> {
    const value = this.model();
    const added = await apForm.submit(async () => {
      try {
        await this.api.send<string>('protection.add-exception', {
          routeId: this.data.routeId,
          kind: value.kind,
          skip: value.skip,
          note: value.note.trim(),
          path: value.kind === 'path' ? value.path.trim() : null,
          addresses: value.kind === 'addresses' ? linesOf(value.addresses) : null,
        });
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.exception);
      }
    });
    if (added) {
      this.dialog.close(true);
    }
  }
}
