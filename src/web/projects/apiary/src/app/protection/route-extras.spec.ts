import { TestBed } from '@angular/core/testing';
import { Toaster } from '@datapoint/apiary-ui';
import { RouteExtrasView } from '../api/models';
import { answerClusterStatus } from '../testing/backend';
import { byRole, settle, textOf } from '../testing/dom';
import { aRouteProtection, noExtras } from '../testing/protection-builders';
import { RenderedComponent, renderWithBackend } from '../testing/render-with-backend';
import { ExtrasDialog } from './extras-dialog';
import { RouteExtras } from './route-extras';

async function render(extras: RouteExtrasView, dialogResult?: boolean): Promise<RenderedComponent<RouteExtras>> {
  const inputs = { view: aRouteProtection({ extras }), label: 'shop.example.com', canWrite: true };
  const rendered = renderWithBackend(RouteExtras, { inputs, dialogResult });
  await answerClusterStatus(rendered.backend);
  await settle(rendered.fixture);
  return rendered;
}

describe('RouteExtras', () => {
  it.each<[string, Partial<RouteExtrasView>]>([
    ['Only PT, ES', { countries: { mode: 'allow', codes: ['PT', 'ES'] } }],
    ['Blocks RU', { countries: { mode: 'block', codes: ['RU'] } }],
    ['Anyone who signs in', { signIn: { groups: [], sendIdentity: false } }],
    ['Only reporting', { contentSecurityPolicy: { policy: "default-src 'self'", reportOnly: true } }],
    ['8 levels, 64 KB', { json: { depth: 8, kilobytes: 64 } }],
  ])('sums up “%s”', async (summary, extras) => {
    const { fixture } = await render({ ...noExtras, ...extras });

    expect(textOf(fixture)).toContain(summary);
  });

  it('opens the dialog of the extra to turn on', async () => {
    const { fixture, dialog } = await render(noExtras, true);

    byRole(fixture, 'button', 'Turn on…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(ExtrasDialog);
    expect(dialog.opened[0].data).toMatchObject({ kind: 'countries', routeId: 'route-1' });
    expect(TestBed.inject(Toaster).toasts()[0].heading).toBe('Countries saved');
  });
});
