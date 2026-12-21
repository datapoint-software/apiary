import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { form } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ApiProblem, Button, ErrorSummary, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionView } from '../api/models';
import { routeLabel } from '../routes/route-label';
import { levelNames } from './protection-catalog';

interface WouldBlockRow {
  readonly id: string;
  readonly label: string;
  readonly level: string;
  readonly count: number;
}

@Component({
  selector: 'ap-turn-on-dialog',
  imports: [Form, ErrorSummary, Button, RouterLink, TranslatePipe],
  templateUrl: './turn-on-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TurnOnDialog {
  protected readonly dialog = inject<DialogRef<boolean>>(DialogRef);
  private readonly view = inject<ProtectionView>(DIALOG_DATA);
  private readonly api = inject(Api);
  protected readonly turnOn = form(signal({}));
  protected readonly rows = computed<readonly WouldBlockRow[]>(() =>
    this.view.routes
      .map((route) => ({ id: route.routeId, label: routeLabel(route), level: levelNames[route.level], count: this.view.stats.wouldBlockByRoute[route.routeId] ?? 0 }))
      .filter((row) => row.count > 0)
      .sort((a, b) => b.count - a.count),
  );

  protected async confirm(apForm: Form): Promise<void> {
    const done = await apForm.submit(async () => {
      try {
        await this.api.send('protection.set-cluster', { level: this.view.level, mode: 'enforce' });
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.turnOn);
      }
    });
    if (done) {
      this.dialog.close(true);
    }
  }
}
