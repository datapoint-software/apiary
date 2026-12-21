import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiProblem, Button, EmptyState, ErrorMessages, I18n, Icon, PageHead, Status, Toaster, TranslatePipe, Tone } from '@datapoint/apiary-ui';
import { Siren } from 'lucide';
import { Api } from '../api/api';
import { ProtectionLevel, ProtectionMode, ProtectionView, RouteProtectionSummary } from '../api/models';
import { reloadEvery } from '../api/reload-every';
import { Auth } from '../auth/auth';
import { WriteLock } from '../cluster/write-lock';
import { routeLabel } from '../routes/route-label';
import { openDialog } from '../shell/open-dialog';
import { attackChoices } from './attack-choices';
import { AttackDialog, AttackDialogData } from './attack-dialog';
import { ClusterWidePanel } from './cluster-wide-panel';
import { LevelCards } from './level-cards';
import { LevelChange } from './level-change';
import { ProtectionBanners } from './protection-banners';
import { isActive, levelNames, levelTone, levels, sourceNames } from './protection-catalog';

interface ProjectRow {
  readonly id: string;
  readonly name: string;
  readonly level: ProtectionLevel | 'inherit';
  readonly mode: ProtectionMode | null;
  readonly isUnderAttack: boolean;
  readonly routes: number;
  readonly ownSettings: number;
}

interface CustomRouteRow {
  readonly id: string;
  readonly label: string;
  readonly tone: Tone;
  readonly status: string;
  readonly source: string;
  readonly changes: string;
}

@Component({
  selector: 'ap-protection-page',
  imports: [PageHead, ProtectionBanners, LevelCards, ClusterWidePanel, EmptyState, Status, Icon, Button, WriteLock, RouterLink, TranslatePipe],
  templateUrl: './protection-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProtectionPage {
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly messages = inject(ErrorMessages);
  private readonly levelChange = inject(LevelChange);
  protected readonly auth = inject(Auth);
  protected readonly sirenIcon = Siren;
  protected readonly levels = levels;
  protected readonly levelNames = levelNames;
  protected readonly protection = httpResource<ProtectionView>(() => this.api.query('protection.get'));
  private readonly refresh = reloadEvery(this.protection);
  protected readonly view = computed(() => (this.protection.hasValue() ? this.protection.value() : undefined));
  protected readonly blockedLabel = computed(() => (this.view()?.mode === 'monitor' ? 'Would have blocked, 24 h' : 'Blocked, 24 h'));
  protected readonly blocked = computed(() => {
    const stats = this.view()?.stats;
    return (this.view()?.mode === 'monitor' ? stats?.wouldBlock : stats?.blocked) ?? 0;
  });
  protected readonly addresses = computed(() => this.i18n.plural(this.view()?.stats.addresses ?? 0, 'From {count} address', 'From {count} addresses'));
  protected readonly offRoutes = computed(() => this.view()?.routes.filter((r) => r.level === 'off').length ?? 0);
  protected readonly projectRows = computed<readonly ProjectRow[]>(() => {
    const view = this.view();
    if (!view) {
      return [];
    }
    return view.projects.map((project) => {
      const routes = view.routes.filter((r) => r.projectId === project.projectId);
      return {
        id: project.projectId,
        name: project.name,
        level: project.level ?? 'inherit',
        mode: project.mode,
        isUnderAttack: isActive(project.attack),
        routes: routes.length,
        ownSettings: routes.filter(hasOwnSettings).length,
      };
    });
  });
  protected readonly customRoutes = computed<readonly CustomRouteRow[]>(() => (this.view()?.routes ?? []).filter(hasOwnSettings).map((r) => this.customRow(r)));
  protected readonly inheritLabel = computed(() => this.i18n.t('Same as cluster ({level})', { level: this.i18n.t(levelNames[this.view()?.level ?? 'standard']) }));

  protected readonly applyClusterLevel = (level: ProtectionLevel) => {
    const view = this.view();
    return this.levelChange.apply({
      label: this.i18n.t('the cluster default'),
      before: view?.level ?? null,
      next: level,
      send: (next) => this.api.send('protection.set-cluster', { level: next ?? 'standard', mode: this.view()?.mode ?? 'enforce' }),
    });
  };

  protected async setMode(mode: ProtectionMode): Promise<void> {
    const view = this.view();
    if (!view || view.mode === mode) {
      return;
    }
    try {
      await this.api.send('protection.set-cluster', { level: view.level, mode });
      this.toaster.show(
        this.i18n.t(mode === 'monitor' ? 'Routes that follow the cluster now only log what they would block.' : 'Routes that follow the cluster now block what matches.'),
        { heading: this.i18n.t('Saved') },
      );
    } catch (problem) {
      this.toaster.show(this.messages.describe((problem as ApiProblem).code), { tone: 'error' });
    }
  }

  protected async setProjectLevel(row: ProjectRow, event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    const next = select.value === 'inherit' ? null : (select.value as ProtectionLevel);
    const applied = await this.levelChange.apply({
      label: row.name,
      before: row.level === 'inherit' ? null : row.level,
      next,
      send: (level) => this.api.send('protection.set-project', { projectId: row.id, level, mode: row.mode }),
    });
    if (!applied) {
      select.value = row.level;
    }
  }

  protected async startAttack(): Promise<void> {
    const view = this.view();
    if (!view) {
      return;
    }
    const choices = attackChoices(view, this.i18n, this.auth.canAdminister());
    const started = await openDialog<boolean, AttackDialogData>(this.dialog, AttackDialog, { choices, preset: choices[0]?.value ?? '' });
    if (started) {
      this.toaster.show(this.i18n.t('It applies on every replica and ends by itself.'), { heading: this.i18n.t('Under attack is on') });
    }
  }

  private customRow(route: RouteProtectionSummary): CustomRouteRow {
    const source = sourceNames[route.levelSource];
    const status = route.mode === 'monitor' && route.level !== 'off' && route.level !== 'underAttack' ? '{level}, monitoring' : '{level}';
    const changes = [
      ...(route.overrides ? [this.i18n.plural(route.overrides, '{count} protection changed', '{count} protections changed')] : []),
      ...(route.exceptions ? [this.i18n.plural(route.exceptions, '{count} exception', '{count} exceptions')] : []),
      ...route.extras.map((extra) => this.i18n.t(extraNames[extra] ?? extra)),
    ];
    return {
      id: route.routeId,
      label: routeLabel(route),
      tone: levelTone(route.level, route.mode),
      status: this.i18n.t(status, { level: this.i18n.t(levelNames[route.level]) }),
      source: this.i18n.t(source),
      changes: changes.join(' · ') || '–',
    };
  }
}

const extraNames: Readonly<Record<string, string>> = {
  countries: 'Countries',
  datacenter: 'Datacenter networks',
  signIn: 'Sign in first',
  clientCertificates: 'Client certificates',
  paths: 'Only these paths',
  contentSecurityPolicy: 'Content Security Policy',
  json: 'JSON limits',
};

function hasOwnSettings(route: RouteProtectionSummary): boolean {
  return route.levelSource === 'route' || route.modeSource === 'route' || route.overrides > 0 || route.exceptions > 0 || route.extras.length > 0;
}

