import { renderDialog } from '../testing/render-dialog';
import { AttackDialog, AttackDialogData } from './attack-dialog';

const data: AttackDialogData = {
  choices: [
    { value: 'cluster', label: 'Every route' },
    { value: 'route:route-1', label: 'shop.example.com' },
  ],
  preset: 'cluster',
};

describe('AttackDialog', () => {
  it('starts on every route for an hour', async () => {
    const dialog = await renderDialog(AttackDialog, data);

    await dialog.press('Turn on Under attack');

    expect(await dialog.answer('/api/protection/start-cluster-attack')).toEqual({ hours: 1 });
    expect(dialog.ref.results).toEqual([true]);
  });

  it('starts on one route for as long as asked', async () => {
    const dialog = await renderDialog(AttackDialog, data);

    await dialog.select('For', 'route:route-1');
    await dialog.select('Until', '6');
    await dialog.press('Turn on Under attack');

    expect(await dialog.answer('/api/protection/start-attack')).toEqual({ scope: 'route', id: 'route-1', hours: 6 });
  });

  it('stays open when the server refuses', async () => {
    const dialog = await renderDialog(AttackDialog, data);

    await dialog.press('Turn on Under attack');
    await dialog.refuse('/api/protection/start-cluster-attack', 'hours', 'required');

    expect(dialog.ref.results).toEqual([]);
  });
});
