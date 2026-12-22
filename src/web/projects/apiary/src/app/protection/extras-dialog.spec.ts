import { byRole, errorOf, textOf } from '../testing/dom';
import { noExtras } from '../testing/protection-builders';
import { renderDialog } from '../testing/render-dialog';
import { ExtrasDialog, ExtrasDialogData } from './extras-dialog';
import { ExtraKind } from './extras-rules';

const url = '/api/protection/set-extras';

function dataFor(kind: ExtraKind, overrides: Partial<ExtrasDialogData> = {}): ExtrasDialogData {
  return {
    routeId: 'route-1',
    host: 'shop.example.com',
    label: 'shop.example.com',
    kind,
    extras: noExtras,
    hasCountryFile: true,
    hasSingleSignOn: true,
    hasDatacenterList: true,
    hasTrustedProxies: true,
    ...overrides,
  };
}

describe('ExtrasDialog', () => {
  it.each([
    ['countries', { hasCountryFile: false }, 'No country file'],
    ['datacenter', { hasDatacenterList: false }, 'No datacenter list'],
    ['signIn', { hasSingleSignOn: false }, 'Single sign-on isn’t set up'],
  ] as const)('can’t turn on %s before the cluster is ready for it', async (kind, missing, warning) => {
    const { fixture } = await renderDialog(ExtrasDialog, dataFor(kind, missing));

    expect(textOf(fixture)).toContain(warning);
    expect(byRole<HTMLButtonElement>(fixture, 'button', 'Save').disabled).toBe(true);
  });

  it('refuses something that isn’t a country code', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('countries'));

    await dialog.fillIn('Countries', 'PT, Spain');
    await dialog.press('Save');

    expect(errorOf(dialog.fixture, 'Countries')).not.toBe('');
  });

  it('allows only some countries', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('countries'));

    await dialog.select('Visitors from these countries are', 'allow');
    await dialog.fillIn('Countries', 'pt, es');
    await dialog.press('Save');

    expect(await dialog.answer(url)).toMatchObject({ countries: { mode: 'allow', codes: ['PT', 'ES'] } });
    expect(dialog.ref.results).toEqual([true]);
  });

  it('blocks datacenter networks', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('datacenter'));

    await dialog.press('Save');

    expect(await dialog.answer(url)).toMatchObject({ datacenter: true });
  });

  it('lets in only some groups', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('signIn'));

    await dialog.fillIn('Groups allowed in (optional)', 'admins\nsupport');
    await dialog.press('Save');

    expect(await dialog.answer(url)).toMatchObject({ signIn: { groups: ['admins', 'support'], sendIdentity: true } });
  });

  it('refuses a private key where the authority’s certificate goes', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('clientCertificates'));

    await dialog.fillIn('Certificate authority', '-----BEGIN CERTIFICATE-----\n-----BEGIN PRIVATE KEY-----');
    await dialog.press('Save');

    expect(errorOf(dialog.fixture, 'Certificate authority')).not.toBe('');
    dialog.backend.expectNone(url);
  });

  it('asks clients for a certificate', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('clientCertificates'));

    await dialog.fillIn('Certificate authority', '-----BEGIN CERTIFICATE-----');
    await dialog.press('Save');

    expect(await dialog.answer(url)).toMatchObject({ clientCertificates: { authorityPem: '-----BEGIN CERTIFICATE-----', header: null } });
  });

  it('serves only some paths', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('paths'));

    await dialog.fillIn('Paths', '/api/\n/health');
    await dialog.press('Save');

    expect(await dialog.answer(url)).toMatchObject({ paths: ['/api/', '/health'] });
  });

  it('starts a Content Security Policy by only reporting', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('contentSecurityPolicy'));

    await dialog.press('Save');

    expect(await dialog.answer(url)).toMatchObject({ contentSecurityPolicy: { policy: "default-src 'self'", reportOnly: true } });
  });

  it('shows the server’s error on a JSON limit', async () => {
    const dialog = await renderDialog(ExtrasDialog, dataFor('json'));

    await dialog.press('Save');
    await dialog.refuse(url, 'depth', 'required');

    expect(errorOf(dialog.fixture, 'Most nesting')).not.toBe('');
    expect(dialog.ref.results).toEqual([]);
  });
});
