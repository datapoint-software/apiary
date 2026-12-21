import { isHttpsUrl } from './address-list-rules';
import { isBanNetwork } from './ban-rules';
import { endOfDay } from './deny-dialog';
import { isPathPrefix, linesOf } from './exception-rules';
import { codesOf } from './extras-rules';
import { isLinearPattern, isRulePath } from './rule-rules';

describe('protection rules', () => {
  it.each(['198.51.100.77', '198.51.100.0/24', '2001:db8:1:2::/64'])('bans %s', (network) => {
    expect(isBanNetwork(network)).toBe(true);
  });

  it.each(['198.51.100.7/24', '10.0.0.0/8', '2001:db8::1', '2001:db8::/48', 'nonsense'])('refuses to ban %s', (network) => {
    expect(isBanNetwork(network)).toBe(false);
  });

  it('accepts only https list addresses', () => {
    expect(isHttpsUrl('https://check.torproject.org/torbulkexitlist')).toBe(true);
    expect(isHttpsUrl('http://example.com/list.txt')).toBe(false);
    expect(isHttpsUrl('https://localhost/list')).toBe(false);
  });

  it('refuses patterns the server can’t run in linear time', () => {
    expect(isLinearPattern('^/api/export(/|$)')).toBe(true);
    expect(isLinearPattern('(?=admin)')).toBe(false);
    expect(isLinearPattern('(a)\\1')).toBe(false);
    expect(isLinearPattern('([')).toBe(false);
  });

  it('wants prefixes to start with a slash', () => {
    expect(isRulePath('/export', 'prefix')).toBe(true);
    expect(isRulePath('export', 'prefix')).toBe(false);
    expect(isPathPrefix('/feed')).toBe(true);
    expect(isPathPrefix('/a b')).toBe(false);
  });

  it('splits lines and country codes', () => {
    expect(linesOf(' 10.0.0.1 \n\n10.0.0.2')).toEqual(['10.0.0.1', '10.0.0.2']);
    expect(codesOf('pt, es  fr')).toEqual(['PT', 'ES', 'FR']);
  });

  it('ends a deny entry at the end of its day, in UTC', () => {
    expect(endOfDay('2026-12-31')).toBe('2026-12-31T23:59:59.000Z');
  });
});
