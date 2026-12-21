import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Button, ErrorSummary, Field, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { UnderAttack } from '../api/models';

export interface AttackChoice {
  readonly value: string;
  readonly label: string;
}

export interface AttackDialogData {
  readonly choices: readonly AttackChoice[];
  readonly preset: string;
}

interface AttackModel {
  scope: string;
  hours: string;
}

@Component({
  selector: 'ap-attack-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Button, TranslatePipe],
  templateUrl: './attack-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AttackDialog {
  protected readonly dialog = inject<DialogRef<boolean>>(DialogRef);
  protected readonly data = inject<AttackDialogData>(DIALOG_DATA);
  private readonly api = inject(Api);
  private readonly model = signal<AttackModel>({ scope: this.data.preset, hours: '1' });
  protected readonly attack = form(this.model);

  protected async start(apForm: Form): Promise<void> {
    const { scope, hours } = this.model();
    const started = await apForm.submit(async () => {
      try {
        await this.send(scope, Number(hours));
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.attack);
      }
    });
    if (started) {
      this.dialog.close(true);
    }
  }

  private send(scope: string, hours: number): Promise<UnderAttack | void> {
    if (scope === 'cluster') {
      return this.api.send('protection.start-cluster-attack', { hours });
    }
    const [kind, id] = scope.split(':');
    return this.api.send('protection.start-attack', { scope: kind, id, hours });
  }
}
