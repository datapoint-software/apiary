import { I18n } from '@datapoint/apiary-ui';
import { ProtectionView } from '../api/models';
import { routeLabel } from '../routes/route-label';
import { AttackChoice } from './attack-dialog';

export function attackChoices(view: ProtectionView, i18n: I18n, includeCluster: boolean): readonly AttackChoice[] {
  return [
    ...(includeCluster ? [{ value: 'cluster', label: i18n.t('Every route') }] : []),
    ...view.projects.map((p) => ({ value: `project:${p.projectId}`, label: i18n.t('Project {name}', { name: p.name }) })),
    ...view.routes.map((r) => ({ value: `route:${r.routeId}`, label: routeLabel(r) })),
  ];
}
