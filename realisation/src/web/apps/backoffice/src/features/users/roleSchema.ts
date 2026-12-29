import { z } from 'zod';
import { messages } from '../../messages/fr';
import { today } from '../../shared/dates';
import type { RoleCode } from '../auth/roles';
import { assignableRoles, scopeRequired } from './rules';

export function roleSchema(isNational: boolean) {
  return z
    .object({
      role: z.enum(assignableRoles(isNational) as [RoleCode, ...RoleCode[]]),
      scopeUnitId: z.string(),
      endDate: z
        .string()
        .refine((day) => day === '' || day >= today(), messages.validation.notPast),
    })
    .superRefine((value, context) => {
      if (scopeRequired(isNational, value.role) && !value.scopeUnitId) {
        context.addIssue({
          code: 'custom',
          path: ['scopeUnitId'],
          message: messages.validation.required,
        });
      }
    });
}

export type RoleValues = z.infer<ReturnType<typeof roleSchema>>;

export function toRoleInput({ role, scopeUnitId, endDate }: RoleValues) {
  return {
    role,
    scopeUnitId: role === 'national-admin' ? null : scopeUnitId || null,
    endDate: endDate || undefined,
  };
}
