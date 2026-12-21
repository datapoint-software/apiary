import { ChangeDetectionStrategy, Component, input, linkedSignal } from '@angular/core';
import { TranslatePipe } from '@datapoint/apiary-ui';
import { ProtectionLevel } from '../api/models';
import { WriteLock } from '../cluster/write-lock';
import { levelNames, levelTexts, levels } from './protection-catalog';

@Component({
  selector: 'ap-level-cards',
  imports: [WriteLock, TranslatePipe],
  templateUrl: './level-cards.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LevelCards {
  readonly level = input.required<ProtectionLevel | null>();
  readonly name = input.required<string>();
  readonly disabled = input(false);
  readonly apply = input.required<(level: ProtectionLevel) => Promise<boolean>>();
  protected readonly selected = linkedSignal(() => this.level());
  protected readonly levels = levels;
  protected readonly names = levelNames;
  protected readonly texts = levelTexts;

  protected async choose(level: ProtectionLevel): Promise<void> {
    const previous = this.selected();
    this.selected.set(level);
    const applied = await this.apply()(level);
    if (!applied) {
      this.selected.set(previous);
    }
  }
}
