import { TestBed } from '@angular/core/testing';
import { Toaster } from '@datapoint/apiary-ui';
import { AddressListView, ProtectionView } from '../api/models';
import { answerClusterStatus, nextRequest } from '../testing/backend';
import { byRole, cellsOfRow, definitionOf, settle, textOf } from '../testing/dom';
import { aProtectionView, anAddressList } from '../testing/protection-builders';
import { RenderedComponent, renderWithBackend } from '../testing/render-with-backend';
import { AddressListDialog } from './address-list-dialog';
import { ClusterWidePanel } from './cluster-wide-panel';
import { LimitsDialog } from './limits-dialog';

async function render(lists: readonly AddressListView[], view: ProtectionView = aProtectionView(), dialogResult?: unknown): Promise<RenderedComponent<ClusterWidePanel>> {
  const rendered = renderWithBackend(ClusterWidePanel, { inputs: { view }, dialogResult });
  (await nextRequest(rendered.backend, '/api/protection/list-address-lists')).flush(lists);
  await answerClusterStatus(rendered.backend);
  await settle(rendered.fixture);
  return rendered;
}

describe('ClusterWidePanel', () => {
  it('shows the strictest settings', async () => {
    const { fixture } = await render([], aProtectionView({ tls: 'tls13Only', unknownHosts: 'notFoundPage', hasCountryFile: true }));

    expect(definitionOf(fixture, 'TLS versions')).toBe('TLS 1.3 only');
    expect(definitionOf(fixture, 'Unknown hostnames')).toBe('Apiary’s 404 page');
    expect(textOf(fixture)).toContain('Country file loaded');
  });

  it('shows how each list’s download went', async () => {
    const waiting = anAddressList({ id: 'list-2', name: 'Waiting', purpose: 'block', loadedAt: null });
    const broken = anAddressList({ id: 'list-3', name: 'Broken', purpose: 'datacenter', error: 'timeout' });
    const { fixture } = await render([anAddressList(), waiting, broken]);

    expect(cellsOfRow(fixture, 'Tor exits')).toContain('Flagged in Security events');
    expect(cellsOfRow(fixture, 'Waiting')).toContain('Downloading');
    expect(cellsOfRow(fixture, 'Broken')).toContain('Download failed');
  });

  it('edits the limits', async () => {
    const { fixture, dialog } = await render([], aProtectionView(), true);

    byRole(fixture, 'button', 'Edit limits…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(LimitsDialog);
    expect(TestBed.inject(Toaster).toasts()[0].heading).toBe('Limits saved');
  });

  it('adds a list', async () => {
    const { fixture, dialog } = await render([], aProtectionView(), 'Tor exits');

    byRole(fixture, 'button', 'Add a list…').click();
    await settle(fixture);

    expect(dialog.opened[0].component).toBe(AddressListDialog);
    expect(TestBed.inject(Toaster).toasts()[0].heading).toBe('List added');
  });

  it('removes a list', async () => {
    const { fixture, backend, confirmer } = await render([anAddressList()]);

    byRole(fixture, 'button', 'Remove…').click();
    const request = await nextRequest(backend, '/api/protection/remove-address-list');
    request.flush(null);

    expect(confirmer.asked[0].heading).toBe('Remove Tor exits?');
    expect(request.request.body).toEqual({ id: 'list-1' });
    await vi.waitFor(() => expect(TestBed.inject(Toaster).toasts()[0].text).toBe('Tor exits removed.'));
  });
});
