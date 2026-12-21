import { aProtectionView, aRouteSummary } from '../testing/protection-builders';
import { activeAttacks } from './attack-scopes';
import { isActive, levelGives, protectionById, reasonText } from './protection-catalog';

describe('protection catalog', () => {
  it('turns each protection on from its lowest level up', () => {
    const files = protectionById('files');
    const frames = protectionById('frames');

    expect(files && levelGives(files, 'basic')).toBe(true);
    expect(frames && levelGives(frames, 'standard')).toBe(false);
    expect(frames && levelGives(frames, 'underAttack')).toBe(true);
  });

  it('gives limits as values at Strict and Under attack only', () => {
    const rate = protectionById('rate');

    expect(rate && levelGives(rate, 'standard')).toBe(false);
    expect(rate && levelGives(rate, 'strict')).toBe('600 a minute');
  });

  it('names rules by their current name', () => {
    const rule = { id: 'rule-1', name: 'Block export' } as never;

    expect(reasonText('rule:rule-1', [rule])).toEqual({ text: 'Rule: {name}', name: 'Block export' });
    expect(reasonText('rule:gone', []).text).toBe('A deleted rule');
  });

  it('lists attacks that haven’t ended yet', () => {
    const now = Date.parse('2026-11-04T12:00:00Z');
    const attack = { at: '2026-11-04T11:00:00Z', until: '2026-11-04T13:00:00Z', by: 'ana' };
    const ended = { ...attack, until: '2026-11-04T11:30:00Z' };
    const view = aProtectionView({ attack: ended, routes: [aRouteSummary({ attack })] });

    expect(isActive(ended, now)).toBe(false);
    expect(activeAttacks(view, now).map((a) => a.scope)).toEqual(['route']);
  });
});
