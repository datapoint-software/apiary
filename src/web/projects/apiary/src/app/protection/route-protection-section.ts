import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Banner, Button, I18n, Status, TranslatePipe, Tone } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { ProtectionLevel, ProtectionMode, ProtectionRuleView, ProtectionStateView, RouteProtectionView } from '../api/models';
import { utcDateTime } from '../api/time-ago';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { StackTag } from '../stacks/stack-tag';
import { AttackDialog, AttackDialogData } from './attack-dialog';
import { LevelChange } from './level-change';
import { isActive, levelNames, levelTone, levels, protectionById, protections } from './protection-catalog';
import { ProtectionFeedback } from './protection-feedback';
import { RouteExceptions } from './route-exceptions';
import { RouteExtras } from './route-extras';

type OverrideChoice = 'level' | 'on' | 'off';

interface ProtectionRow {
  readonly id: string;
  readonly name: string;
  readonly help: string;
  readonly on: boolean;
  readonly choice: OverrideChoice;
  readonly note: string | null;
}

interface LoadedView {
  readonly routeId: string | undefined;
  readonly view: RouteProtectionView | undefined;
}

function choiceOf(state: ProtectionStateView): OverrideChoice {
  if (!state.overridden) {
    return 'level';
  }
  return state.on ? 'on' : 'off';
}

function catalogOrder(id: string): number {
  const index = protections.findIndex((p) => p.id === id);
  return index < 0 ? protections.length : index;
}

const overrideValues: Readonly<Record<OverrideChoice, boolean | null>> = { level: null, on: true, off: false };

@Component({
  selector: 'ap-route-protection-section',
  imports: [Banner, Button, Status, StackTag, WriteLock, RouterLink, RouteExceptions, RouteExtras, TranslatePipe],
  templateUrl: './route-protection-section.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RouteProtectionSection {
  readonly routeId = input<string>();
  readonly label = input.required<string>();
  readonly stack = input<string>();
  readonly canWrite = input(false);
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly i18n = inject(I18n);
  private readonly levelChange = inject(LevelChange);
  private readonly feedback = inject(ProtectionFeedback);
  protected readonly levels = levels;
  protected readonly levelNames = levelNames;
  protected readonly protection = httpResource<RouteProtectionView>(() => {
    const routeId = this.routeId();
    return routeId ? this.api.query('protection.get-route', { routeId }) : undefined;
  });
  protected readonly rules = httpResource<ProtectionRuleView[]>(() => (this.routeId() ? this.api.query('protection.list-rules') : undefined), {
    defaultValue: [],
  });
  protected readonly view = linkedSignal<LoadedView, RouteProtectionView | undefined>({
    source: () => ({ routeId: this.routeId(), view: this.protection.hasValue() ? this.protection.value() : undefined }),
    computation: ({ routeId, view }, previous) => view ?? (previous?.source.routeId === routeId ? previous?.value : undefined),
  });
  protected readonly tone = computed<Tone>(() => {
    const view = this.view();
    return view ? levelTone(view.level, view.mode) : 'off';
  });
  protected readonly status = computed(() => {
    const view = this.view();
    if (!view) {
      return '';
    }
    const level = this.i18n.t(levelNames[view.level]);
    return view.mode === 'monitor' && view.level !== 'off' ? this.i18n.t('{level}, monitoring', { level }) : level;
  });
  protected readonly inheritLabel = computed(() => {
    const view = this.view();
    return view && view.levelSource !== 'route'
      ? this.i18n.t('Same as project ({level})', { level: this.i18n.t(levelNames[view.level]) })
      : this.i18n.t('Same as project');
  });
  protected readonly attackUntil = computed(() => {
    const attack = this.view()?.attack;
    return isActive(attack) ? utcDateTime(attack.until).slice(11) : null;
  });
  protected readonly protectionRows = computed<readonly ProtectionRow[]>(() =>
    [...(this.view()?.protections ?? [])].sort((a, b) => catalogOrder(a.id) - catalogOrder(b.id)).map((state) => ({
      id: state.id,
      name: protectionById(state.id)?.name ?? state.id,
      help: protectionById(state.id)?.help ?? '',
      on: state.on,
      choice: choiceOf(state),
      note: state.note,
    })),
  );
  protected readonly changedCount = computed(() => this.protectionRows().filter((row) => row.choice !== 'level').length);

  protected async setLevel(view: RouteProtectionView, event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    const next = select.value === 'inherit' ? null : (select.value as ProtectionLevel);
    const applied = await this.levelChange.apply({
      label: this.label(),
      before: view.ownLevel,
      next,
      send: (level) => this.api.send('protection.set-route', { routeId: view.routeId, level, mode: view.ownMode }),
    });
    if (!applied) {
      select.value = view.ownLevel ?? 'inherit';
    }
  }

  protected async setMode(view: RouteProtectionView, event: Event): Promise<void> {
    const value = (event.target as HTMLSelectElement).value;
    const mode = value === 'inherit' ? null : (value as ProtectionMode);
    await this.save(() => this.api.send('protection.set-route', { routeId: view.routeId, level: view.ownLevel, mode }), 'Saved');
  }

  protected async setOverride(view: RouteProtectionView, row: ProtectionRow, event: Event): Promise<void> {
    const on = overrideValues[(event.target as HTMLSelectElement).value as OverrideChoice];
    await this.save(() => this.api.send('protection.set-override', { routeId: view.routeId, protection: row.id, on, note: row.note }), 'Saved');
  }

  protected async startAttack(view: RouteProtectionView): Promise<void> {
    const choice = { value: `route:${view.routeId}`, label: this.label() };
    await openDialog<boolean, AttackDialogData>(this.dialog, AttackDialog, { choices: [choice], preset: choice.value });
  }

  protected async endAttack(view: RouteProtectionView): Promise<void> {
    await this.save(() => this.api.send('protection.end-attack', { scope: 'route', id: view.routeId }), 'Under attack ended');
  }

  private async save(action: () => Promise<unknown>, heading: string): Promise<void> {
    if (!(await this.feedback.run(action, heading))) {
      this.protection.reload();
    }
  }
}
