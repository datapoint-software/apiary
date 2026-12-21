import { schema } from '@angular/forms/signals';
import { wholeNumber } from '@datapoint/apiary-ui';

export interface LimitsModel {
  headerTimeoutSeconds: number | null;
  minimumBytesPerSecond: number | null;
  connectionsPerAddress: number | null;
  streamsPerConnection: number | null;
  headerKilobytes: number | null;
  tls: 'modern' | 'tls13Only';
  unknownHosts: 'close' | 'notFoundPage';
}

export const limitsRules = schema<LimitsModel>((limits) => {
  wholeNumber(limits.headerTimeoutSeconds, 1, 120);
  wholeNumber(limits.minimumBytesPerSecond, 0, 100_000);
  wholeNumber(limits.connectionsPerAddress, 10, 100_000);
  wholeNumber(limits.streamsPerConnection, 10, 1000);
  wholeNumber(limits.headerKilobytes, 8, 128);
});
