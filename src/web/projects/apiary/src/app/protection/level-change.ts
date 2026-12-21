import { Service, inject } from '@angular/core';
import { ApiProblem, Confirmer, ErrorMessages, I18n, Toaster } from '@datapoint/apiary-ui';
import { ProtectionLevel } from '../api/models';
import { levelNames } from './protection-catalog';

export interface LevelChangeRequest {
  readonly label: string;
  readonly before: ProtectionLevel | null;
  readonly next: ProtectionLevel | null;
  readonly send: (level: ProtectionLevel | null) => Promise<void>;
}

@Service()
export class LevelChange {
  private readonly confirmer = inject(Confirmer);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly messages = inject(ErrorMessages);

  async apply(request: LevelChangeRequest): Promise<boolean> {
    if (request.next === 'off') {
      return this.confirmOff(request);
    }
    try {
      await request.send(request.next);
      this.announce(request);
      return true;
    } catch (problem) {
      this.toaster.show(this.describe(problem), { tone: 'error' });
      return false;
    }
  }

  private async confirmOff(request: LevelChangeRequest): Promise<boolean> {
    const confirmed = await this.confirmer.confirm({
      heading: this.i18n.t('Turn protection off for {name}?', { name: request.label }),
      text: this.i18n.t(
        'Apiary stops checking its requests: leaked files, attack tools, known exploits, scanners and password guessing all reach the app. Connection limits still apply. Choose Basic instead if something is blocked by mistake, or add an exception.',
      ),
      confirm: this.i18n.t('Turn protection off'),
      busy: this.i18n.t('Turning off…'),
      action: () => request.send('off'),
    });
    if (confirmed) {
      this.announce(request);
    }
    return confirmed;
  }

  private announce(request: LevelChangeRequest): void {
    const text =
      request.next === null
        ? this.i18n.t('{name} follows the level above it again. Applied on every replica.', { name: request.label })
        : this.i18n.t('{name} is now {level}. Applied on every replica.', { name: request.label, level: this.i18n.t(levelNames[request.next]) });
    this.toaster.show(text, {
      action: {
        label: this.i18n.t('Undo'),
        run: () => void request.send(request.before).catch((problem: unknown) => this.toaster.show(this.describe(problem), { tone: 'error' })),
      },
    });
  }

  private describe(problem: unknown): string {
    return this.messages.describe((problem as ApiProblem).code);
  }
}
