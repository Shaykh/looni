// Appels a l'API, cote serveur uniquement, sans cache : /me est propre a chaque utilisateur.
import { createPnmtClient } from '@pnmt/api-client';
import type { components } from '@pnmt/api-client/schema';

export type MyProfile = components['schemas']['MyProfile'];
export type OrganizationUnit = components['schemas']['OrganizationUnit'];

export function apiClient(accessToken?: string) {
  const baseUrl = process.env.PNMT_API_BASE_URL;
  if (!baseUrl) {
    throw new Error('Portal configuration: missing environment variable(s): PNMT_API_BASE_URL');
  }
  return createPnmtClient({
    baseUrl: baseUrl.replace(/\/+$/, ''),
    getAccessToken: () => accessToken,
    fetch: (request) => fetch(request, { cache: 'no-store', signal: AbortSignal.timeout(10_000) }),
  });
}
