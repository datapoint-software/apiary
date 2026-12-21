import { ProtectionView, UnderAttack } from '../api/models';
import { routeLabel } from '../routes/route-label';
import { isActive } from './protection-catalog';

export type AttackScope = 'cluster' | 'project' | 'route';

export interface ActiveAttack {
  readonly scope: AttackScope;
  readonly id: string | null;
  readonly name: string;
  readonly attack: UnderAttack;
}

export function activeAttacks(view: ProtectionView, now = Date.now()): readonly ActiveAttack[] {
  const attacks: ActiveAttack[] = [];
  if (isActive(view.attack, now)) {
    attacks.push({ scope: 'cluster', id: null, name: '', attack: view.attack });
  }
  for (const project of view.projects) {
    if (isActive(project.attack, now)) {
      attacks.push({ scope: 'project', id: project.projectId, name: project.name, attack: project.attack });
    }
  }
  for (const route of view.routes) {
    if (isActive(route.attack, now)) {
      attacks.push({ scope: 'route', id: route.routeId, name: routeLabel(route), attack: route.attack });
    }
  }
  return attacks;
}
