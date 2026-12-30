import type { components } from '@pnmt/api-client/schema';
import { useQuery } from '@tanstack/react-query';
import { unwrap, useApi } from '../api/api';

export type Unit = components['schemas']['OrganizationUnit'];
export type UnitType = components['schemas']['OrganizationUnitType'];

/** Toutes les unités, pour les listes de choix (le contrat ne pagine pas). */
export function useAllUnits(enabled = true) {
  const api = useApi();
  return useQuery({
    queryKey: ['units', 'all'],
    enabled,
    queryFn: async () =>
      unwrap(
        await api.GET('/api/backoffice/v1/organizations', {
          params: { query: { includeInactive: true } },
        }),
      ),
  });
}

/** « Établissement > UFR > Département ». */
export function unitPath(unit: Unit, byId: Map<string, Unit>): string {
  const names = [unit.name];
  const seen = new Set([unit.id]);
  let parentId = unit.parentId;
  while (parentId && !seen.has(parentId)) {
    seen.add(parentId);
    const parent = byId.get(parentId);
    if (!parent) {
      break;
    }
    names.unshift(parent.name);
    parentId = parent.parentId;
  }
  return names.join(' > ');
}

export function unitOptions(units: Unit[], keep: (unit: Unit) => boolean) {
  const byId = new Map(units.map((unit) => [unit.id, unit]));
  return units
    .filter(keep)
    .map((unit) => ({ value: unit.id, label: unitPath(unit, byId) }))
    .sort((a, b) => a.label.localeCompare(b.label, 'fr'));
}

/** Types d'enfants autorisés (RG-002). */
export function childTypes(parent: Unit): UnitType[] {
  if (!parent.parentId) {
    return ['faculty', 'ufr', 'school', 'institute', 'laboratory', 'research_team'];
  }
  switch (parent.type) {
    case 'faculty':
    case 'ufr':
    case 'school':
    case 'institute':
      return ['department', 'laboratory', 'research_team'];
    case 'department':
      return ['program', 'laboratory', 'research_team'];
    case 'laboratory':
      return ['research_team'];
    default:
      return [];
  }
}
