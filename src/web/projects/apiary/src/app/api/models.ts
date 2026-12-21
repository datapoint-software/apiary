export interface RouteTarget {
  readonly host: string;
  readonly port: number;
  readonly weight: number;
}

export interface RouteView {
  readonly id: string;
  readonly projectId: string;
  readonly host: string;
  readonly path: string;
  readonly targets: readonly RouteTarget[];
  readonly timeoutSeconds: number;
  readonly certificateId?: string;
  readonly changedAt: string;
  readonly changedBy?: string;
  readonly disabled: boolean;
  readonly allowedAddresses: readonly string[];
  readonly rateLimit?: number;
  readonly requestSize: 'default' | 'custom' | 'unlimited';
  readonly requestMegabytes?: number;
  readonly maintenance?: MaintenanceWindow;
  readonly canary?: RouteCanary;
  readonly sticky: boolean;
  readonly compression: boolean;
  readonly caching: boolean;
  readonly strictTransport: boolean;
  readonly strictTransportSubdomains: boolean;
  readonly cachePurgedAt?: string;
  readonly password?: RoutePasswordView;
  readonly requestsPerMinute: number;
  readonly health: RouteHealth;
  readonly targetsDown: number;
  readonly stack?: StackSource;
}

export interface RouteDefaultsView {
  readonly requestMegabytes: number;
}

export interface RoutePasswordView {
  readonly setAt: string;
  readonly setBy?: string;
  readonly days: number;
  readonly message?: string;
  readonly linkMadeAt?: string;
}

export interface RouteCanary {
  readonly source: 'header' | 'cookie';
  readonly name: string;
  readonly value: string;
}

export type RouteHealth = 'unknown' | 'healthy' | 'degraded' | 'down';

export interface MaintenanceWindow {
  readonly start: string;
  readonly end: string;
  readonly message?: string;
}

export interface RedirectView {
  readonly id: string;
  readonly projectId: string;
  readonly from: string;
  readonly path: string;
  readonly to: string;
  readonly statusCode: number;
  readonly keepPath: boolean;
  readonly changedAt: string;
  readonly changedBy?: string;
  readonly stack?: StackSource;
}

export type StreamProtocol = 'tcp' | 'udp';

export interface StreamRouteView {
  readonly id: string;
  readonly projectId: string;
  readonly name: string;
  readonly protocol: StreamProtocol;
  readonly listenPort: number;
  readonly targetHost: string;
  readonly targetPort: number;
  readonly serverNames: readonly string[];
  readonly idleTimeoutSeconds: number;
  readonly disabled: boolean;
  readonly allowedAddresses: readonly string[];
  readonly connections: number;
  readonly lastConnectionAt?: string;
  readonly changedAt: string;
  readonly changedBy?: string;
  readonly stack?: StackSource;
}

export interface ProjectView {
  readonly id: string;
  readonly name: string;
  readonly description: string;
  readonly icon: string;
  readonly routeCount: number;
  readonly redirectCount: number;
  readonly streamCount: number;
  readonly certificateCount: number;
  readonly requestsPerMinute: number;
  readonly routesDown: number;
  readonly routesDegraded: number;
}

export type Role = 'viewer' | 'operator' | 'administrator';

export interface SignedInUser {
  readonly id: string;
  readonly name: string;
  readonly email: string;
  readonly role: Role;
  readonly twoStepSetUpAt?: string;
  readonly recoveryCodesLeft: number;
  readonly singleSignOn: boolean;
  readonly language?: string;
}

export interface SignInOptions {
  readonly singleSignOn?: string;
}

export interface SsoSettingsView {
  readonly enabled: boolean;
  readonly displayName: string;
  readonly issuer: string;
  readonly clientId: string;
  readonly hasClientSecret: boolean;
  readonly groupsClaim: string;
  readonly administratorGroups: readonly string[];
  readonly operatorGroups: readonly string[];
  readonly viewerGroups: readonly string[];
  readonly changedAt?: string;
}

