import { hidden, schema, validate } from '@angular/forms/signals';
import { ipRanges } from '@datapoint/apiary-ui';

export const maximumNote = 200;
export const maximumAddresses = 100;

export interface ExceptionModel {
  skip: string;
  kind: 'path' | 'addresses';
  path: string;
  addresses: string;
  note: string;
}

export function linesOf(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean);
}

export function isPathPrefix(value: string): boolean {
  const path = value.trim();
  return path.startsWith('/') && !/\s/.test(path) && path.length <= 200;
}

export const exceptionRules = schema<ExceptionModel>((exception) => {
  hidden(exception.path, ({ valueOf }) => valueOf(exception.kind) !== 'path');
  validate(exception.path, ({ value }) => (isPathPrefix(value()) ? undefined : { kind: 'path.invalid' }));
  hidden(exception.addresses, ({ valueOf }) => valueOf(exception.kind) !== 'addresses');
  validate(exception.addresses, ({ value }) => (linesOf(value()).length ? undefined : { kind: 'required' }));
  validate(exception.addresses, ({ value }) => (linesOf(value()).length > maximumAddresses ? { kind: 'protection.addressesTooMany' } : undefined));
  ipRanges(exception.addresses);
  validate(exception.note, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  validate(exception.note, ({ value }) => (value().trim().length > maximumNote ? { kind: 'tooLong', params: { max: maximumNote } } : undefined));
});
