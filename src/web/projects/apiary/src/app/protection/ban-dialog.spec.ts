import { errorOf } from '../testing/dom';
import { renderDialog } from '../testing/render-dialog';
import { BanDialog } from './ban-dialog';

describe('BanDialog', () => {
  it('asks for an address', async () => {
    const dialog = await renderDialog(BanDialog, { address: '' });

    await dialog.press('Ban address');

    expect(errorOf(dialog.fixture, 'Address or network')).toBe('Fill this in.');
  });

  it('refuses a network too wide to ban', async () => {
    const dialog = await renderDialog(BanDialog, { address: '10.0.0.0/8' });

    await dialog.press('Ban address');

    expect(errorOf(dialog.fixture, 'Address or network')).not.toBe('');
    dialog.backend.expectNone('/api/protection/ban');
  });

  it('refuses a note that is too long', async () => {
    const dialog = await renderDialog(BanDialog, { address: '198.51.100.77' });

    await dialog.fillIn('Why (optional)', 'a'.repeat(201));
    await dialog.press('Ban address');

    expect(errorOf(dialog.fixture, 'Why (optional)')).toContain('200');
  });

  it('bans the address of an event for a day, without a note', async () => {
    const dialog = await renderDialog(BanDialog, { address: '198.51.100.77' });

    await dialog.press('Ban address');

    expect(await dialog.answer('/api/protection/ban')).toEqual({ network: '198.51.100.77', hours: 24, note: null });
    expect(dialog.ref.results).toEqual(['198.51.100.77']);
  });

  it('shows the server’s error on the address', async () => {
    const dialog = await renderDialog(BanDialog, { address: '198.51.100.77' });

    await dialog.press('Ban address');
    await dialog.refuse('/api/protection/ban', 'network', 'protection.banNetwork');

    expect(errorOf(dialog.fixture, 'Address or network')).not.toBe('');
    expect(dialog.ref.results).toEqual([]);
  });
});
