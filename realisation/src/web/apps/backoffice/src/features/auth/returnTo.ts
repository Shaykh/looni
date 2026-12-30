export const callbackPath = '/auth/callback';

/** Seule une adresse interne est admise comme retour après connexion. */
export function safeReturnTo(value: unknown, origin: string): string {
  if (typeof value !== 'string' || !value.startsWith('/') || value.includes('\\')) {
    return '/';
  }
  // Une adresse comme « //[ » est refusée par URL : repli, sans faire échouer le démarrage.
  if (!URL.canParse(value, origin)) {
    return '/';
  }
  const url = new URL(value, origin);
  const path = url.pathname;
  if (url.origin !== origin || path.startsWith('//') || path.startsWith(callbackPath)) {
    return '/';
  }
  return path + url.search + url.hash;
}
