import { cellsOfRow, textOf } from '../testing/dom';
import { aProtectionView, aRouteSummary } from '../testing/protection-builders';
import { renderDialog } from '../testing/render-dialog';
import { TurnOnDialog } from './turn-on-dialog';

describe('TurnOnDialog', () => {
  it('shows what each route would have blocked', async () => {
    const stats = { ...aProtectionView().stats, wouldBlockByRoute: { 'route-1': 42 } };
    const routes = [aRouteSummary(), aRouteSummary({ routeId: 'route-2', host: 'quiet.example.com' })];
    const { fixture } = await renderDialog(TurnOnDialog, aProtectionView({ mode: 'monitor', stats, routes }));

    expect(cellsOfRow(fixture, 'shop.example.com')).toContain('42');
    expect(textOf(fixture)).not.toContain('quiet.example.com');
  });

  it('starts blocking at the cluster’s level', async () => {
    const dialog = await renderDialog(TurnOnDialog, aProtectionView({ mode: 'monitor', level: 'strict' }));

    await dialog.press('Turn on protection');

    expect(await dialog.answer('/api/protection/set-cluster')).toEqual({ level: 'strict', mode: 'enforce' });
    expect(dialog.ref.results).toEqual([true]);
  });

  it('can keep monitoring', async () => {
    const dialog = await renderDialog(TurnOnDialog, aProtectionView({ mode: 'monitor' }));

    await dialog.press('Keep monitoring');

    expect(textOf(dialog.fixture)).toContain('Nothing would have been blocked.');
    expect(dialog.ref.results).toEqual([undefined]);
  });
});
