import {
  AddressListView,
  BanView,
  ProtectionRuleView,
  ProtectionView,
  RouteExtrasView,
  RouteProtectionSummary,
  RouteProtectionView,
  SecurityEventView,
  UnderAttack,
} from '../api/models';

export function aProtectionView(overrides: Partial<ProtectionView> = {}): ProtectionView {
  return {
    level: 'standard',
    mode: 'enforce',
    attack: null,
    replicaAttack: null,
    limits: { headerTimeoutSeconds: 10, minimumBytesPerSecond: 240, connectionsPerAddress: 1000, streamsPerConnection: 100, headerKilobytes: 32 },
    tls: 'modern',
    unknownHosts: 'close',
    upgrade: null,
    hasCountryFile: false,
    countryFileMissing: false,
    hasTrustedProxies: false,
    stats: { blocked: 0, wouldBlock: 0, addresses: 0, bans: 0, wouldBlockByRoute: {}, matchesByReason: {} },
    projects: [],
    routes: [],
    ...overrides,
  };
}

export function aRouteSummary(overrides: Partial<RouteProtectionSummary> = {}): RouteProtectionSummary {
  return {
    routeId: 'route-1',
    projectId: 'project-1',
    host: 'shop.example.com',
    path: '/',
    level: 'standard',
    levelSource: 'cluster',
    mode: 'enforce',
    modeSource: 'cluster',
    attack: null,
    overrides: 0,
    exceptions: 0,
    extras: [],
    ...overrides,
  };
}

export const noExtras: RouteExtrasView = {
  countries: null,
  datacenter: false,
  signIn: null,
  clientCertificates: null,
  paths: null,
  contentSecurityPolicy: null,
  json: null,
};

export function aRouteProtection(overrides: Partial<RouteProtectionView> = {}): RouteProtectionView {
  return {
    routeId: 'route-1',
    host: 'shop.example.com',
    level: 'standard',
    levelSource: 'cluster',
    mode: 'enforce',
    modeSource: 'cluster',
    ownLevel: null,
    ownMode: null,
    attack: null,
    protections: [
      { id: 'cookies', on: false, overridden: false, note: null },
      { id: 'files', on: true, overridden: false, note: null },
    ],
    exceptions: [],
    extras: noExtras,
    hasCountryFile: false,
    hasSingleSignOn: false,
    hasDatacenterList: false,
    hasTrustedProxies: false,
    ...overrides,
  };
}

export function aSecurityEvent(overrides: Partial<SecurityEventView> = {}): SecurityEventView {
  return {
    reference: 'ap-7a6e1',
    minute: '2026-11-04T11:58:00Z',
    lastAt: '2026-11-04T11:58:30Z',
    outcome: 'blocked',
    reason: 'files',
    routeId: 'route-1',
    address: '203.0.113.9',
    country: null,
    count: 3,
    visitorSupplied: { method: 'GET', path: '/.env', userAgent: 'curl/8.0' },
    ...overrides,
  };
}

export function aBan(overrides: Partial<BanView> = {}): BanView {
  return {
    network: '198.51.100.77',
    reason: 'scanners',
    routeId: null,
    strikes: 1,
    at: '2026-11-04T11:00:00Z',
    until: '2026-11-04T12:15:00Z',
    by: null,
    note: null,
    ...overrides,
  };
}

export function aProtectionRule(overrides: Partial<ProtectionRuleView> = {}): ProtectionRuleView {
  return {
    id: 'rule-1',
    name: 'Block the export',
    projectId: null,
    method: null,
    pathMode: 'prefix',
    path: '/export',
    header: null,
    headerValue: null,
    action: 'block',
    monitor: true,
    until: null,
    at: '2026-11-04T11:00:00Z',
    by: 'ana@example.com',
    ...overrides,
  };
}

export function anAddressList(overrides: Partial<AddressListView> = {}): AddressListView {
  return {
    id: 'list-1',
    name: 'Tor exits',
    url: 'https://lists.example.com/tor.txt',
    purpose: 'flag',
    at: '2026-11-04T11:00:00Z',
    by: 'ana@example.com',
    loadedAt: '2026-11-04T11:05:00Z',
    entries: 1200,
    error: null,
    ...overrides,
  };
}

export const anAttack: UnderAttack = { at: '2026-11-04T11:00:00Z', until: '2999-12-31T12:30:00Z', by: 'ana@example.com' };