export interface TwoStepEnrollment {
  readonly challenge: string;
  readonly secret: string;
  readonly uri: string;
}

export interface SignInStep {
  readonly next: 'code' | 'enroll';
  readonly challenge: string;
  readonly enrollment?: TwoStepEnrollment;
}

export interface SetupStatus {
  readonly open: boolean;
  readonly closesAt?: string;
}

export interface InviteView {
  readonly name: string;
  readonly email: string;
  readonly enrollment: TwoStepEnrollment;
}

export interface InviteLink {
  readonly userId: string;
  readonly token: string;
  readonly expiresAt: string;
}

export interface UserView {
  readonly id: string;
  readonly name: string;
  readonly email: string;
  readonly role: Role;
  readonly status: 'invited' | 'active' | 'disabled';
  readonly twoStepOn: boolean;
  readonly lastSignInAt?: string;
  readonly inviteExpiresAt?: string;
  readonly singleSignOn: boolean;
}

export interface AgentView {
  readonly id: string;
  readonly name: string;
  readonly user?: string;
  readonly connectedAt: string;
  readonly lastUsedAt: string;
  readonly endsAt: string;
  readonly mine: boolean;
}

export interface AgentClientView {
  readonly name: string;
  readonly redirectUri: string;
  readonly returnsTo: string;
  readonly returnsToThisComputer: boolean;
}

export interface SessionView {
  readonly id: string;
  readonly device?: string;
  readonly address?: string;
  readonly startedAt: string;
  readonly expiresAt: string;
  readonly current: boolean;
}

export interface AuditEntry {
  readonly id: string;
  readonly at: string;
  readonly user?: string;
  readonly client?: string;
  readonly address?: string;
  readonly action: string;
  readonly affected: readonly string[];
  readonly projectId?: string;
  readonly outcome: 'succeeded' | 'failed' | 'denied';
  readonly userId?: string;
  readonly pipeline?: string;
}

export type CertificateStatus = 'ok' | 'pending' | 'failing' | 'expiring' | 'expired';

export interface CertificateSummary {
  readonly id: string;
  readonly source: 'automatic' | 'uploaded';
  readonly name: string;
  readonly hosts: readonly string[];
  readonly projectId?: string;
  readonly issuer?: string;
  readonly notBefore?: string;
  readonly notAfter?: string;
  readonly renewsFrom?: string;
  readonly status: CertificateStatus;
  readonly failureCode?: string;
  readonly nextAttemptAt?: string;
  readonly routeCount: number;
  readonly unusedSince?: string;
  readonly dnsProviderId?: string;
  readonly requested: boolean;
}

export interface CertificateEvent {
  readonly at: string;
  readonly kind: 'issued' | 'renewed' | 'uploaded' | 'replaced' | 'failed';
  readonly code?: string;
  readonly detail?: string;
  readonly by?: string;
}

export interface CertificateDetails {
  readonly certificate: CertificateSummary;
  readonly chainLength: number;
  readonly routes: readonly { readonly id: string; readonly host: string; readonly path: string }[];
  readonly history: readonly CertificateEvent[];
  readonly addedAt: string;
  readonly addedBy?: string;
}

export interface AgentPolicyView {
  readonly trustedOrigins: readonly string[];
}

export interface SessionPolicyView {
  readonly idleMinutes: number;
}

export interface AdminCertificateView {
  readonly selfSigned: boolean;
  readonly hosts: readonly string[];
  readonly issuer: string;
  readonly notBefore: string;
  readonly notAfter: string;
  readonly fingerprint: string;
  readonly changedAt: string;
  readonly changedBy: string | null;
}

export interface CertificatePreview {
  readonly hosts: readonly string[];
  readonly issuer: string;
  readonly notBefore: string;
  readonly notAfter: string;
  readonly chainLength: number;
}

export interface RenewResult {
  readonly renewed: boolean;
  readonly notAfter?: string;
  readonly failureCode?: string;
  readonly failureDetail?: string;
}

