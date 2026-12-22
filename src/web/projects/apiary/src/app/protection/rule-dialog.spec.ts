import { byRole, errorOf } from '../testing/dom';
import { aProtectionRule } from '../testing/protection-builders';
import { renderDialog } from '../testing/render-dialog';
import { RuleDialog, RuleDialogData } from './rule-dialog';

const newRule: RuleDialogData = { rule: null, projects: [{ projectId: 'project-1', name: 'Shop', level: null, mode: null, attack: null }] };

describe('RuleDialog', () => {
  it('asks for a name, and for what a header contains', async () => {
    const dialog = await renderDialog(RuleDialog, newRule);

    await dialog.fillIn('Header (optional)', 'Content-Type');
    await dialog.press('Add rule');

    expect(errorOf(dialog.fixture, 'Name')).toBe('Fill this in.');
    expect(errorOf(dialog.fixture, 'Contains (optional)')).toBe('Fill this in.');
  });

  it('refuses a pattern the server can’t run', async () => {
    const dialog = await renderDialog(RuleDialog, newRule);

    await dialog.select('Path', 'regex');
    await dialog.fillIn('Path value', '(?=admin)');
    await dialog.press('Add rule');

    expect(errorOf(dialog.fixture, 'Path value')).not.toBe('');
  });

  it('refuses an end that has passed', async () => {
    const dialog = await renderDialog(RuleDialog, newRule);

    await dialog.fillIn('Ends (optional)', '2020-01-01');
    await dialog.press('Add rule');

    expect(errorOf(dialog.fixture, 'Ends (optional)')).not.toBe('');
  });

  it('adds a rule that only logs at first', async () => {
    const dialog = await renderDialog(RuleDialog, newRule);

    await dialog.fillIn('Name', ' Block the export ');
    await dialog.select('For', 'project-1');
    await dialog.select('Method', 'POST');
    await dialog.fillIn('Path value', '/export');
    await dialog.fillIn('Ends (optional)', '2999-12-31');
    await dialog.press('Add rule');

    expect(await dialog.answer('/api/protection/add-rule', 'rule-1')).toEqual({
      name: 'Block the export',
      projectId: 'project-1',
      method: 'POST',
      pathMode: 'prefix',
      path: '/export',
      header: null,
      headerValue: null,
      action: 'block',
      monitor: true,
      until: '2999-12-31T23:59:59.000Z',
    });
    expect(dialog.ref.results).toEqual(['Block the export']);
  });

  it('edits a rule from what it has', async () => {
    const dialog = await renderDialog(RuleDialog, { ...newRule, rule: aProtectionRule({ header: 'Content-Type', headerValue: 'xml', until: '2999-12-31T23:59:59Z' }) });

    await dialog.select('Then', 'ban');
    await dialog.press('Save rule');

    expect(byRole(dialog.fixture, 'heading', 'Edit rule')).toBeTruthy();
    expect(await dialog.answer('/api/protection/update-rule')).toMatchObject({
      id: 'rule-1',
      header: 'Content-Type',
      headerValue: 'xml',
      action: 'ban',
      until: '2999-12-31T23:59:59.000Z',
    });
  });

  it('shows the server’s error on the path', async () => {
    const dialog = await renderDialog(RuleDialog, { ...newRule, rule: aProtectionRule() });

    await dialog.press('Save rule');
    await dialog.refuse('/api/protection/update-rule', 'path', 'protection.ruleRegex');

    expect(errorOf(dialog.fixture, 'Path value')).not.toBe('');
    expect(dialog.ref.results).toEqual([]);
  });
});
