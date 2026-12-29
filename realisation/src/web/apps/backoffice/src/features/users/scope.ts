import { unitOptions, type Unit } from '../../shared/units';
import type { RoleCode } from '../auth/roles';
import type { Session } from '../auth/session';
import { scopeIsInstitution } from './rules';

/** Portées proposées : actives, dans celle de l'acteur, et conformes au rôle. */
export function scopeOptions(units: Unit[], session: Session, role: RoleCode) {
  return unitOptions(
    units,
    (unit) =>
      unit.active &&
      (session.isNational || session.adminInstitutionIds.includes(unit.institutionId ?? '')) &&
      (!scopeIsInstitution(role) || !unit.parentId),
  );
}
