import { DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, ErrorSummary, Field, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { AddressListModel, addressListRules } from './address-list-rules';

@Component({
  selector: 'ap-address-list-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, TranslatePipe],
  templateUrl: './address-list-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddressListDialog {
  protected readonly dialog = inject<DialogRef<string>>(DialogRef);
  private readonly api = inject(Api);
  private readonly model = signal<AddressListModel>({ name: '', url: '', purpose: 'flag', terms: false });
  protected readonly list = form(this.model, addressListRules);

  protected async add(apForm: Form): Promise<void> {
    const { name, url, purpose } = this.model();
    const added = await apForm.submit(async () => {
      try {
        await this.api.send<string>('protection.add-address-list', { name: name.trim(), url: url.trim(), purpose });
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.list);
      }
    });
    if (added) {
      this.dialog.close(name.trim());
    }
  }
}
