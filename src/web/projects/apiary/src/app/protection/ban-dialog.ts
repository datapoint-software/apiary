import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, ErrorSummary, Field, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { BanModel, banRules } from './ban-rules';

export interface BanDialogData {
  readonly address: string;
}

@Component({
  selector: 'ap-ban-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, TranslatePipe],
  templateUrl: './ban-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BanDialog {
  protected readonly dialog = inject<DialogRef<string>>(DialogRef);
  private readonly data = inject<BanDialogData>(DIALOG_DATA);
  private readonly api = inject(Api);
  private readonly model = signal<BanModel>({ network: this.data.address, hours: '24', note: '' });
  protected readonly ban = form(this.model, banRules);

  protected async save(apForm: Form): Promise<void> {
    const value = this.model();
    const network = value.network.trim();
    const banned = await apForm.submit(async () => {
      try {
        await this.api.send('protection.ban', { network, hours: Number(value.hours), note: value.note.trim() || null });
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.ban);
      }
    });
    if (banned) {
      this.dialog.close(network);
    }
  }
}
