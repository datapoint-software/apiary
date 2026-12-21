import { schema, validate } from '@angular/forms/signals';
import { dayMs, ipRange, parseUtc } from '@datapoint/apiary-ui';
import { parseRange } from '../proxies/ip-address';
import { maximumNote } from './exception-rules';

export interface DenyModel {
  range: string;
  note: string;
  until: string;
}

export const denyRules = schema<DenyModel>((deny) => {
  validate(deny.range, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  ipRange(deny.range);
  validate(deny.range, ({ value }) => (parseRange(value())?.prefix === 0 ? { kind: 'protection.denyEverything' } : undefined));
  validate(deny.note, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  validate(deny.note, ({ value }) => (value().trim().length > maximumNote ? { kind: 'tooLong', params: { max: maximumNote } } : undefined));
  validate(deny.until, ({ value }) => {
    if (!value().trim()) {
      return undefined;
    }
    const until = parseUtc(value(), false);
    return until !== null && until + dayMs > Date.now() ? undefined : { kind: 'protection.dateInvalid' };
  });
});
