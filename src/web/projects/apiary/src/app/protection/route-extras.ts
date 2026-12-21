import { Dialog } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Button, Confirmer, I18n, TextParams, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { RouteExtrasView, RouteProtectionView } from '../api/models';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { ExtrasDialog, ExtrasDialogData, extraNames, extrasBody } from './extras-dialog';
import { ExtraKind, extraKinds } from './extras-rules';
import { ProtectionFeedback } from './protection-feedback';

interface ExtraRow {
  readonly kind: ExtraKind;
  readonly name: string;
  readonly summary: string | null;
}

type Summaries = Readonly<Record<ExtraKind, (extras: RouteExtrasView, t: (text: string, values?: TextParams) => string) => string | null>>;

const summaries: Summaries = {
  countries: ({ countries }, t) => (countries ? `${t(countries.mode === 'allow' ? 'Only' : 'Blocks')} ${countries.codes.join(', ')}` : null),
  datacenter: ({ datacenter }, t) => (datacenter ? t('Blocked') : null),
  signIn: ({ signIn }, t) => (signIn ? signIn.groups.join(', ') || t('Anyone who signs in') : null),
  clientCertificates: ({ clientCertificates }) => clientCertificates?.subject ?? null,
  paths: ({ paths }) => paths?.join(', ') ?? null,
  contentSecurityPolicy: ({ contentSecurityPolicy }, t) => (contentSecurityPolicy ? t(contentSecurityPolicy.reportOnly ? 'Only reporting' : 'On') : null),
  json: ({ json }, t) => (json ? t('{depth} levels, {kilobytes} KB', { depth: json.depth, kilobytes: json.kilobytes }) : null),
};

@Component({
  selector: 'ap-route-extras',
  imports: [Button, WriteLock, TranslatePipe],
  templateUrl: './route-extras.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RouteExtras {
  readonly view = input.required<RouteProtectionView>();
  readonly label = input.required<string>();
  readonly canWrite = input(false);
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly feedback = inject(ProtectionFeedback);
  private readonly confirmer = inject(Confirmer);
  protected readonly rows = computed<readonly ExtraRow[]>(() => {
    const t = (text: string, values?: TextParams) => this.i18n.t(text, values);
    return extraKinds.map((kind) => ({ kind, name: extraNames[kind], summary: summaries[kind](this.view().extras, t) }));
  });

  protected async edit(row: ExtraRow): Promise<void> {
    const view = this.view();
    const data: ExtrasDialogData = {
      routeId: view.routeId,
      host: view.host,
      label: this.label(),
      kind: row.kind,
      extras: view.extras,
      hasCountryFile: view.hasCountryFile,
      hasSingleSignOn: view.hasSingleSignOn,
      hasDatacenterList: view.hasDatacenterList,
      hasTrustedProxies: view.hasTrustedProxies,
    };
    const saved = await openDialog<boolean, ExtrasDialogData>(this.dialog, ExtrasDialog, data);
    if (saved) {
      this.toaster.show(this.i18n.t('Every replica uses it within seconds.'), { heading: this.i18n.t('{name} saved', { name: this.i18n.t(row.name) }) });
    }
  }

  protected async signOut(): Promise<void> {
    const signedOut = await this.confirmer.confirm({
      heading: this.i18n.t('Sign everyone out of {name}?', { name: this.label() }),
      text: this.i18n.t('Everyone signed in to this route signs in again on their next page. Use it when someone shouldn’t have access any more and can’t wait an hour.'),
      confirm: this.i18n.t('Sign everyone out'),
      busy: this.i18n.t('Signing out…'),
      action: () => this.api.send('protection.sign-out-route', { routeId: this.view().routeId }),
    });
    if (signedOut) {
      this.toaster.show(this.i18n.t('Every replica uses it within seconds.'), { heading: this.i18n.t('Everyone signed out of {name}', { name: this.label() }) });
    }
  }

  protected async turnOff(row: ExtraRow): Promise<void> {
    const view = this.view();
    await this.feedback.run(() => this.api.send('protection.set-extras', extrasBody(view.routeId, view.extras, row.kind, null)), '{name} turned off', row.name);
  }
}
