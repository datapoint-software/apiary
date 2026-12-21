import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18n, Icon, PageHead, TranslatePipe } from '@datapoint/apiary-ui';
import { Check } from 'lucide';
import { AppliedLevel } from '../api/models';
import { ProtectionGroup, levelGives, levelNames, levelTexts, protectionGroups, protections } from './protection-catalog';

interface LevelCell {
  readonly level: AppliedLevel;
  readonly on: boolean;
  readonly value: string;
}

interface CatalogRow {
  readonly id: string;
  readonly name: string;
  readonly help: string;
  readonly cells: readonly LevelCell[];
}

const columns: readonly AppliedLevel[] = ['basic', 'standard', 'strict', 'underAttack'];

@Component({
  selector: 'ap-levels-page',
  imports: [PageHead, Icon, RouterLink, TranslatePipe],
  templateUrl: './levels-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LevelsPage {
  private readonly i18n = inject(I18n);
  protected readonly crumbs = computed(() => [{ label: this.i18n.t('Protection'), link: '/protection' }]);
  protected readonly checkIcon = Check;
  protected readonly columns = columns;
  protected readonly names = levelNames;
  protected readonly texts = levelTexts;
  protected readonly groups = protectionGroups.map((group) => ({ group, rows: rowsOf(group) }));
}

function rowsOf(group: ProtectionGroup): readonly CatalogRow[] {
  return protections
    .filter((p) => p.group === group)
    .map((p) => ({
      id: p.id,
      name: p.name,
      help: p.help,
      cells: columns.map((level) => {
        const gives = levelGives(p, level);
        return { level, on: gives === true, value: typeof gives === 'string' ? gives : '' };
      }),
    }));
}
