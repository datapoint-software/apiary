import { Tone } from '@datapoint/apiary-ui';
import { AppliedLevel, ProtectionLevel, ProtectionMode, ProtectionRuleView, ProtectionSource, SecurityOutcome, UnderAttack } from '../api/models';

export const levels: readonly ProtectionLevel[] = ['off', 'basic', 'standard', 'strict'];

const rank: Readonly<Record<AppliedLevel, number>> = { off: 0, basic: 1, standard: 2, strict: 3, underAttack: 4 };

export const levelNames: Readonly<Record<AppliedLevel, string>> = {
  off: 'Off',
  basic: 'Basic',
  standard: 'Standard',
  strict: 'Strict',
  underAttack: 'Under attack',
};

export const levelTexts: Readonly<Record<AppliedLevel, string>> = {
  off: 'Only the connection limits every route has. Nothing is checked for this site.',
  basic: 'Hides which software you run, and blocks leaked files, attack tools and known exploits. Never blocks a real visitor.',
  standard: 'Basic, plus bans for scanners and password guessing, and safe security headers. Recommended for every site and API.',
  strict: 'Standard, plus limits per visitor, scripted clients blocked, frame and cookie protection, and injection checks. For sites that only browsers visit.',
  underAttack: 'Strict, plus a challenge page for browsers, datacenter networks blocked and tighter limits, for a few hours.',
};

export type ProtectionGroup = 'Responses' | 'Attack surface' | 'Bots and abuse' | 'Exploits';

export const protectionGroups: readonly ProtectionGroup[] = ['Responses', 'Attack surface', 'Bots and abuse', 'Exploits'];

export interface ProtectionInfo {
  readonly id: string;
  readonly group: ProtectionGroup;
  readonly name: string;
  readonly help: string;
  readonly lowest?: AppliedLevel;
  readonly values?: { readonly strict: string; readonly underAttack: string };
}

export const protections: readonly ProtectionInfo[] = [
  { id: 'fingerprints', group: 'Responses', lowest: 'basic', name: 'Hide server details', help: 'Removes Server, X-Powered-By and similar headers that tell attackers which software and version to target.' },
  { id: 'headers', group: 'Responses', lowest: 'standard', name: 'Add safe security headers', help: 'Adds X-Content-Type-Options and Referrer-Policy when the app sends none.' },
  { id: 'frames', group: 'Responses', lowest: 'strict', name: 'Frame protection', help: 'Stops other sites showing this one in a frame (clickjacking). Breaks apps embedded elsewhere, such as Grafana panels.' },
  { id: 'coop', group: 'Responses', lowest: 'strict', name: 'Cross-origin isolation', help: 'Adds Cross-Origin-Opener-Policy when the app sends none, so other windows can’t reach this one.' },
  { id: 'cookies', group: 'Responses', lowest: 'strict', name: 'Cookie hardening', help: 'Adds Secure and SameSite=Lax to cookies that lack them.' },
  { id: 'errors', group: 'Responses', lowest: 'strict', name: 'Hide error details', help: 'Replaces the body of 5xx errors with Apiary’s page, so stack traces and versions don’t leak. API clients lose the app’s error details.' },
  { id: 'files', group: 'Attack surface', lowest: 'basic', name: 'Block sensitive files', help: 'Answers 404 for /.git, /.env, backups, database dumps and similar files that should never be public.' },
  { id: 'methods', group: 'Attack surface', lowest: 'basic', name: 'Block unsafe methods', help: 'Refuses TRACE, TRACK, DEBUG and CONNECT.' },
  { id: 'stdMethods', group: 'Attack surface', lowest: 'strict', name: 'Only standard methods', help: 'Allows only GET, HEAD, POST, PUT, PATCH, DELETE and OPTIONS. WebDAV and similar need an exception.' },
  { id: 'http10', group: 'Attack surface', lowest: 'strict', name: 'Block HTTP/1.0', help: 'Refuses HTTP/1.0 and requests without a Host header, which mostly come from scanners.' },
  { id: 'tools', group: 'Bots and abuse', lowest: 'basic', name: 'Block attack tools', help: 'Refuses requests from sqlmap, Nikto, Nuclei, masscan, WPScan and similar tools by their user agent.' },
  { id: 'scanners', group: 'Bots and abuse', lowest: 'standard', name: 'Ban scanners', help: 'An address that opens a honeypot path, such as /wp-login.php on a site that isn’t WordPress, or gets many 404s in a row, is banned for 15 minutes, then 1 hour, then 24 hours.' },
  { id: 'logins', group: 'Bots and abuse', lowest: 'standard', name: 'Protect sign-in pages', help: 'Counts failed sign-ins (401 and 403 answers) on /login, /signin, /oauth/token and similar paths, per address and per /24 network, and bans past 20 in 5 minutes.' },
  { id: 'rate', group: 'Bots and abuse', values: { strict: '600 a minute', underAttack: '120 a minute' }, name: 'Requests per visitor', help: 'A budget for each address, or each /64 network for IPv6. A rate limit set under Access wins over it. Not in Standard, since offices and mobile networks share addresses.' },
  { id: 'concurrency', group: 'Bots and abuse', values: { strict: '20 at once', underAttack: '10 at once' }, name: 'Concurrent requests per visitor', help: 'How many requests one address can have open at the same time.' },
  { id: 'scripted', group: 'Bots and abuse', lowest: 'strict', name: 'Block scripted clients', help: 'Refuses requests with no user agent, or one from curl, python-requests, Go and similar libraries. Breaks API clients and SDKs: use Standard for APIs.' },
  { id: 'fakebots', group: 'Bots and abuse', lowest: 'strict', name: 'Block fake search bots', help: 'Refuses requests that claim to be Googlebot or Bingbot when the address’s reverse DNS says otherwise. Uses the cluster’s own DNS resolver.' },
  { id: 'aicrawlers', group: 'Bots and abuse', lowest: 'strict', name: 'Block AI crawlers', help: 'Refuses GPTBot, ClaudeBot, CCBot, Bytespider, PerplexityBot, Amazonbot and other crawlers that collect pages for AI models.' },
  { id: 'ja4', group: 'Bots and abuse', lowest: 'strict', name: 'Limit by TLS fingerprint', help: 'Also counts requests per TLS fingerprint (JA4), so tools that rotate addresses and user agents still share one budget.' },
  { id: 'challenge', group: 'Bots and abuse', lowest: 'underAttack', name: 'Challenge page for browsers', help: 'Page loads from browsers first pass a short check that costs a bot real computing time. API calls are never challenged.' },
  { id: 'datacenter', group: 'Bots and abuse', lowest: 'underAttack', name: 'Block datacenter networks', help: 'Refuses addresses of hosting and cloud providers, where most bots run. Real visitors rarely come from them.' },
  { id: 'signatures', group: 'Exploits', lowest: 'basic', name: 'Block known exploits', help: 'Checks paths, queries and headers against high-confidence patterns of known exploits, such as Log4Shell and path traversal, updated with each Apiary release. Bodies are never inspected.' },
  { id: 'injection', group: 'Exploits', lowest: 'strict', name: 'Block injection attempts', help: 'Looks for SQL injection and cross-site scripting in query strings. Can catch unusual but real searches, so check Security events after turning it on.' },
];

