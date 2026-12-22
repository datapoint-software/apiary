import { TestBed } from '@angular/core/testing';
import { Toaster } from '@datapoint/apiary-ui';
import { ProjectProtectionView, Role } from '../api/models';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { aProblem } from '../testing/builders';
import { byRole, queryByRole, settle, textOf } from '../testing/dom';
import { aProtectionView, aRouteSummary, anAttack } from '../testing/protection-builders';
import { RenderedComponent, renderWithBackend } from '../testing/render-with-backend';
import { AttackDialog } from './attack-dialog';
import { ProjectProtectionPanel } from './project-protection-panel';

const shop: ProjectProtectionView = { projectId: 'project-1', name: 'Shop', level: null, mode: null, attack: null };

async function render(project: ProjectProtectionView, role: Role = 'operator'): Promise<RenderedComponent<ProjectProtectionPanel>> {
  const rendered = renderWithBackend(ProjectProtectionPanel, { role, inputs: { projectId: 'project-1', name: 'Shop' } });
  const routes = [aRouteSummary({ levelSource: 'route' })];
  (await nextRequest(rendered.backend, '/api/protection/get')).flush(aProtectionView({ projects: [project], routes }));
  await answerClusterStatus(rendered.backend);
  await settle(rendered.fixture);
  return rendered;
}

function radio({ fixture }: RenderedComponent<ProjectProtectionPanel>, index: number): HTMLInputElement {
  return (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLInputElement>('input[type="radio"]')[index];
}

describe('ProjectProtectionPanel', () => {
  it('starts its own level from the cluster’s', async () => {
    const panel = await render(shop);

    radio(panel, 1).click();
    const request = await nextRequest(panel.backend, '/api/protection/set-project');

    expect(textOf(panel.fixture)).toContain('1 route has its own level.');
    expect(request.request.body).toEqual({ projectId: 'project-1', level: 'standard', mode: null });
  });

  it('follows the cluster again', async () => {
    const panel = await render({ ...shop, level: 'strict', mode: 'monitor' });

    radio(panel, 0).click();
    const request = await nextRequest(panel.backend, '/api/protection/set-project');

    expect(request.request.body).toEqual({ projectId: 'project-1', level: null, mode: 'monitor' });
  });

  it('goes back to the level it had when a change is refused', async () => {
    const panel = await render({ ...shop, level: 'strict' });
    const basic = (panel.fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[value="basic"]');

    basic?.click();
    await settle(panel.fixture);
    (await nextRequest(panel.backend, '/api/protection/set-project')).flush(aProblem(503, 'cluster.upgrading'), { status: 503, statusText: 'Unavailable' });
    await settle(panel.fixture);

    expect(TestBed.inject(Toaster).toasts()[0].tone).toBe('error');
    expect((panel.fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[value="strict"]')?.checked).toBe(true);
  });

  it('turns on Under attack for the project', async () => {
    const { fixture, dialog } = await render(shop);

    byRole(fixture, 'button', 'Turn on Under attack…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(AttackDialog);
    expect(dialog.opened[0].data).toMatchObject({ preset: 'project:project-1' });
  });

  it('ends Under attack', async () => {
    const { fixture, backend } = await render({ ...shop, attack: anAttack });

    byRole(fixture, 'button', 'End now').click();
    const request = await nextRequest(backend, '/api/protection/end-attack');
    request.flush(null);

    expect(request.request.body).toEqual({ scope: 'project', id: 'project-1' });
    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].heading).toBe('Under attack ended'));
  });

  it('reports when Under attack can’t be ended', async () => {
    const { fixture, backend } = await render({ ...shop, attack: anAttack });

    byRole(fixture, 'button', 'End now').click();
    (await nextRequest(backend, '/api/protection/end-attack')).flush(aProblem(503, 'cluster.upgrading'), { status: 503, statusText: 'Unavailable' });

    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].tone).toBe('error'));
  });

  it('is read-only for Viewers', async () => {
    const panel = await render(shop, 'viewer');

    expect(radio(panel, 0).disabled).toBe(true);
    expect(queryByRole(panel.fixture, 'button', 'Turn on Under attack…')).toBeUndefined();
  });
});