export type MemberRole = 'leader' | 'voter' | 'joining';

export interface MemberView {
  readonly id?: string;
  readonly node?: string;
  readonly address: string;
  readonly role: MemberRole;
  readonly reachable: boolean;
  readonly local: boolean;
  readonly joinedAt?: string;
  readonly missingSince?: string;
}

export type MembershipMode = 'automatic' | 'manual';

export interface MembershipSettings {
  readonly mode: MembershipMode;
  readonly removeMissingAfterMinutes: number;
}

export interface PendingReplica {
  readonly id: string;
  readonly node: string;
  readonly address: string;
  readonly since: string;
}

export interface ClusterView {
  readonly mode: 'Standalone' | 'Swarm';
  readonly ready: boolean;
  readonly writable: boolean;
  readonly index: number;
  readonly replicaId?: string;
  readonly members: readonly MemberView[];
  readonly membership: MembershipSettings;
  readonly pending: readonly PendingReplica[];
}

export interface RecoverySurvivor {
  readonly node?: string;
  readonly address: string;
  readonly index: number;
}

export interface RecoveryPlan {
  readonly needed: boolean;
  readonly node?: string;
  readonly index: number;
  readonly lastChangeAt?: string;
  readonly survivors: readonly RecoverySurvivor[];
  readonly unreachable: readonly string[];
}

export interface BackupFile {
  readonly name: string;
  readonly content: string;
  readonly index: number;
}

export interface ReplicaRootKey {
  readonly id: string;
  readonly node: string;
  readonly rootKeyId?: string;
}

export interface RootKeyStatus {
  readonly current: string;
  readonly currentSince?: string;
  readonly target?: string;
  readonly targetSince?: string;
  readonly replicas: readonly ReplicaRootKey[];
}

export interface BackupStatus {
  readonly lastAt?: string;
  readonly lastBy?: string;
  readonly changesSince: number;
}

export interface RestoredBackup {
  readonly takenAt: string;
  readonly routes: number;
  readonly users: number;
  readonly certificates: number;
}

export type ActivityRange = 'hour' | 'day';

export interface ActivityPoint {
  readonly at: string;
  readonly requests: number;
  readonly errors: number;
  readonly p95Milliseconds?: number;
}

export interface ActivityView {
  readonly minutesPerPoint: number;
  readonly points: readonly ActivityPoint[];
  readonly p95Milliseconds?: number;
}

export interface BrandView {
  readonly name: string;
  readonly accent: string;
  readonly contact?: string;
  readonly logo?: string;
  readonly logoName?: string;
  readonly changedAt: string;
  readonly changedBy?: string;
}

export interface ProjectBrandView {
  readonly projectId: string;
  readonly projectName: string;
  readonly brand: BrandView;
}

export interface BrandsView {
  readonly cluster?: BrandView;
  readonly projects: readonly ProjectBrandView[];
}

export interface StackSource {
  readonly stack: string;
  readonly service: string;
  readonly name: string;
  readonly fields: readonly string[];
}

export type StackItemKind = 'route' | 'streamRoute' | 'redirect';

export interface StackPlanItem {
  readonly kind: StackItemKind;
  readonly name: string;
  readonly field?: string;
  readonly from?: string;
  readonly to?: string;
  readonly replacedBy?: string;
  readonly replacedAt?: string;
}

export interface StackPlan {
  readonly added: readonly StackPlanItem[];
  readonly changed: readonly StackPlanItem[];
  readonly removed: readonly StackPlanItem[];
}

export interface StackApply {
  readonly at: string;
  readonly token: string;
  readonly commit?: string;
  readonly pipelineUrl?: string;
  readonly plan: StackPlan;
}

export interface StackFailure {
  readonly at: string;
  readonly code: string;
  readonly token: string;
  readonly detail?: string;
}

export interface StackView {
  readonly name: string;
  readonly projectId?: string;
  readonly createdAt: string;
  readonly createdBy?: string;
  readonly lastApply?: StackApply;
  readonly failure?: StackFailure;
  readonly routes: number;
  readonly streamRoutes: number;
  readonly redirects: number;
}

