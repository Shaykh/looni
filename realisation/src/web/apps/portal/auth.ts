// Session du portail (Guide B3) : les jetons restent dans le cookie de session chiffre par next-auth.
import type { AuthOptions } from 'next-auth';
import { encode, type JWT } from 'next-auth/jwt';
import KeycloakProvider from 'next-auth/providers/keycloak';
import { safeRedirect } from './features/auth/redirect';

export const CLIENT_ID = 'pnmt-portal';
// Duree maximale d'une session SSO du realm (8 h) : au-dela, le jeton de rafraichissement est refuse.
export const SESSION_MAX_AGE = 8 * 60 * 60;
// Marge avant expiration du jeton d'acces (5 min) a partir de laquelle il est rafraichi.
const REFRESH_MARGIN_SECONDS = 60;
// Taille maximale d'un morceau, identique a celle de next-auth.
const CHUNK_SIZE = 3933;

declare module 'next-auth/jwt' {
  interface JWT {
    accessToken?: string;
    refreshToken?: string;
    /** Secondes depuis l'epoque Unix. */
    accessTokenExpires?: number;
  }
}

/** Configuration lue a chaque appel : la meme image sert tous les environnements. */
export function readAuthConfig() {
  const required = [
    'NEXTAUTH_URL',
    'NEXTAUTH_SECRET',
    'PNMT_KEYCLOAK_ISSUER',
    'PNMT_PORTAL_CLIENT_SECRET',
  ] as const;
  const missing = required.filter((name) => !process.env[name]);
  if (missing.length > 0) {
    // Les noms seulement, jamais les valeurs.
    throw new Error(`Portal configuration: missing environment variable(s): ${missing.join(', ')}`);
  }
  const trim = (value: string) => value.replace(/\/+$/, '');
  const issuer = trim(process.env.PNMT_KEYCLOAK_ISSUER!);
  return {
    portalUrl: trim(process.env.NEXTAUTH_URL!),
    secret: process.env.NEXTAUTH_SECRET!,
    issuer,
    internalIssuer: trim(process.env.PNMT_KEYCLOAK_INTERNAL_URL || issuer),
    clientSecret: process.env.PNMT_PORTAL_CLIENT_SECRET!,
  };
}

export type AuthConfig = ReturnType<typeof readAuthConfig>;

export function isSecureCookie(): boolean {
  return (process.env.NEXTAUTH_URL ?? '').startsWith('https://');
}

export function sessionCookieName(): string {
  return `${isSecureCookie() ? '__Secure-' : ''}next-auth.session-token`;
}

export function isAccessTokenFresh(token: JWT, marginSeconds = 0): boolean {
  return (token.accessTokenExpires ?? 0) - marginSeconds > Date.now() / 1000;
}

export function needsRefresh(token: JWT): boolean {
  return !isAccessTokenFresh(token, REFRESH_MARGIN_SECONDS);
}

export function buildAuthOptions(config: AuthConfig): AuthOptions {
  const endpoint = (base: string, name: string) => `${base}/protocol/openid-connect/${name}`;
  return {
    secret: config.secret,
    session: { strategy: 'jwt', maxAge: SESSION_MAX_AGE },
    pages: { signIn: '/connexion', error: '/connexion' },
    providers: [
      KeycloakProvider({
        clientId: CLIENT_ID,
        clientSecret: config.clientSecret,
        issuer: config.issuer,
        // Pas de decouverte : le navigateur utilise l'adresse publique, le serveur l'adresse interne.
        wellKnown: undefined,
        authorization: {
          url: endpoint(config.issuer, 'auth'),
          params: { scope: 'openid email profile' },
        },
        token: endpoint(config.internalIssuer, 'token'),
        jwks_endpoint: endpoint(config.internalIssuer, 'certs'),
        checks: ['pkce', 'state'],
      }),
    ],
    callbacks: {
      jwt({ token, account }) {
        if (!account) {
          return token;
        }
        return {
          sub: token.sub,
          name: token.name,
          accessToken: account.access_token,
          refreshToken: account.refresh_token,
          accessTokenExpires: account.expires_at,
        };
      },
      // Seul le nom affiche sort du cookie : /api/auth/session ne porte aucun jeton.
      session({ session, token }) {
        return { user: { name: token.name }, expires: session.expires };
      },
      redirect: ({ url, baseUrl }) => safeRedirect(url, baseUrl),
    },
    // Le journal par defaut recopie les objets d'erreur, qui peuvent contenir des jetons : code seul.
    logger: {
      error: (code) => logCode('error', code),
      warn: (code) => logCode('warn', code),
      debug: () => {},
    },
  };
}

