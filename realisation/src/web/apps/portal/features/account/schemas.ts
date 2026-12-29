// Memes contraintes que le contrat (MyProfileUpdate, requestAffiliation).
import { z } from 'zod';
import { messages } from '../../messages/fr';

export const affiliationStatuses = ['student', 'staff', 'researcher', 'alumni'] as const;

export const profileSchema = z.object({
  displayName: z
    .string()
    .trim()
    .min(1, messages.displayNameRequired)
    .max(200, messages.maxLength(200)),
  email: z.boolean(),
});

export const affiliationSchema = z.object({
  institutionId: z.uuid(messages.institutionRequired),
  status: z.enum(affiliationStatuses, messages.statusRequired),
  studentNumber: z.string().trim().max(50, messages.maxLength(50)),
  comment: z.string().trim().max(1000, messages.maxLength(1000)),
});

export type ProfileValues = z.infer<typeof profileSchema>;
export type AffiliationValues = z.input<typeof affiliationSchema>;

export interface ActionResult {
  ok: boolean;
  /** Code stable du Guide A7, `network` si l'API est injoignable. */
  code?: string;
  fields?: string[];
}
