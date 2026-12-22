import { Dialog } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Confirmer, provideErrorMessages } from '@datapoint/apiary-ui';
import { Role } from '../api/models';
import { Auth } from '../auth/auth';
import { appMessages } from '../errors/app-messages';
import { AcceptingConfirmer } from './accepting-confirmer';
import { aSignedInUser } from './builders';
import { ClosingDialog } from './closing-dialog';

export interface RenderOptions {
  readonly role?: Role;
  readonly inputs?: Readonly<Record<string, unknown>>;
  readonly dialogResult?: unknown;
}

export interface RenderedComponent<T> {
  readonly fixture: ComponentFixture<T>;
  readonly backend: HttpTestingController;
  readonly dialog: ClosingDialog;
  readonly confirmer: AcceptingConfirmer;
}

export function renderWithBackend<T>(component: Type<T>, { role = 'administrator', inputs = {}, dialogResult }: RenderOptions = {}): RenderedComponent<T> {
  const dialog = new ClosingDialog(dialogResult);
  const confirmer = new AcceptingConfirmer();
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([]),
      provideErrorMessages(appMessages),
      { provide: Dialog, useValue: dialog },
      { provide: Confirmer, useValue: confirmer },
    ],
  });
  TestBed.inject(Auth).user.set(aSignedInUser({ role }));
  const fixture = TestBed.createComponent(component);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  fixture.detectChanges();
  return { fixture, backend: TestBed.inject(HttpTestingController), dialog, confirmer };
}
