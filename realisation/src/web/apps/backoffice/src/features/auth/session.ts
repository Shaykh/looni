import { createContext, useContext } from 'react';
import type { MyProfile } from './roles';

export interface Session {
  me: MyProfile;
  isNational: boolean;
  /** Administration des comptes, des affiliations et des paramétrages. Sans valeur de contrôle. */
  isAdmin: boolean;
  /** Établissements administrés par un institution-admin. */
  adminInstitutionIds: string[];
  logout: () => void;
}

export function createSession(me: MyProfile, logout: () => void): Session {
  const isNational = me.roles.some((a) => a.role === 'national-admin');
  const adminInstitutionIds = me.roles.flatMap((a) =>
    a.role === 'institution-admin' && a.scopeUnitId ? [a.scopeUnitId] : [],
  );
  return {
    me,
    isNational,
    isAdmin: isNational || adminInstitutionIds.length > 0,
    adminInstitutionIds,
    logout,
  };
}

export const SessionContext = createContext<Session | null>(null);

export function useSession(): Session {
  const session = useContext(SessionContext);
  if (!session) {
    throw new Error('SessionContext missing');
  }
  return session;
}
