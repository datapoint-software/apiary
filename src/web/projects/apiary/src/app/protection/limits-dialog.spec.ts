import { errorOf } from '../testing/dom';
import { aProtectionView } from '../testing/protection-builders';
import { renderDialog } from '../testing/render-dialog';
import { LimitsDialog } from './limits-dialog';

describe('LimitsDialog', () => {
  it('refuses a limit that would cut off real visitors', async () => {
    const dialog = await renderDialog(LimitsDialog, aProtectionView());

    await dialog.fillIn('Connections per address', '1');
    await dialog.press('Save limits');

    expect(errorOf(dialog.fixture, 'Connections per address')).not.toBe('');
    dialog.backend.expectNone('/api/protection/set-connections');
  });

  it('changes one limit and keeps the others', async () => {
    const dialog = await renderDialog(LimitsDialog, aProtectionView());

    await dialog.fillIn('Connections per address', '500');
    await dialog.select('TLS versions', 'tls13Only');
    await dialog.press('Save limits');

    expect(await dialog.answer('/api/protection/set-connections')).toEqual({
      ...aProtectionView().limits,
      connectionsPerAddress: 500,
      tls: 'tls13Only',
      unknownHosts: 'close',
    });
    expect(dialog.ref.results).toEqual([true]);
  });

  it('stays open when the server refuses', async () => {
    const dialog = await renderDialog(LimitsDialog, aProtectionView());

    await dialog.press('Save limits');
    await dialog.refuse('/api/protection/set-connections', 'headerKilobytes', 'required');

    expect(errorOf(dialog.fixture, 'Largest request headers')).not.toBe('');
    expect(dialog.ref.results).toEqual([]);
  });
});
