// Appels a l'API, cote serveur uniquement, sans cache : /me est propre a chaque utilisateur.
import { isIP } from 'node:net';
import { createPnmtClient } from '@pnmt/api-client';
import type { components } from '@pnmt/api-client/schema';
import { headers } from 'next/headers';

export type MyProfile = components['schemas']['MyProfile'];
export type OrganizationUnit = components['schemas']['OrganizationUnit'];

/**
 * Adresse du navigateur : la derniere valeur de X-Forwarded-For, seule ajoutee par le proxy de confiance (les
 * precedentes viennent du client). Rien si elle est absente ou n'est pas une adresse IP.
 */
async function clientAddress(): Promise<string | undefined> {
  const value = (await headers()).get('x-forwarded-for')?.split(',').at(-1)?.trim();
  return value && isIP(value) ? value : undefined;
}

export function apiClient(accessToken?: string) {
  const baseUrl = process.env.PNMT_API_BASE_URL;
  if (!baseUrl) {
    throw new Error('Portal configuration: missing environment variable(s): PNMT_API_BASE_URL');
  }
  return createPnmtClient({
    baseUrl: baseUrl.replace(/\/+$/, ''),
    getAccessToken: () => accessToken,
    fetch: async (request) => {
      const address = await clientAddress();
      if (address) {
        request.headers.set('X-Forwarded-For', address);
      }
      return fetch(request, { cache: 'no-store', signal: AbortSignal.timeout(10_000) });
    },
  });
}
