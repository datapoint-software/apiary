import { schema, validate } from '@angular/forms/signals';
import { parseRange } from '../proxies/ip-address';
import { maximumNote } from './exception-rules';

export interface BanModel {
  network: string;
  hours: string;
  note: string;
}

function hasNoHostBits(bits: bigint, hostBits: number): boolean {
  return (bits & ((1n << BigInt(hostBits)) - 1n)) === 0n;
}

export function isBanNetwork(text: string): boolean {
  const range = parseRange(text);
  if (range === null) {
    return false;
  }
  if (range.isSingleAddress) {
    return range.length === 32;
  }
  const isAllowed = range.length === 32 ? range.prefix === 24 || range.prefix === 32 : range.prefix === 64;
  return isAllowed && hasNoHostBits(range.bits, range.length - range.prefix);
}

export const banRules = schema<BanModel>((ban) => {
  validate(ban.network, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  validate(ban.network, ({ value }) => (!value().trim() || isBanNetwork(value()) ? undefined : { kind: 'protection.banNetwork' }));
  validate(ban.note, ({ value }) => (value().trim().length > maximumNote ? { kind: 'tooLong', params: { max: maximumNote } } : undefined));
});
