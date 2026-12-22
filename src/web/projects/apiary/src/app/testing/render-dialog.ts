import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideErrorMessages } from '@datapoint/apiary-ui';
import { expect, vi } from 'vitest';
import { appMessages } from '../errors/app-messages';
import { nextRequest } from './backend';
import { aProblem } from './builders';
import { byLabel, byRole, choose, settle, type } from './dom';
import { RecordingDialogRef } from './recording-dialog-ref';

export class RenderedDialog<T> {
  constructor(
    readonly fixture: ComponentFixture<T>,
    readonly backend: HttpTestingController,
    readonly ref: RecordingDialogRef,
  ) {}

  async fillIn(label: string, value: string): Promise<void> {
    type(byLabel(this.fixture, label), value);
    await settle(this.fixture);
  }

  async select(label: string, value: string): Promise<void> {
    choose(byLabel<HTMLSelectElement>(this.fixture, label), value);
    await settle(this.fixture);
  }

  async press(button: string): Promise<void> {
    byRole(this.fixture, 'button', button).click();
    await settle(this.fixture);
  }

  async answer(url: string, result: string | object | null = null): Promise<unknown> {
    const request = await nextRequest(this.backend, url);
    request.flush(result);
    await vi.waitFor(() => expect(this.ref.results).toHaveLength(1));
    return request.request.body;
  }

  async refuse(url: string, field: string, code: string): Promise<void> {
    (await nextRequest(this.backend, url)).flush(aProblem(400, 'validation.failed', [{ field, code }]), { status: 400, statusText: 'Bad Request' });
    await settle(this.fixture);
  }
}

export async function renderDialog<T>(component: Type<T>, data: unknown = null): Promise<RenderedDialog<T>> {
  const ref = new RecordingDialogRef();
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([]),
      provideErrorMessages(appMessages),
      { provide: DIALOG_DATA, useValue: data },
      { provide: DialogRef, useValue: ref },
    ],
  });
  const fixture = TestBed.createComponent(component);
  fixture.detectChanges();
  await settle(fixture);
  return new RenderedDialog(fixture, TestBed.inject(HttpTestingController), ref);
}
