import { byLabel, errorOf, settle, textOf } from '../testing/dom';
import { aProtectionRule } from '../testing/protection-builders';
import { RenderedDialog, renderDialog } from '../testing/render-dialog';
import { ExceptionDialog, ExceptionDialogData } from './exception-dialog';

const data: ExceptionDialogData = { routeId: 'route-1', label: 'shop.example.com', rules: [aProtectionRule()] };

async function chooseAddresses({ fixture }: RenderedDialog<ExceptionDialog>): Promise<void> {
  (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type="radio"][value="addresses"]')?.click();
  await settle(fixture);
}

describe('ExceptionDialog', () => {
  it('offers every protection and the cluster’s own rules', async () => {
    const { fixture } = await renderDialog(ExceptionDialog, data);

    expect(byLabel<HTMLSelectElement>(fixture, 'Skip').value).toBe('all');
    expect(textOf(fixture)).toContain('Rule: Block the export');
  });

  it('asks why, and for a path that starts with a slash', async () => {
    const dialog = await renderDialog(ExceptionDialog, data);

    await dialog.fillIn('Path', 'feed');
    await dialog.press('Add exception');

    expect(errorOf(dialog.fixture, 'Path')).not.toBe('');
    expect(errorOf(dialog.fixture, 'Why')).toBe('Fill this in.');
  });

  it('starts from the event it came from', async () => {
    const dialog = await renderDialog(ExceptionDialog, { ...data, skip: 'files', path: '/feed' });

    await dialog.fillIn('Why', 'Feed readers');
    await dialog.press('Add exception');

    expect(textOf(dialog.fixture)).toContain('The protection that blocked the request.');
    expect(await dialog.answer('/api/protection/add-exception', 'exception-1')).toEqual({
      routeId: 'route-1',
      kind: 'path',
      skip: 'files',
      note: 'Feed readers',
      path: '/feed',
      addresses: null,
    });
  });

  it('skips protection for addresses, one per line', async () => {
    const dialog = await renderDialog(ExceptionDialog, data);

    await chooseAddresses(dialog);
    await dialog.fillIn('Addresses', '203.0.113.9\n\n198.51.100.0/24');
    await dialog.fillIn('Why', 'Monitoring');
    await dialog.press('Add exception');

    expect(await dialog.answer('/api/protection/add-exception', 'exception-1')).toMatchObject({
      kind: 'addresses',
      path: null,
      addresses: ['203.0.113.9', '198.51.100.0/24'],
    });
  });

  it('asks for at least one address', async () => {
    const dialog = await renderDialog(ExceptionDialog, data);

    await chooseAddresses(dialog);
    await dialog.press('Add exception');

    expect(errorOf(dialog.fixture, 'Addresses')).toBe('Fill this in.');
  });

  it('shows the server’s error on the path', async () => {
    const dialog = await renderDialog(ExceptionDialog, data);

    await dialog.fillIn('Why', 'Feed readers');
    await dialog.press('Add exception');
    await dialog.refuse('/api/protection/add-exception', 'path', 'path.invalid');

    expect(errorOf(dialog.fixture, 'Path')).not.toBe('');
    expect(dialog.ref.results).toEqual([]);
  });
});
