import { ApiError } from '@pnmt/api-client';
import { useState } from 'react';
import type { FieldValues, Path, UseFormReturn } from 'react-hook-form';
import { errorMessage } from '../api/errors';

export interface Failure {
  message: string;
  details: string[];
  stale: boolean;
}

/** Codes sans « errors » qui désignent un champ précis. */
const fieldByCode: Record<string, string> = {
  'organization.email-domain-taken': 'emailDomains',
  'organization.invalid-parent-type': 'type',
  'organization.invalid-move': 'parentId',
  'rights.download-less-restrictive': 'defaultAccessPolicy.downloadLevel',
  'discipline.duplicate-code': 'code',
  'user.duplicate-email': 'email',
};

/** « roleAssignments[0].role » devient « roleAssignments.0.role ». */
function toPath(key: string): string {
  return key.replace(/\[(\d+)\]/g, '.$1');
}

/**
 * Place les erreurs de l'API sur les champs affichés ; le reste va dans le résumé. La saisie n'est jamais effacée.
 */
export function useFailure<T extends FieldValues>(
  form: UseFormReturn<T> | null,
  fields: readonly string[],
  override?: (error: unknown) => string | undefined,
) {
  const [failure, setFailure] = useState<Failure | null>(null);

  function report(error: unknown) {
    const details: string[] = [];
    if (error instanceof ApiError) {
      const entries = Object.entries(error.errors ?? {});
      const code = fieldByCode[error.code];
      if (entries.length === 0 && code) {
        entries.push([code, [errorMessage(error)]]);
      }
      for (const [key, value] of entries) {
        const path = toPath(key);
        if (form && fields.includes(path.replace(/\.\d+\./, '.*.'))) {
          form.setError(path as Path<T>, { message: value.join(' ') }, { shouldFocus: true });
        } else {
          details.push(...value);
        }
      }
    }
    setFailure({
      message: override?.(error) ?? errorMessage(error),
      details,
      stale: error instanceof ApiError && error.code === 'concurrency.stale',
    });
  }

  return {
    failure,
    report,
    /** Refus décidé à l'écran, avant tout appel. */
    refuse: (message: string) => setFailure({ message, details: [], stale: false }),
    clear: () => setFailure(null),
  };
}
