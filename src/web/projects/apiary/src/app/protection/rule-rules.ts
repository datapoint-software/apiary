import { schema, validate } from '@angular/forms/signals';
import { dayMs, parseUtc } from '@datapoint/apiary-ui';

export const maximumRuleName = 100;

export interface RuleModel {
  name: string;
  projectId: string;
  method: string;
  pathMode: 'prefix' | 'regex';
  path: string;
  header: string;
  headerValue: string;
  action: 'block' | 'ban' | 'challenge';
  monitor: boolean;
  until: string;
}

const unsupported = /\(\?[=!<]|\\[1-9]|\\k</;

export function isLinearPattern(pattern: string): boolean {
  if (pattern.length > 1000 || unsupported.test(pattern)) {
    return false;
  }
  try {
    new RegExp(pattern);
    return true;
  } catch {
    return false;
  }
}

export function isRulePath(path: string, mode: RuleModel['pathMode']): boolean {
  const value = path.trim();
  return mode === 'regex' ? isLinearPattern(value) : value.startsWith('/');
}

export const ruleRules = schema<RuleModel>((rule) => {
  validate(rule.name, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  validate(rule.name, ({ value }) => (value().trim().length > maximumRuleName ? { kind: 'tooLong', params: { max: maximumRuleName } } : undefined));
  validate(rule.path, ({ value }) => (value().trim() ? undefined : { kind: 'required' }));
  validate(rule.path, ({ value, valueOf }) => (!value().trim() || isRulePath(value(), valueOf(rule.pathMode)) ? undefined : { kind: 'protection.ruleRegex' }));
  validate(rule.header, ({ value }) => (!value().trim() || /^[A-Za-z0-9-]{1,100}$/.test(value().trim()) ? undefined : { kind: 'protection.headerName' }));
  validate(rule.headerValue, ({ value, valueOf }) => (!valueOf(rule.header).trim() || value().trim() ? undefined : { kind: 'required' }));
  validate(rule.until, ({ value }) => {
    if (!value().trim()) {
      return undefined;
    }
    const until = parseUtc(value(), false);
    return until !== null && until + dayMs > Date.now() ? undefined : { kind: 'protection.dateInvalid' };
  });
});