export interface DeclaredItemView {
  readonly kind: StackItemKind;
  readonly id: string;
  readonly name: string;
  readonly service: string;
  readonly protocol?: StreamProtocol;
  readonly listenPort?: number;
}

export interface PipelineTokenView {
  readonly id: string;
  readonly name: string;
  readonly stack: string;
  readonly createdAt: string;
  readonly createdBy?: string;
  readonly expiresAt: string;
  readonly lastUsedAt?: string;
}

export interface StackDetailsView {
  readonly stack: StackView;
  readonly items: readonly DeclaredItemView[];
  readonly tokens: readonly PipelineTokenView[];
}

export interface NewPipelineToken {
  readonly id: string;
  readonly name: string;
  readonly stack: string;
  readonly token: string;
  readonly expiresAt: string;
}

export interface TrustedProxyView {
  readonly id: string;
  readonly range: string;
  readonly note: string | null;
  readonly public: boolean;
  readonly lastRequestAt: string | null;
}

export type DnsProviderKind = 'rfc2136' | 'hetzner' | 'cloudflare' | 'azure' | 'route53';

export interface DnsProviderTestView {
  readonly at: string;
  readonly succeeded: boolean;
  readonly code?: string;
  readonly detail?: string;
}

export interface DnsProviderView {
  readonly id: string;
  readonly name: string;
  readonly kind: DnsProviderKind;
  readonly domains: readonly string[];
  readonly challengeZone?: string;
  readonly lastTest?: DnsProviderTestView;
  readonly certificateCount: number;
  readonly changedAt: string;
  readonly changedBy?: string;
}

export interface DnsProviderDetails {
  readonly provider: DnsProviderView;
  readonly settings: Readonly<Record<string, string>>;
  readonly secretsSet: readonly string[];
  readonly certificates: readonly string[];
}

export interface DnsProviderSaveResult {
  readonly id: string;
  readonly test: DnsProviderTestView;
}

export type ProtectionLevel = 'off' | 'basic' | 'standard' | 'strict';
export type AppliedLevel = ProtectionLevel | 'underAttack';
export type ProtectionMode = 'enforce' | 'monitor';
export type ProtectionSource = 'cluster' | 'project' | 'route';
export type SecurityOutcome = 'blocked' | 'wouldBlock' | 'allowed' | 'challenged' | 'banned';

export interface UnderAttack {
  readonly at: string;
  readonly until: string;
  readonly by: string | null;
}

export interface ConnectionLimits {
  readonly headerTimeoutSeconds: number;
  readonly minimumBytesPerSecond: number;
  readonly connectionsPerAddress: number;
  readonly streamsPerConnection: number;
  readonly headerKilobytes: number;
}

export interface ProtectionStats {
  readonly blocked: number;
  readonly wouldBlock: number;
  readonly addresses: number;
  readonly bans: number;
  readonly wouldBlockByRoute: Readonly<Record<string, number>>;
  readonly matchesByReason: Readonly<Record<string, number>>;
}

export interface ProjectProtectionView {
  readonly projectId: string;
  readonly name: string;
  readonly level: ProtectionLevel | null;
  readonly mode: ProtectionMode | null;
  readonly attack: UnderAttack | null;
}

export interface RouteProtectionSummary {
  readonly routeId: string;
  readonly projectId: string;
  readonly host: string;
  readonly path: string;
  readonly level: AppliedLevel;
  readonly levelSource: ProtectionSource;
  readonly mode: ProtectionMode;
  readonly modeSource: ProtectionSource;
  readonly attack: UnderAttack | null;
  readonly overrides: number;
  readonly exceptions: number;
  readonly extras: readonly string[];
}

