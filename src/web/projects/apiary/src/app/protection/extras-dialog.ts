import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ApiProblem, Banner, Button, ErrorSummary, Field, Form, TranslatePipe, problemErrors } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { CopyText } from '../auth/copy-text';
import { RouteExtrasView } from '../api/models';
import { linesOf } from './exception-rules';
import { signInCallback } from './sign-in-callbacks';
import { ExtraKind, ExtrasModel, codesOf, extrasModel, extrasRules } from './extras-rules';

export interface ExtrasDialogData {
  readonly routeId: string;
  readonly host: string;
  readonly label: string;
  readonly kind: ExtraKind;
  readonly extras: RouteExtrasView;
  readonly hasCountryFile: boolean;
  readonly hasSingleSignOn: boolean;
  readonly hasDatacenterList: boolean;
  readonly hasTrustedProxies: boolean;
}

export const extraNames: Readonly<Record<ExtraKind, string>> = {
  countries: 'Countries',
  datacenter: 'Datacenter networks',
  signIn: 'Sign in first',
  clientCertificates: 'Client certificates',
  paths: 'Only these paths',
  contentSecurityPolicy: 'Content Security Policy',
  json: 'JSON limits',
};

interface ExtrasBody {
  readonly countries: { readonly mode: 'allow' | 'block'; readonly codes: readonly string[] } | null;
  readonly datacenter: boolean;
  readonly signIn: { readonly groups: readonly string[]; readonly sendIdentity: boolean } | null;
  readonly clientCertificates: { readonly authorityPem: string; readonly header: string | null } | null;
  readonly paths: readonly string[] | null;
  readonly contentSecurityPolicy: { readonly policy: string; readonly reportOnly: boolean } | null;
  readonly json: { readonly depth: number; readonly kilobytes: number } | null;
}

function currentBody(extras: RouteExtrasView): ExtrasBody {
  const certificates = extras.clientCertificates;
  return {
    countries: extras.countries,
    datacenter: extras.datacenter,
    signIn: extras.signIn,
    clientCertificates: certificates ? { authorityPem: certificates.authorityPem, header: certificates.header } : null,
    paths: extras.paths,
    contentSecurityPolicy: extras.contentSecurityPolicy,
    json: extras.json,
  };
}

const changed: Readonly<Record<ExtraKind, (value: ExtrasModel) => Partial<ExtrasBody>>> = {
  countries: (value) => ({ countries: { mode: value.countryMode, codes: codesOf(value.countries) } }),
  datacenter: () => ({ datacenter: true }),
  signIn: (value) => ({ signIn: { groups: linesOf(value.groups), sendIdentity: value.sendIdentity } }),
  clientCertificates: (value) => ({ clientCertificates: { authorityPem: value.authorityPem.trim(), header: value.certificateHeader.trim() || null } }),
  paths: (value) => ({ paths: linesOf(value.paths) }),
  contentSecurityPolicy: (value) => ({ contentSecurityPolicy: { policy: value.policy.trim(), reportOnly: value.reportOnly } }),
  json: (value) => ({ json: { depth: value.depth, kilobytes: value.kilobytes } }),
};

const turnedOff: Readonly<Record<ExtraKind, Partial<ExtrasBody>>> = {
  countries: { countries: null },
  datacenter: { datacenter: false },
  signIn: { signIn: null },
  clientCertificates: { clientCertificates: null },
  paths: { paths: null },
  contentSecurityPolicy: { contentSecurityPolicy: null },
  json: { json: null },
};

export function extrasBody(routeId: string, extras: RouteExtrasView, kind: ExtraKind, value: ExtrasModel | null): object {
  return { routeId, ...currentBody(extras), ...(value ? changed[kind](value) : turnedOff[kind]) };
}

@Component({
  selector: 'ap-extras-dialog',
  imports: [Form, Field, FormField, ErrorSummary, Banner, Button, CopyText, TranslatePipe],
  templateUrl: './extras-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExtrasDialog {
  protected readonly dialog = inject<DialogRef<boolean>>(DialogRef);
  protected readonly data = inject<ExtrasDialogData>(DIALOG_DATA);
  private readonly api = inject(Api);
  protected readonly name = extraNames[this.data.kind];
  protected readonly callback = signInCallback(this.data.host);
  protected readonly proxiesNote = this.data.hasTrustedProxies ? '' : 'No trusted proxies are set up, so a request another proxy forwards is refused by an allow list.';
  private readonly model = signal<ExtrasModel>(extrasModel(this.data.kind, this.data.extras));
  protected readonly extras = form(this.model, extrasRules);
  protected readonly isBlocked =
    (this.data.kind === 'countries' && !this.data.hasCountryFile) || (this.data.kind === 'signIn' && !this.data.hasSingleSignOn) ||
    (this.data.kind === 'datacenter' && !this.data.hasDatacenterList);

  protected async save(apForm: Form): Promise<void> {
    const saved = await apForm.submit(async () => {
      try {
        await this.api.send('protection.set-extras', extrasBody(this.data.routeId, this.data.extras, this.data.kind, this.model()));
        return undefined;
      } catch (problem) {
        return problemErrors(problem as ApiProblem, this.extras);
      }
    });
    if (saved) {
      this.dialog.close(true);
    }
  }
}
