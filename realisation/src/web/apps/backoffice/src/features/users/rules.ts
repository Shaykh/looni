import type { RoleCode } from '../auth/roles';
import type { Session } from '../auth/session';
import type { User } from './api';

/** Ce que l'écran propose ; l'API reste seule juge. */

const byInstitutionAdmin: RoleCode[] = ['library-manager', 'validator', 'supervisor', 'depositor'];

/** RG-017 ; « reader » est attribué d'office à tout compte. */
export function assignableRoles(isNational: boolean): RoleCode[] {
  // Les rôles les plus puissants en dernier : le premier proposé est pré-sélectionné.
  return isNational
    ? [...byInstitutionAdmin, 'institution-admin', 'digitization-provider', 'national-admin']
    : byInstitutionAdmin;
}

export function scopeRequired(isNational: boolean, role: RoleCode): boolean {
  if (role === 'national-admin' || role === 'reader') return false;
  return role === 'supervisor' || role === 'depositor' ? !isNational : true;
}

export function scopeIsInstitution(role: RoleCode): boolean {
  return role === 'institution-admin' || role === 'digitization-provider';
}

export function userRights(session: Session, user: User) {
  const none = {
    self: user.id === session.me.id,
    rename: false,
    suspend: false,
    disable: false,
    reactivate: false,
    company: false,
    endDate: false,
    removeEndDate: false,
    reserved: false,
  };
  if (none.self) {
    return none;
  }
  const has = (role: RoleCode) => (user.roleAssignments ?? []).some((a) => a.role === role);
  const national = session.isNational;
  const provider =
    has('digitization-provider') || Boolean(user.providerCompany && user.accountEndDate);
  // RG-018 : comptes d'administrateurs réservés ; RG-023 : un prestataire ne peut qu'être suspendu.
  const otherAdmin = !national && has('institution-admin');
  const reservedStatus = !national && (otherAdmin || Boolean(user.statusReservedToNational));
  return {
    ...none,
    rename: national || (!otherAdmin && !has('national-admin')),
    suspend: user.status === 'active' && !otherAdmin,
    disable: user.status !== 'disabled' && !reservedStatus && (national || !provider),
    reactivate: user.status !== 'active' && !reservedStatus && (national || !provider),
    // Tout compte : l'entreprise est exigée avant d'attribuer le rôle prestataire (RG-023).
    company: national,
    endDate: national || (!otherAdmin && !provider),
    // RG-023 : impossible tant que le rôle prestataire est en cours.
    removeEndDate: national && Boolean(user.accountEndDate) && !has('digitization-provider'),
    reserved: !national && user.status !== 'active' && Boolean(user.statusReservedToNational),
  };
}

export function canManageAssignment(session: Session, user: User, role: RoleCode): boolean {
  return user.id !== session.me.id && assignableRoles(session.isNational).includes(role);
}
