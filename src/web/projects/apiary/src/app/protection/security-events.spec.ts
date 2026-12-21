import { Dialog } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideErrorMessages } from '@datapoint/apiary-ui';
import { SecurityEventView } from '../api/models';
import { Auth } from '../auth/auth';
import { appMessages } from '../errors/app-messages';
import { answerClusterStatus } from '../testing/backend';
import { aSignedInUser } from '../testing/builders';
import { ClosingDialog } from '../testing/closing-dialog';
import { byRole, settle } from '../testing/dom';
import { aProtectionView, aRouteSummary, aSecurityEvent } from '../testing/protection-builders';
import { BanDialog } from './ban-dialog';
import { EventDialog, EventDialogData } from './event-dialog';
import { SecurityEvents, matchesFilter } from './security-events';

async function render(events: SecurityEventView[], choice?: string): Promise<{ fixture: ComponentFixture<SecurityEvents>; dialog: ClosingDialog }> {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date('2026-11-04T12:00:00Z'));
  const dialog = new ClosingDialog(choice);
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), provideErrorMessages(appMessages), { provide: Dialog, useValue: dialog }],
  });
  TestBed.inject(Auth).user.set(aSignedInUser({ role: 'operator' }));
  const fixture = TestBed.createComponent(SecurityEvents);
  const backend = TestBed.inject(HttpTestingController);
  fixture.detectChanges();
  backend.expectOne('/api/protection/list-events').flush(events);
  backend.expectOne('/api/protection/get').flush(aProtectionView({ routes: [aRouteSummary()] }));
  backend.expectOne('/api/protection/list-rules').flush([]);
  await answerClusterStatus(backend);
  await settle(fixture);
  return { fixture, dialog };
}

function rows(fixture: ComponentFixture<unknown>): number {
  return (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr').length;
}

afterEach(() => vi.useRealTimers());

describe('SecurityEvents', () => {
  it('groups bans and challenges with blocked requests', () => {
    expect(matchesFilter(aSecurityEvent({ outcome: 'banned' }), 'blocked')).toBe(true);
    expect(matchesFilter(aSecurityEvent({ outcome: 'wouldBlock' }), 'blocked')).toBe(false);
    expect(matchesFilter(aSecurityEvent({ outcome: 'wouldBlock' }), 'wouldBlock')).toBe(true);
  });

  it('filters by result', async () => {
    const { fixture } = await render([aSecurityEvent(), aSecurityEvent({ reference: 'ap-2', outcome: 'wouldBlock' })]);

    byRole(fixture, 'button', 'Would block').click();
    await settle(fixture);

    expect(rows(fixture)).toBe(1);
  });

  it('opens a ban for the event’s address when asked from its details', async () => {
    const { fixture, dialog } = await render([aSecurityEvent()], 'ban');

    byRole(fixture, 'button', 'Details').click();
    await settle(fixture);

    expect(dialog.opened.map((d) => d.component)).toEqual([EventDialog, BanDialog]);
    expect(dialog.opened[1].data).toEqual({ address: '203.0.113.9' });
    expect((dialog.opened[0].data as EventDialogData).route?.routeId).toBe('route-1');
  });
});
