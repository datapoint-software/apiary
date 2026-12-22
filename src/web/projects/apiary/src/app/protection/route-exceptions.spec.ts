import { TestBed } from '@angular/core/testing';
import { Toaster } from '@datapoint/apiary-ui';
import { ProtectionExemption } from '../api/models';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { byRole, queryByRole, settle, textOf } from '../testing/dom';
import { aProtectionRule } from '../testing/protection-builders';
import { RenderedComponent, renderWithBackend } from '../testing/render-with-backend';
import { ExceptionDialog } from './exception-dialog';
import { RouteExceptions } from './route-exceptions';

const feed: ProtectionExemption = { id: 'exception-1', kind: 'path', path: '/feed', addresses: null, skip: 'files', note: 'Feed readers', at: '2026-11-04T11:00:00Z', by: null };

async function render(exceptions: readonly ProtectionExemption[], canWrite = true, dialogResult?: boolean): Promise<RenderedComponent<RouteExceptions>> {
  const inputs = { routeId: 'route-1', label: 'shop.example.com', exceptions, rules: [aProtectionRule()], canWrite };
  const rendered = renderWithBackend(RouteExceptions, { inputs, dialogResult });
  await answerClusterStatus(rendered.backend);
  await settle(rendered.fixture);
  return rendered;
}

describe('RouteExceptions', () => {
  it('names what each exception skips, and for whom', async () => {
    const partner = { ...feed, id: 'exception-2', kind: 'addresses' as const, path: null, addresses: ['203.0.113.9', '198.51.100.0/24'], skip: 'all' };
    const { fixture } = await render([feed, partner]);

    expect(textOf(fixture)).toContain('/feed*');
    expect(textOf(fixture)).toContain('Every protection skipped for 203.0.113.9, 198.51.100.0/24');
  });

  it('names a rule, even one that was removed', async () => {
    const { fixture } = await render([{ ...feed, skip: 'rule:rule-1' }, { ...feed, id: 'exception-2', skip: 'rule:gone' }]);

    expect(textOf(fixture)).toContain('Rule: Block the export');
    expect(textOf(fixture)).toContain('Rule: gone');
  });

  it('adds an exception', async () => {
    const { fixture, dialog } = await render([], true, true);

    byRole(fixture, 'button', 'Add an exception…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(ExceptionDialog);
    expect(TestBed.inject(Toaster).toasts()[0].heading).toBe('Exception added');
  });

  it('removes an exception', async () => {
    const { fixture, backend } = await render([feed]);

    byRole(fixture, 'button', 'Remove…').click();
    const request = await nextRequest(backend, '/api/protection/remove-exception');
    request.flush(null);

    expect(request.request.body).toEqual({ routeId: 'route-1', exceptionId: 'exception-1' });
    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].text).toBe('Exception removed.'));
  });

  it('is read-only for Viewers', async () => {
    const { fixture } = await render([feed], false);

    expect(queryByRole(fixture, 'button', 'Remove…')).toBeUndefined();
    expect(queryByRole(fixture, 'button', 'Add an exception…')).toBeUndefined();
  });
});
