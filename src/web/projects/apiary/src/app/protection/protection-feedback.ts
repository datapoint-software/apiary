import { Service, inject } from '@angular/core';
import { ApiProblem, ErrorMessages, I18n, Toaster } from '@datapoint/apiary-ui';

@Service()
export class ProtectionFeedback {
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  private readonly messages = inject(ErrorMessages);

  async run(action: () => Promise<unknown>, heading: string, name = ''): Promise<boolean> {
    try {
      await action();
      this.toaster.show(this.i18n.t('Every replica uses it within seconds.'), { heading: this.i18n.t(heading, { name: this.i18n.t(name) }) });
      return true;
    } catch (problem) {
      this.toaster.show(this.messages.describe((problem as ApiProblem).code), { tone: 'error' });
      return false;
    }
  }
}