function logCode(level: 'error' | 'warn', code: string) {
  // Le code peut venir du navigateur (action _log de next-auth) : forme controlee.
  console[level](`auth: ${/^[A-Z0-9_]{1,60}$/.test(code) ? code : 'UNKNOWN'}`);
}

export type RefreshResult =
  { kind: 'refreshed'; token: JWT } | { kind: 'rejected' } | { kind: 'unavailable' };

// Une seule demande en cours par jeton de rafraichissement : les requetes simultanees la partagent.
const pending = new Map<string, Promise<RefreshResult>>();

export function refreshSession(token: JWT, config: AuthConfig): Promise<RefreshResult> {
  const refreshToken = token.refreshToken;
  if (!refreshToken) {
    return Promise.resolve({ kind: 'rejected' });
  }
  let result = pending.get(refreshToken);
  if (!result) {
    result = requestRefresh(token, refreshToken, config).finally(() =>
      pending.delete(refreshToken),
    );
    pending.set(refreshToken, result);
  }
  return result;
}

async function requestRefresh(
  token: JWT,
  refreshToken: string,
  config: AuthConfig,
): Promise<RefreshResult> {
  try {
    const response = await fetch(`${config.internalIssuer}/protocol/openid-connect/token`, {
      method: 'POST',
      body: new URLSearchParams({
        grant_type: 'refresh_token',
        refresh_token: refreshToken,
        client_id: CLIENT_ID,
        client_secret: config.clientSecret,
      }),
      cache: 'no-store',
      signal: AbortSignal.timeout(10_000),
    });
    // 400 et 401 : Keycloak refuse (session close, compte desactive). Le reste est passager.
    if (response.status === 400 || response.status === 401) {
      return { kind: 'rejected' };
    }
    if (!response.ok) {
      return { kind: 'unavailable' };
    }
    const body = (await response.json()) as {
      access_token?: string;
      expires_in?: number;
      refresh_token?: string;
    };
    if (!body.access_token || !body.expires_in) {
      return { kind: 'unavailable' };
    }
    return {
      kind: 'refreshed',
      token: {
        ...token,
        accessToken: body.access_token,
        accessTokenExpires: Math.floor(Date.now() / 1000) + body.expires_in,
        refreshToken: body.refresh_token ?? refreshToken,
      },
    };
  } catch {
    return { kind: 'unavailable' };
  }
}

/** Chiffre la session et la decoupe comme next-auth (cookie, ou cookie.0, cookie.1...). */
export async function sessionCookieChunks(token: JWT, config: AuthConfig) {
  const value = await encode({ token, secret: config.secret, maxAge: SESSION_MAX_AGE });
  const name = sessionCookieName();
  if (value.length <= CHUNK_SIZE) {
    return [{ name, value }];
  }
  return Array.from({ length: Math.ceil(value.length / CHUNK_SIZE) }, (_, index) => ({
    name: `${name}.${index}`,
    value: value.slice(index * CHUNK_SIZE, (index + 1) * CHUNK_SIZE),
  }));
}

export function sessionCookieOptions(maxAge = SESSION_MAX_AGE) {
  return {
    httpOnly: true,
    sameSite: 'lax' as const,
    path: '/',
    secure: isSecureCookie(),
    maxAge,
  };
}

export function isSessionCookie(name: string): boolean {
  const base = sessionCookieName();
  return name === base || name.startsWith(`${base}.`);
}

/**
 * Ferme la session Keycloak de serveur a serveur : aucun jeton ne passe par le navigateur.
 * `false` : fermeture non confirmee (panne ou refus autre que « session deja close »).
 */
export async function closeSession(config: AuthConfig, refreshToken: string): Promise<boolean> {
  try {
    const response = await fetch(`${config.internalIssuer}/protocol/openid-connect/logout`, {
      method: 'POST',
      body: new URLSearchParams({
        client_id: CLIENT_ID,
        client_secret: config.clientSecret,
        refresh_token: refreshToken,
      }),
      cache: 'no-store',
      signal: AbortSignal.timeout(5_000),
    });
    return response.ok || response.status === 400;
  } catch {
    return false;
  }
}

/** Repli : fin de session publique sans jeton, Keycloak demande confirmation a l'utilisateur. */
export function logoutConfirmationUrl(config: AuthConfig): string {
  const url = new URL(`${config.issuer}/protocol/openid-connect/logout`);
  url.searchParams.set('client_id', CLIENT_ID);
  url.searchParams.set('post_logout_redirect_uri', `${config.portalUrl}/`);
  return url.toString();
}
