import { Dialog } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Confirmer, Toaster, provideErrorMessages } from '@datapoint/apiary-ui';
import { ProtectionView, Role } from '../api/models';
import { Auth } from '../auth/auth';
import { appMessages } from '../errors/app-messages';
import { AcceptingConfirmer } from '../testing/accepting-confirmer';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { aProblem, aSignedInUser } from '../testing/builders';
import { ClosingDialog } from '../testing/closing-dialog';
import { byRole, choose, queryByRole, settle, textOf } from '../testing/dom';
import { aProtectionView, aRouteSummary, anAttack } from '../testing/protection-builders';
import { AttackDialog } from './attack-dialog';
import { ProtectionPage } from './protection-page';

interface Rendered {
  readonly fixture: ComponentFixture<ProtectionPage>;
  readonly backend: HttpTestingController;
  readonly dialog: ClosingDialog;
}

const shop = { projectId: 'project-1', name: 'Shop', level: null, mode: 'monitor' as const, attack: null };

async function render(view: ProtectionView, role: Role = 'operator'): Promise<Rendered> {
  const dialog = new ClosingDialog();
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([]),
      provideErrorMessages(appMessages),
      { provide: Dialog, useValue: dialog },
      { provide: Confirmer, useValue: new AcceptingConfirmer() },
    ],
  });
  TestBed.inject(Auth).user.set(aSignedInUser({ role }));
  const fixture = TestBed.createComponent(ProtectionPage);
  const backend = TestBed.inject(HttpTestingController);
  fixture.detectChanges();
  backend.expectOne('/api/protection/get').flush(view);
  await answerClusterStatus(backend);
  if (role === 'administrator') {
    (await nextRequest(backend, '/api/protection/list-address-lists')).flush([]);
  }
  await settle(fixture);
  return { fixture, backend, dialog };
}

describe('ProtectionPage', () => {
  it('counts what would have been blocked while monitoring', async () => {
    const view = aProtectionView({ mode: 'monitor', stats: { blocked: 0, wouldBlock: 1234, addresses: 2, bans: 1, wouldBlockByRoute: {}, matchesByReason: {} } });
    const { fixture } = await render(view);

    expect(textOf(fixture)).toContain('Would have blocked, 24 h');
    expect(textOf(fixture)).toContain('From 2 addresses');
  });

  it('warns when routes use countries but the country file is missing', async () => {
    const { fixture } = await render(aProtectionView({ countryFileMissing: true }));

    expect(textOf(fixture)).toContain('The country file is missing');
  });

  it('lists routes with their own settings', async () => {
    const own = aRouteSummary({ routeId: 'route-2', host: 'api.example.com', levelSource: 'route', level: 'basic', exceptions: 2 });
    const { fixture } = await render(aProtectionView({ routes: [aRouteSummary(), own] }));

    expect(textOf(fixture)).toContain('api.example.com');
    expect(textOf(fixture)).toContain('2 exceptions');
    expect(textOf(fixture)).not.toContain('Every route follows its project or the cluster.');
  });

  it('keeps a project’s mode when its level changes', async () => {
    const { fixture, backend } = await render(aProtectionView({ projects: [shop] }));

    choose(byRole<HTMLSelectElement>(fixture, 'combobox', 'Protection level of Shop'), 'strict');
    const request = await nextRequest(backend, '/api/protection/set-project');

    expect(request.request.body).toEqual({ projectId: 'project-1', level: 'strict', mode: 'monitor' });
  });

  it('leaves the cluster default and its lists to Administrators', async () => {
    const { fixture } = await render(aProtectionView());

    expect(byRole<HTMLButtonElement>(fixture, 'button', 'Block it').disabled).toBe(true);
    expect(queryByRole(fixture, 'button', 'Add a list…')).toBeUndefined();
  });

  it('offers Under attack for projects and routes, and every route to Administrators', async () => {
    const { fixture, dialog } = await render(aProtectionView({ projects: [shop], routes: [aRouteSummary()] }), 'administrator');

    byRole(fixture, 'button', 'Turn on Under attack…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(AttackDialog);
    expect((dialog.opened[0].data as { choices: { value: string }[] }).choices.map((c) => c.value)).toEqual(['cluster', 'project:project-1', 'route:route-1']);
  });

  it('only logs, for the whole cluster, when an Administrator says so', async () => {
    const { fixture, backend } = await render(aProtectionView({ level: 'strict' }), 'administrator');

    byRole(fixture, 'button', 'Only log it').click();
    const request = await nextRequest(backend, '/api/protection/set-cluster');
    request.flush(null);

    expect(request.request.body).toEqual({ level: 'strict', mode: 'monitor' });
    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].text).toContain('only log what they would block'));
  });

  it('sends nothing when the mode is already chosen', async () => {
    const { fixture, backend } = await render(aProtectionView(), 'administrator');

    byRole(fixture, 'button', 'Block it').click();
    await settle(fixture);

    backend.expectNone('/api/protection/set-cluster');
  });

  it('reports a mode the server refuses', async () => {
    const { fixture, backend } = await render(aProtectionView({ mode: 'monitor' }), 'administrator');

    byRole(fixture, 'button', 'Block it').click();
    (await nextRequest(backend, '/api/protection/set-cluster')).flush(aProblem(503, 'cluster.upgrading'), { status: 503, statusText: 'Unavailable' });

    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].tone).toBe('error'));
  });

  it('puts a project back on its level when the change is refused', async () => {
    const { fixture, backend } = await render(aProtectionView({ projects: [{ ...shop, level: 'basic', attack: anAttack }] }));
    const select = byRole<HTMLSelectElement>(fixture, 'combobox', 'Protection level of Shop');

    choose(select, 'inherit');
    (await nextRequest(backend, '/api/protection/set-project')).flush(aProblem(503, 'cluster.upgrading'), { status: 503, statusText: 'Unavailable' });
    await settle(fixture);

    expect(select.value).toBe('basic');
    expect(textOf(fixture)).toContain('Under attack');
  });

  it('sums up what a monitoring route changed', async () => {
    const own = aRouteSummary({ level: 'strict', levelSource: 'route', mode: 'monitor', modeSource: 'route', overrides: 1, extras: ['json'] });
    const { fixture } = await render(aProtectionView({ routes: [own, aRouteSummary({ routeId: 'route-2', level: 'off' })] }));

    expect(textOf(fixture)).toContain('Strict, monitoring');
    expect(textOf(fixture)).toContain('1 protection changed · JSON limits');
    expect(textOf(fixture)).toContain('1 off');
  });
});
