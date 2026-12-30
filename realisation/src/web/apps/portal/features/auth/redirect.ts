// Protection contre les redirections ouvertes (callbackUrl).
const PLACEHOLDER = 'http://portal.invalid';

/** Chemin local du portail, ou `fallback` pour toute autre valeur. */
export function safeCallbackPath(value: unknown, fallback = '/'): string {
  if (typeof value !== 'string' || !value.startsWith('/')) {
    return fallback;
  }
  // Une valeur comme « //[ » est refusee par `URL` : repli, sans faire echouer la page.
  if (!URL.canParse(value, PLACEHOLDER)) {
    return fallback;
  }
  const url = new URL(value, PLACEHOLDER);
  const path = `${url.pathname}${url.search}${url.hash}`;
  return url.origin === PLACEHOLDER && !path.startsWith('//') ? path : fallback;
}

/** Callback `redirect` de next-auth : meme origine que le portail, sinon l'accueil. */
export function safeRedirect(url: string, baseUrl: string): string {
  try {
    const target = new URL(url, baseUrl);
    return target.origin === new URL(baseUrl).origin ? target.href : baseUrl;
  } catch {
    return baseUrl;
  }
}
