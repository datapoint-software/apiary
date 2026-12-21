import { Dialog } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Button, Confirmer, I18n, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionExemption, ProtectionRuleView } from '../api/models';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { ExceptionDialog, ExceptionDialogData } from './exception-dialog';
import { protectionById, rulePrefix } from './protection-catalog';

interface ExceptionRow {
  readonly exception: ProtectionExemption;
  readonly skip: string;
  readonly target: string;
}

@Component({
  selector: 'ap-route-exceptions',
  imports: [Button, WriteLock, TranslatePipe],
  templateUrl: './route-exceptions.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RouteExceptions {
  readonly routeId = input.required<string>();
  readonly label = input.required<string>();
  readonly exceptions = input.required<readonly ProtectionExemption[]>();
  readonly rules = input.required<readonly ProtectionRuleView[]>();
  readonly canWrite = input(false);
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly confirmer = inject(Confirmer);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  protected readonly rows = computed<readonly ExceptionRow[]>(() =>
    this.exceptions().map((exception) => ({
      exception,
      skip: this.skipName(exception.skip),
      target: exception.kind === 'path' ? `${exception.path ?? '/'}*` : (exception.addresses ?? []).join(', '),
    })),
  );

  protected async add(): Promise<void> {
    const data: ExceptionDialogData = { routeId: this.routeId(), label: this.label(), rules: this.rules() };
    const added = await openDialog<boolean, ExceptionDialogData>(this.dialog, ExceptionDialog, data);
    if (added) {
      this.toaster.show(this.i18n.t('Every replica uses it within seconds.'), { heading: this.i18n.t('Exception added') });
    }
  }

  protected async remove(row: ExceptionRow): Promise<void> {
    const removed = await this.confirmer.confirm({
      heading: this.i18n.t('Remove this exception?'),
      text: this.i18n.t('Requests it covered are checked by {skip} again.', { skip: row.skip }),
      confirm: this.i18n.t('Remove exception'),
      busy: this.i18n.t('Removing…'),
      action: () => this.api.send('protection.remove-exception', { routeId: this.routeId(), exceptionId: row.exception.id }),
    });
    if (removed) {
      this.toaster.show(this.i18n.t('Exception removed.'));
    }
  }

  private skipName(skip: string): string {
    if (skip === 'all') {
      return this.i18n.t('Every protection');
    }
    if (skip.startsWith(rulePrefix)) {
      const rule = this.rules().find((r) => rulePrefix + r.id === skip);
      return this.i18n.t('Rule: {name}', { name: rule?.name ?? skip.slice(rulePrefix.length) });
    }
    return this.i18n.t(protectionById(skip)?.name ?? skip);
  }
}
