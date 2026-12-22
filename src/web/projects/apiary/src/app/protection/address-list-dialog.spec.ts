import { errorOf } from '../testing/dom';
import { RenderedDialog, renderDialog } from '../testing/render-dialog';
import { AddressListDialog } from './address-list-dialog';

async function acceptTerms({ fixture }: RenderedDialog<AddressListDialog>): Promise<void> {
  (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type="checkbox"]')?.click();
  await fixture.whenStable();
}

describe('AddressListDialog', () => {
  it('asks for a name, an https address and the terms', async () => {
    const dialog = await renderDialog(AddressListDialog);

    await dialog.fillIn('Address of the list', 'http://lists.example.com/bad.txt');
    await dialog.press('Add list');

    expect(errorOf(dialog.fixture, 'Name')).toBe('Fill this in.');
    expect(errorOf(dialog.fixture, 'Address of the list')).not.toBe('');
    dialog.backend.expectNone('/api/protection/add-address-list');
  });

  it('refuses a name that is too long', async () => {
    const dialog = await renderDialog(AddressListDialog);

    await dialog.fillIn('Name', 'a'.repeat(101));
    await dialog.press('Add list');

    expect(errorOf(dialog.fixture, 'Name')).toContain('100');
  });

  it('adds a list that only flags, and closes with its name', async () => {
    const dialog = await renderDialog(AddressListDialog);

    await dialog.fillIn('Name', ' Tor exits ');
    await dialog.fillIn('Address of the list', 'https://lists.example.com/tor.txt');
    await acceptTerms(dialog);
    await dialog.press('Add list');
    const body = await dialog.answer('/api/protection/add-address-list', 'list-1');

    expect(body).toEqual({ name: 'Tor exits', url: 'https://lists.example.com/tor.txt', purpose: 'flag' });
    expect(dialog.ref.results).toEqual(['Tor exits']);
  });
});
