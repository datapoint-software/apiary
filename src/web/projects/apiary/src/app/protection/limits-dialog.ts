import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, ErrorSummary, Field, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionView } from '../api/models';
import { LimitsModel, limitsRules } from './limits-rules';

@Component({
  selector: 'ap-limits-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, TranslatePipe],
  templateUrl: './limits-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LimitsDialog {
  protected readonly dialog = inject<DialogRef<boolean>>(DialogRef);
  private readonly view = inject<ProtectionView>(DIALOG_DATA);
  private readonly api = inject(Api);
  private readonly model = signal<LimitsModel>({ ...this.view.limits, tls: this.view.tls, unknownHosts: this.view.unknownHosts });
  protected readonly limits = form(this.model, limitsRules);

  protected async save(apForm: Form): Promise<void> {
    const value = this.model();
    const saved = await apForm.submit(async () => {
      try {
        await this.api.send('protection.set-connections', value);
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.limits);
      }
    });
    if (saved) {
      this.dialog.close(true);
    }
  }
}
