import type { components } from '@pnmt/api-client/schema';

export type RoleCode = components['schemas']['RoleCode'];
export type MyProfile = components['schemas']['MyProfile'];

/** Rôles exigeant un second facteur (Sécurité §2) : ce sont aussi ceux du back-office. */
export const sensitiveRoles: readonly RoleCode[] = [
  'national-admin',
  'institution-admin',
  'library-manager',
  'validator',
  'digitization-provider',
];

export function hasSensitiveRole(me: MyProfile): boolean {
  return me.roles.some((assignment) => sensitiveRoles.includes(assignment.role));
}
