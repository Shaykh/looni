import { z } from 'zod';

const httpUrl = z.url({ protocol: /^https?$/ }).transform((value) => value.replace(/\/+$/, ''));

const schema = z.object({
  apiBaseUrl: httpUrl,
  oidcAuthority: httpUrl,
  oidcClientId: z.string().trim().min(1),
  // Bandeau d'environnement (recette) : absent en production.
  environmentBanner: z.string().trim().min(1).max(200).optional(),
});

export type AppConfig = z.infer<typeof schema>;

/** Lue au démarrage, jamais mise en cache : la même image sert tous les environnements. */
export async function loadConfig(fetchImpl: typeof fetch = fetch): Promise<AppConfig> {
  const response = await fetchImpl('/config.json', { cache: 'no-store' });
  if (!response.ok) {
    throw new Error('config.json unavailable');
  }
  return schema.parse(await response.json());
}
