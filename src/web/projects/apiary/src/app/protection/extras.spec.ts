import { RouteExtrasView } from '../api/models';
import { noExtras } from '../testing/protection-builders';
import { extrasBody } from './extras-dialog';
import { extrasModel } from './extras-rules';

const extras: RouteExtrasView = {
  ...noExtras,
  countries: { mode: 'block', codes: ['RU'] },
  clientCertificates: { subject: 'CN=Devices', expires: '2030-01-01T00:00:00Z', header: 'X-Client-Subject', authorityPem: '-----BEGIN CERTIFICATE-----' },
};

describe('route extras', () => {
  it('starts from what the route has', () => {
    const model = extrasModel('countries', extras);

    expect(model.countries).toBe('RU');
    expect(model.certificateHeader).toBe('X-Client-Subject');
    expect(model.depth).toBe(32);
  });

  it('keeps the other extras when one changes', () => {
    const model = { ...extrasModel('json', extras), depth: 8, kilobytes: 64 };

    expect(extrasBody('route-1', extras, 'json', model)).toEqual({
      routeId: 'route-1',
      countries: { mode: 'block', codes: ['RU'] },
      datacenter: false,
      signIn: null,
      clientCertificates: { authorityPem: '-----BEGIN CERTIFICATE-----', header: 'X-Client-Subject' },
      paths: null,
      contentSecurityPolicy: null,
      json: { depth: 8, kilobytes: 64 },
    });
  });

  it('turns off only the one asked', () => {
    const body = extrasBody('route-1', extras, 'countries', null) as Record<string, unknown>;

    expect(body['countries']).toBeNull();
    expect(body['clientCertificates']).not.toBeNull();
  });
});
