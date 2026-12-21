import { DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, CalendarButton, ErrorSummary, Field, Form, TranslatePipe, dayMs, parseUtc, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { DenyModel, denyRules } from './deny-rules';

export function endOfDay(text: string): string | null {
  const day = parseUtc(text, false);
  return day === null ? null : new Date(day + dayMs - 1000).toISOString();
}

@Component({
  selector: 'ap-deny-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, CalendarButton, TranslatePipe],
  templateUrl: './deny-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DenyDialog {
  protected readonly dialog = inject<DialogRef<string>>(DialogRef);
  private readonly api = inject(Api);
  protected readonly today = Date.now();
  private readonly model = signal<DenyModel>({ range: '', note: '', until: '' });
  protected readonly deny = form(this.model, denyRules);

  protected async add(apForm: Form): Promise<void> {
    const value = this.model();
    const range = value.range.trim();
    const added = await apForm.submit(async () => {
      try {
        await this.api.send<string>('protection.add-deny', { range, note: value.note.trim(), until: value.until.trim() ? endOfDay(value.until) : null });
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.deny);
      }
    });
    if (added) {
      this.dialog.close(range);
    }
  }
}
