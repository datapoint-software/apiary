import { TestBed } from '@angular/core/testing';
import { Toaster } from '@datapoint/apiary-ui';
import { ProtectionView } from '../api/models';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { aProblem } from '../testing/builders';
import { byRole, queryByRole, settle, textOf } from '../testing/dom';
import { aProtectionView, aRouteSummary, anAttack } from '../testing/protection-builders';
import { RenderOptions, RenderedComponent, renderWithBackend } from '../testing/render-with-backend';
import { ProtectionBanners } from './protection-banners';
import { TurnOnDialog } from './turn-on-dialog';

const upgrading = aProtectionView({ mode: 'monitor', upgrade: { version: '1.0.0', at: '2026-11-04T11:00:00Z' } });

async function render(view: ProtectionView, options: RenderOptions = {}): Promise<RenderedComponent<ProtectionBanners>> {
  const rendered = renderWithBackend(ProtectionBanners, { ...options, inputs: { view } });
  await answerClusterStatus(rendered.backend);
  await settle(rendered.fixture);
  return rendered;
}

describe('ProtectionBanners', () => {
  it('shows every scope under attack', async () => {
    const projects = [{ projectId: 'project-1', name: 'Shop', level: null, mode: null, attack: anAttack }];
    const { fixture } = await render(aProtectionView({ attack: anAttack, projects, routes: [aRouteSummary({ attack: { ...anAttack, by: null } })] }));

    expect(textOf(fixture)).toContain('by ana@example.com');
    expect(textOf(fixture)).toContain('by someone');
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('ap-banner')).toHaveLength(3);
  });

  it('ends an attack on every route', async () => {
    const { fixture, backend } = await render(aProtectionView({ attack: anAttack }));

    byRole(fixture, 'button', 'End now').click();
    (await nextRequest(backend, '/api/protection/end-cluster-attack')).flush(null);

    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].text).toContain('Under attack ended.'));
  });

  it('ends an attack on one route', async () => {
    const { fixture, backend } = await render(aProtectionView({ routes: [aRouteSummary({ attack: anAttack })] }));

    byRole(fixture, 'button', 'End now').click();
    const request = await nextRequest(backend, '/api/protection/end-attack');

    expect(request.request.body).toEqual({ scope: 'route', id: 'route-1' });
  });

  it('reports an attack that couldn’t be ended', async () => {
    const { fixture, backend } = await render(aProtectionView({ attack: anAttack }));

    byRole(fixture, 'button', 'End now').click();
    (await nextRequest(backend, '/api/protection/end-cluster-attack')).flush(aProblem(503, 'cluster.upgrading'), { status: 503, statusText: 'Unavailable' });

    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].tone).toBe('error'));
  });

  it('lets an Administrator turn protection on after an upgrade', async () => {
    const { fixture, dialog } = await render(upgrading, { dialogResult: true });

    byRole(fixture, 'button', 'Turn on protection…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(TurnOnDialog);
    expect(TestBed.inject(Toaster).toasts()[0].heading).toBe('Protection on');
  });

  it('only tells Operators that protection is monitoring', async () => {
    const { fixture } = await render(upgrading, { role: 'operator' });

    expect(textOf(fixture)).toContain('Since the upgrade to 1.0.0');
    expect(queryByRole(fixture, 'button', 'Turn on protection…')).toBeUndefined();
  });
});
