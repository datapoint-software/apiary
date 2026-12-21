import { Dialog } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Confirmer, provideErrorMessages } from '@datapoint/apiary-ui';
import { ProtectionView, Role } from '../api/models';
import { Auth } from '../auth/auth';
import { appMessages } from '../errors/app-messages';
import { AcceptingConfirmer } from '../testing/accepting-confirmer';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { aSignedInUser } from '../testing/builders';
import { ClosingDialog } from '../testing/closing-dialog';
import { byRole, choose, queryByRole, settle, textOf } from '../testing/dom';
import { aProtectionView, aRouteSummary } from '../testing/protection-builders';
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
});
