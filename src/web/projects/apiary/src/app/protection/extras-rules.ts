import { hidden, schema, validate } from '@angular/forms/signals';
import { wholeNumber } from '@datapoint/apiary-ui';
import { RouteExtrasView } from '../api/models';
import { isPathPrefix, linesOf } from './exception-rules';

export type ExtraKind = 'countries' | 'datacenter' | 'signIn' | 'clientCertificates' | 'paths' | 'contentSecurityPolicy' | 'json';

export const extraKinds: readonly ExtraKind[] = ['countries', 'datacenter', 'signIn', 'clientCertificates', 'paths', 'contentSecurityPolicy', 'json'];

export interface ExtrasModel {
  kind: ExtraKind;
  countryMode: 'allow' | 'block';
  countries: string;
  groups: string;
  sendIdentity: boolean;
  authorityPem: string;
  certificateHeader: string;
  paths: string;
  policy: string;
  reportOnly: boolean;
  depth: number;
  kilobytes: number;
}

export function codesOf(text: string): string[] {
  return text
    .split(/[\s,]+/)
    .map((code) => code.trim().toUpperCase())
    .filter(Boolean);
}

const defaults: Omit<ExtrasModel, 'kind'> = {
  countryMode: 'block',
  countries: '',
  groups: '',
  sendIdentity: true,
  authorityPem: '',
  certificateHeader: '',
  paths: '',
  policy: "default-src 'self'",
  reportOnly: true,
  depth: 32,
  kilobytes: 1024,
};

function ownValues(extras: RouteExtrasView): Partial<ExtrasModel>[] {
  const { countries, signIn, clientCertificates, paths, contentSecurityPolicy, json } = extras;
  return [
    countries ? { countryMode: countries.mode, countries: countries.codes.join(', ') } : {},
    signIn ? { groups: signIn.groups.join('\n'), sendIdentity: signIn.sendIdentity } : {},
    clientCertificates ? { authorityPem: clientCertificates.authorityPem, certificateHeader: clientCertificates.header ?? '' } : {},
    paths ? { paths: paths.join('\n') } : {},
    contentSecurityPolicy ? { policy: contentSecurityPolicy.policy, reportOnly: contentSecurityPolicy.reportOnly } : {},
    json ? { depth: json.depth, kilobytes: json.kilobytes } : {},
  ];
}

export function extrasModel(kind: ExtraKind, extras: RouteExtrasView): ExtrasModel {
  return Object.assign({ ...defaults, kind }, ...ownValues(extras));
}

export const extrasRules = schema<ExtrasModel>((extras) => {
  hidden(extras.countries, ({ valueOf }) => valueOf(extras.kind) !== 'countries');
  validate(extras.countries, ({ value }) => (codesOf(value()).length ? undefined : { kind: 'required' }));
  validate(extras.countries, ({ value }) => (codesOf(value()).every((code) => /^[A-Z]{2}$/.test(code)) ? undefined : { kind: 'protection.countryCode' }));
  hidden(extras.groups, ({ valueOf }) => valueOf(extras.kind) !== 'signIn');
  hidden(extras.authorityPem, ({ valueOf }) => valueOf(extras.kind) !== 'clientCertificates');
  validate(extras.authorityPem, ({ value }) => (value().includes('-----BEGIN CERTIFICATE-----') ? undefined : { kind: 'protection.authorityInvalid' }));
  validate(extras.authorityPem, ({ value }) => (value().includes('PRIVATE KEY') ? { kind: 'protection.authorityInvalid' } : undefined));
  hidden(extras.certificateHeader, ({ valueOf }) => valueOf(extras.kind) !== 'clientCertificates');
  validate(extras.certificateHeader, ({ value }) => (!value().trim() || /^[A-Za-z0-9-]{1,100}$/.test(value().trim()) ? undefined : { kind: 'protection.headerName' }));
  hidden(extras.paths, ({ valueOf }) => valueOf(extras.kind) !== 'paths');
  validate(extras.paths, ({ value }) => (linesOf(value()).length ? undefined : { kind: 'required' }));
  validate(extras.paths, ({ value }) => (linesOf(value()).every(isPathPrefix) ? undefined : { kind: 'path.invalid' }));
  hidden(extras.policy, ({ valueOf }) => valueOf(extras.kind) !== 'contentSecurityPolicy');
  validate(extras.policy, ({ value }) => (value().trim() && value().trim().length <= 2048 && !/[\r\n]/.test(value()) ? undefined : { kind: 'protection.cspInvalid' }));
  hidden(extras.depth, ({ valueOf }) => valueOf(extras.kind) !== 'json');
  wholeNumber(extras.depth, 1, 256);
  hidden(extras.kilobytes, ({ valueOf }) => valueOf(extras.kind) !== 'json');
  wholeNumber(extras.kilobytes, 1, 4096);
});