export function protectionById(id: string): ProtectionInfo | undefined {
  return protections.find((p) => p.id === id);
}

export const sourceNames: Readonly<Record<ProtectionSource, string>> = {
  route: 'Set on the route',
  project: 'From its project',
  cluster: 'From the cluster',
};

export function levelGives(protection: ProtectionInfo, level: AppliedLevel): string | boolean {
  if (protection.values) {
    const values: Partial<Record<AppliedLevel, string>> = protection.values;
    return values[level] ?? false;
  }
  return rank[level] >= rank[protection.lowest ?? 'underAttack'];
}

export function isActive(attack: UnderAttack | null | undefined, now = Date.now()): attack is UnderAttack {
  return !!attack && Date.parse(attack.until) > now;
}

export function levelTone(level: AppliedLevel, mode: ProtectionMode): Tone {
  if (level === 'off') {
    return 'off';
  }
  if (level === 'underAttack') {
    return 'critical';
  }
  return mode === 'monitor' ? 'info' : 'ok';
}

export const outcomeTones: Readonly<Record<SecurityOutcome, Tone>> = {
  blocked: 'critical',
  banned: 'critical',
  wouldBlock: 'info',
  allowed: 'ok',
  challenged: 'warn',
};

export const outcomeNames: Readonly<Record<SecurityOutcome, string>> = {
  blocked: 'Blocked',
  banned: 'Banned',
  wouldBlock: 'Would block',
  allowed: 'Allowed by exception',
  challenged: 'Challenged',
};

export const rulePrefix = 'rule:';

const otherReasons: Readonly<Record<string, string>> = {
  manual: 'Banned by hand',
  deny: 'On the deny list',
  list: 'On a blocking address list',
  path: 'Unsafe path',
  countries: 'Country',
  signIn: 'Not signed in',
  certificate: 'No client certificate',
  forwarded: 'Forwarded by a proxy that isn’t trusted',
  paths: 'Outside the allowed paths',
  json: 'JSON limits',
};

export interface ReasonText {
  readonly text: string;
  readonly name?: string;
}

export function reasonText(reason: string, rules: readonly ProtectionRuleView[]): ReasonText {
  if (reason.startsWith(rulePrefix)) {
    const rule = rules.find((r) => r.id === reason.slice(rulePrefix.length));
    return rule ? { text: 'Rule: {name}', name: rule.name } : { text: 'A deleted rule' };
  }
  return { text: protectionById(reason)?.name ?? otherReasons[reason] ?? reason };
}
