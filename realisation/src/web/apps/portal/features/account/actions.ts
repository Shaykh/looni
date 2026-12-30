'use server';

// Les arguments viennent du navigateur : ils sont revalides ici. Aucune saisie n'est journalisee.
import { ApiError } from '@pnmt/api-client';
import { revalidatePath } from 'next/cache';
import { isAccessTokenFresh, readAuthConfig, refreshSession } from '../../auth';
import { readSession } from '../auth/session';
import { apiClient } from './api';
import { affiliationSchema, profileSchema, type ActionResult } from './schemas';

export async function updateProfile(input: unknown): Promise<ActionResult> {
  const values = profileSchema.safeParse(input);
  if (!values.success) {
    return invalid(values.error.issues);
  }
  const { displayName, email } = values.data;
  return call((api) =>
    api.PATCH('/api/public/v1/me', {
      body: { displayName, notificationPreferences: { email } },
    }),
  );
}

export async function requestAffiliation(input: unknown): Promise<ActionResult> {
  const values = affiliationSchema.safeParse(input);
  if (!values.success) {
    return invalid(values.error.issues);
  }
  const { institutionId, status, studentNumber, comment } = values.data;
  return call((api) =>
    api.POST('/api/public/v1/me/affiliation-requests', {
      body: {
        institutionId,
        status,
        studentNumber: studentNumber || undefined,
        comment: comment || undefined,
      },
    }),
  );
}

function invalid(issues: { path: PropertyKey[] }[]): ActionResult {
  return { ok: false, code: 'validation.failed', fields: issues.map((i) => String(i.path[0])) };
}

async function call(
  send: (api: ReturnType<typeof apiClient>) => Promise<{ response: Response }>,
): Promise<ActionResult> {
  const session = await readSession();
  if (!session) {
    return { ok: false, code: 'auth.required' };
  }
  if (!isAccessTokenFresh(session)) {
    // Le proxy n'a pas pu rafraichir : refus (session expiree) ou panne de Keycloak.
    const { kind } = await refreshSession(session, readAuthConfig());
    return { ok: false, code: kind === 'rejected' ? 'auth.required' : 'identity.unavailable' };
  }
  const api = apiClient(session.accessToken);
  try {
    const { response } = await send(api);
    if (!response.ok) {
      return { ok: false, code: response.status === 401 ? 'auth.required' : 'server.error' };
    }
  } catch (error) {
    if (!(error instanceof ApiError)) {
      return { ok: false, code: 'network' };
    }
    return {
      ok: false,
      code: error.status === 401 ? 'auth.required' : error.code,
      fields: Object.keys(error.errors ?? {}).map((key) => key[0]!.toLowerCase() + key.slice(1)),
    };
  }
  revalidatePath('/mon-compte');
  return { ok: true };
}
