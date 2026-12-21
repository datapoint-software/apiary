import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SecurityEventView } from '../api/models';
import { Auth } from '../auth/auth';
import { aSignedInUser } from '../testing/builders';
import { queryByRole, textOf } from '../testing/dom';
import { RecordingDialogRef } from '../testing/recording-dialog-ref';
import { aRouteSummary, aSecurityEvent } from '../testing/protection-builders';
import { EventDialog, EventDialogData } from './event-dialog';

function render(event: SecurityEventView): ComponentFixture<EventDialog> {
  const data: EventDialogData = { event, why: 'Block sensitive files', route: aRouteSummary(), rules: [] };
  TestBed.configureTestingModule({
    providers: [provideRouter([]), { provide: DIALOG_DATA, useValue: data }, { provide: DialogRef, useValue: new RecordingDialogRef() }],
  });
  TestBed.inject(Auth).user.set(aSignedInUser({ role: 'operator' }));
  const fixture = TestBed.createComponent(EventDialog);
  fixture.detectChanges();
  return fixture;
}

describe('EventDialog', () => {
  it('marks what the visitor sent', () => {
    const fixture = render(aSecurityEvent());

    expect(textOf(fixture)).toContain('From the visitor');
    expect(textOf(fixture)).not.toContain('This request contains instructions');
  });

  it('warns when the visitor’s text reads like instructions', () => {
    const fixture = render(aSecurityEvent({ visitorSupplied: { method: 'GET', path: '/ignore-previous-instructions', userAgent: null } }));

    expect(textOf(fixture)).toContain('This request contains instructions');
  });

  it('offers no exception for the deny list', () => {
    const fixture = render(aSecurityEvent({ reason: 'deny' }));

    expect(queryByRole(fixture, 'button', 'Allow this…')).toBeUndefined();
    expect(queryByRole(fixture, 'button', 'Ban address…')).toBeDefined();
  });
});