export interface ProtectionView {
  readonly level: ProtectionLevel;
  readonly mode: ProtectionMode;
  readonly attack: UnderAttack | null;
  readonly replicaAttack: UnderAttack | null;
  readonly limits: ConnectionLimits;
  readonly tls: 'modern' | 'tls13Only';
  readonly unknownHosts: 'close' | 'notFoundPage';
  readonly upgrade: { readonly at: string; readonly version: string } | null;
  readonly hasCountryFile: boolean;
  readonly countryFileMissing: boolean;
  readonly hasTrustedProxies: boolean;
  readonly stats: ProtectionStats;
  readonly projects: readonly ProjectProtectionView[];
  readonly routes: readonly RouteProtectionSummary[];
}

export interface ProtectionStateView {
  readonly id: string;
  readonly on: boolean;
  readonly overridden: boolean;
  readonly note: string | null;
}

export interface ProtectionExemption {
  readonly id: string;
  readonly kind: 'path' | 'addresses';
  readonly path: string | null;
  readonly addresses: readonly string[] | null;
  readonly skip: string;
  readonly note: string;
  readonly at: string;
  readonly by: string | null;
}

export interface CountryRule {
  readonly mode: 'allow' | 'block';
  readonly codes: readonly string[];
}

export interface RouteExtrasView {
  readonly countries: CountryRule | null;
  readonly datacenter: boolean;
  readonly signIn: { readonly groups: readonly string[]; readonly sendIdentity: boolean } | null;
  readonly clientCertificates: { readonly subject: string; readonly expires: string; readonly header: string | null; readonly authorityPem: string } | null;
  readonly paths: readonly string[] | null;
  readonly contentSecurityPolicy: { readonly policy: string; readonly reportOnly: boolean } | null;
  readonly json: { readonly depth: number; readonly kilobytes: number } | null;
}

export interface RouteProtectionView {
  readonly routeId: string;
  readonly host: string;
  readonly level: AppliedLevel;
  readonly levelSource: ProtectionSource;
  readonly mode: ProtectionMode;
  readonly modeSource: ProtectionSource;
  readonly ownLevel: ProtectionLevel | null;
  readonly ownMode: ProtectionMode | null;
  readonly attack: UnderAttack | null;
  readonly protections: readonly ProtectionStateView[];
  readonly exceptions: readonly ProtectionExemption[];
  readonly extras: RouteExtrasView;
  readonly hasCountryFile: boolean;
  readonly hasSingleSignOn: boolean;
  readonly hasDatacenterList: boolean;
  readonly hasTrustedProxies: boolean;
}

export interface SecurityEventView {
  readonly reference: string;
  readonly minute: string;
  readonly lastAt: string;
  readonly outcome: SecurityOutcome;
  readonly reason: string;
  readonly routeId: string | null;
  readonly address: string;
  readonly country: string | null;
  readonly count: number;
  readonly visitorSupplied: { readonly method: string; readonly path: string; readonly userAgent: string | null };
}

export interface BanView {
  readonly network: string;
  readonly reason: string;
  readonly routeId: string | null;
  readonly strikes: number;
  readonly at: string;
  readonly until: string;
  readonly by: string | null;
  readonly note: string | null;
}

export interface DenyEntryView {
  readonly id: string;
  readonly range: string;
  readonly note: string;
  readonly at: string;
  readonly by: string | null;
  readonly until: string | null;
}

export interface ProtectionRuleView {
  readonly id: string;
  readonly name: string;
  readonly projectId: string | null;
  readonly method: string | null;
  readonly pathMode: 'prefix' | 'regex';
  readonly path: string;
  readonly header: string | null;
  readonly headerValue: string | null;
  readonly action: 'block' | 'ban' | 'challenge';
  readonly monitor: boolean;
  readonly until: string | null;
  readonly at: string;
  readonly by: string | null;
}

export interface AddressListView {
  readonly id: string;
  readonly name: string;
  readonly url: string;
  readonly purpose: 'flag' | 'block' | 'datacenter';
  readonly at: string;
  readonly by: string | null;
  readonly loadedAt: string | null;
  readonly entries: number;
  readonly error: string | null;
}
