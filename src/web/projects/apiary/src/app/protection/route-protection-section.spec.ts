import { Dialog } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Confirmer, provideErrorMessages } from '@datapoint/apiary-ui';
import { RouteProtectionView } from '../api/models';
import { appMessages } from '../errors/app-messages';
import { AcceptingConfirmer } from '../testing/accepting-confirmer';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { ClosingDialog } from '../testing/closing-dialog';
import { byLabel, byRole, choose, settle, textOf } from '../testing/dom';
import { aRouteProtection, anAttack, noExtras } from '../testing/protection-builders';
import { RouteProtectionSection } from './route-protection-section';

interface Rendered {
  readonly fixture: ComponentFixture<RouteProtectionSection>;
  readonly backend: HttpTestingController;
}

async function render(view: RouteProtectionView | null, stack?: string): Promise<Rendered> {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), provideErrorMessages(appMessages), { provide: Dialog, useValue: new ClosingDialog() }, { provide: Confirmer, useValue: new AcceptingConfirmer() }],
  });
  const fixture = TestBed.createComponent(RouteProtectionSection);
  fixture.componentRef.setInput('routeId', view?.routeId);
  fixture.componentRef.setInput('label', 'shop.example.com');
  fixture.componentRef.setInput('stack', stack);
  fixture.componentRef.setInput('canWrite', true);
  const backend = TestBed.inject(HttpTestingController);
  fixture.detectChanges();
  if (view) {
    backend.expectOne('/api/protection/get-route').flush(view);
    backend.expectOne('/api/protection/list-rules').flush([]);
  }
  await answerClusterStatus(backend);
  await settle(fixture);
  return { fixture, backend };
}

describe('RouteProtectionSection', () => {
  it('explains that new routes follow their project', async () => {
    const { fixture } = await render(null);

    expect(textOf(fixture)).toContain('New routes follow their project’s protection.');
  });

  it('turns one protection on over the level', async () => {
    const { fixture, backend } = await render(aRouteProtection());

    choose(byRole<HTMLSelectElement>(fixture, 'combobox', 'Setting for Cookie hardening'), 'on');
    const request = await nextRequest(backend, '/api/protection/set-override');

    expect(request.request.body).toEqual({ routeId: 'route-1', protection: 'cookies', on: true, note: null });
  });

  it('keeps the single protections open while a change reloads them', async () => {
    const { fixture, backend } = await render(aRouteProtection());
    const details = (fixture.nativeElement as HTMLElement).querySelector('details');

    choose(byRole<HTMLSelectElement>(fixture, 'combobox', 'Setting for Cookie hardening'), 'on');
    (await nextRequest(backend, '/api/protection/set-override')).flush(null);
    await nextRequest(backend, '/api/protection/get-route');
    fixture.detectChanges();

    expect(details).not.toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector('details')).toBe(details);
  });

  it('shows nothing of the previous route while another loads', async () => {
    const { fixture, backend } = await render(aRouteProtection());

    fixture.componentRef.setInput('routeId', 'route-2');
    fixture.detectChanges();
    await nextRequest(backend, '/api/protection/get-route');

    expect((fixture.nativeElement as HTMLElement).querySelector('details')).toBeNull();
  });

  it('keeps the route’s mode when its level changes', async () => {
    const { fixture, backend } = await render(aRouteProtection({ ownMode: 'monitor' }));

    choose(byLabel<HTMLSelectElement>(fixture, 'Level'), 'strict');
    const request = await nextRequest(backend, '/api/protection/set-route');

    expect(request.request.body).toEqual({ routeId: 'route-1', level: 'strict', mode: 'monitor' });
  });

  it('keeps the route’s level when its mode changes', async () => {
    const { fixture, backend } = await render(aRouteProtection({ ownLevel: 'basic' }));

    choose(byLabel<HTMLSelectElement>(fixture, 'When a request matches'), 'monitor');
    const request = await nextRequest(backend, '/api/protection/set-route');

    expect(request.request.body).toEqual({ routeId: 'route-1', level: 'basic', mode: 'monitor' });
  });

  it('ends Under attack on the route', async () => {
    const { fixture, backend } = await render(aRouteProtection({ attack: anAttack }));

    byRole(fixture, 'button', 'End now').click();
    const request = await nextRequest(backend, '/api/protection/end-attack');

    expect(request.request.body).toEqual({ scope: 'route', id: 'route-1' });
  });

  it('locks the level a stack sets', async () => {
    const { fixture } = await render(aRouteProtection(), 'shop');

    expect(byLabel<HTMLSelectElement>(fixture, 'Level').disabled).toBe(true);
  });

  it('signs everyone out of a route that asks visitors to sign in', async () => {
    const extras = { ...noExtras, signIn: { groups: ['admins'], sendIdentity: true } };
    const { fixture, backend } = await render(aRouteProtection({ extras }));

    byRole<HTMLButtonElement>(fixture, 'button', 'Sign everyone out…').click();
    const request = await nextRequest(backend, '/api/protection/sign-out-route');

    expect(request.request.body).toEqual({ routeId: aRouteProtection().routeId });
  });

  it('turns off one extra and keeps the others', async () => {
    const extras = { ...noExtras, paths: ['/api/'], json: { depth: 8, kilobytes: 64 } };
    const { fixture, backend } = await render(aRouteProtection({ extras }));

    const turnOff = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button')].filter((b) => b.textContent?.trim() === 'Turn off');
    turnOff[0].click();
    const request = await nextRequest(backend, '/api/protection/set-extras');

    expect(request.request.body).toMatchObject({ paths: null, json: { depth: 8, kilobytes: 64 } });
  });
});
