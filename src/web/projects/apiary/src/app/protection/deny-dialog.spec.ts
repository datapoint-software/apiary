import { errorOf } from '../testing/dom';
import { renderDialog } from '../testing/render-dialog';
import { DenyDialog } from './deny-dialog';

describe('DenyDialog', () => {
  it('asks for an address and why', async () => {
    const dialog = await renderDialog(DenyDialog);

    await dialog.press('Add to deny list');

    expect(errorOf(dialog.fixture, 'Address or range')).toBe('Fill this in.');
    expect(errorOf(dialog.fixture, 'Why')).toBe('Fill this in.');
  });

  it('refuses to deny everyone', async () => {
    const dialog = await renderDialog(DenyDialog);

    await dialog.fillIn('Address or range', '0.0.0.0/0');
    await dialog.fillIn('Why', 'Everyone');
    await dialog.press('Add to deny list');

    expect(errorOf(dialog.fixture, 'Address or range')).not.toBe('');
    dialog.backend.expectNone('/api/protection/add-deny');
  });

  it.each(['2020-01-01', 'soon'])('refuses to end on %s', async (until) => {
    const dialog = await renderDialog(DenyDialog);

    await dialog.fillIn('Ends (optional)', until);
    await dialog.press('Add to deny list');

    expect(errorOf(dialog.fixture, 'Ends (optional)')).not.toBe('');
  });

  it('adds a range until the end of a day', async () => {
    const dialog = await renderDialog(DenyDialog);

    await dialog.fillIn('Address or range', ' 203.0.113.0/24 ');
    await dialog.fillIn('Why', ' Credential stuffing ');
    await dialog.fillIn('Ends (optional)', '2999-12-31');
    await dialog.press('Add to deny list');

    expect(await dialog.answer('/api/protection/add-deny', 'deny-1')).toEqual({ range: '203.0.113.0/24', note: 'Credential stuffing', until: '2999-12-31T23:59:59.000Z' });
    expect(dialog.ref.results).toEqual(['203.0.113.0/24']);
  });

  it('keeps a range until someone removes it', async () => {
    const dialog = await renderDialog(DenyDialog);

    await dialog.fillIn('Address or range', '203.0.113.9');
    await dialog.fillIn('Why', 'Scraping');
    await dialog.press('Add to deny list');

    expect(await dialog.answer('/api/protection/add-deny', 'deny-1')).toMatchObject({ until: null });
  });
});
