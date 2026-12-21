import { schema, validate } from '@angular/forms/signals';

export const maximumNameLength = 100;

export interface AddressListModel {
  name: string;
  url: string;
  purpose: 'flag' | 'block' | 'datacenter';
  terms: boolean;
}

export function isHttpsUrl(value: string): boolean {
  try {
    const url = new URL(value.trim());
    return url.protocol === 'https:' && url.hostname.includes('.') && value.trim().length <= 2048;
  } catch {
    return false;
  }
}

export const addressListRules = schema<AddressListModel>((list) => {
  validate(list.name, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  validate(list.name, ({ value }) => (value().trim().length > maximumNameLength ? { kind: 'tooLong', params: { max: maximumNameLength } } : undefined));
  validate(list.url, ({ value }) => (isHttpsUrl(value()) ? undefined : { kind: 'protection.listUrl' }));
  validate(list.terms, ({ value }) => (value() ? undefined : { kind: 'protection.listTerms' }));
});
