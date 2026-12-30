import {
  InMemoryWebStorage,
  UserManager,
  WebStorageStateStore,
  type INavigator,
  type SigninRedirectArgs,
  type User,
} from 'oidc-client-ts';
import type { AppConfig } from '../../config';
import { callbackPath, safeReturnTo } from './returnTo';

/** Sous-ensemble de UserManager utilisé ici, simulable dans les tests. */
export interface OidcManager {
  getUser(): Promise<User | null>;
  signinRedirect(args?: SigninRedirectArgs): Promise<void>;
  signinRedirectCallback(url?: string): Promise<User>;
  signinSilent(): Promise<User | null>;
  signoutRedirect(): Promise<void>;
  removeUser(): Promise<void>;
  metadataService: { getEndSessionEndpoint(): Promise<string | undefined> };
  settings: { client_id: string };
}

interface RedirectState {
  returnTo: string;
  elevated: boolean;
}

export type StartResult =
  | { kind: 'authenticated'; returnTo: string; elevated: boolean }
  | { kind: 'redirecting' }
  | { kind: 'error'; reason: 'callback' | 'unreachable' };

export interface AuthService {
  start(): Promise<StartResult>;
  login(returnTo: string, options?: { mfa?: boolean }): Promise<void>;
  logout(): Promise<void>;
  getAccessToken(): Promise<string | undefined>;
  getAcr(): Promise<string | undefined>;
}

export function createUserManager(config: AppConfig, navigator?: INavigator): UserManager {
  const settings = {
    authority: config.oidcAuthority,
    client_id: config.oidcClientId,
    redirect_uri: `${window.location.origin}${callbackPath}`,
    post_logout_redirect_uri: `${window.location.origin}/`,
    scope: 'openid profile email',
    // Jetons en mémoire seulement (Guide B3).
    userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
    // État et vérificateur PKCE : doivent survivre à l'aller-retour, le temps de la redirection.
    stateStore: new WebStorageStateStore({ store: window.sessionStorage }),
    automaticSilentRenew: true,
    monitorSession: false,
  };
  return new UserManager(settings, navigator);
}

function decodeAcr(token: string): string | undefined {
  try {
    const payload = token.split('.')[1] ?? '';
    const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
    const acr = (JSON.parse(json) as { acr?: unknown }).acr;
    return typeof acr === 'string' ? acr : undefined;
  } catch {
    return undefined;
  }
}

export function createAuthService(manager: OidcManager): AuthService {
  async function login(returnTo: string, options?: { mfa?: boolean }) {
    const state: RedirectState = { returnTo, elevated: options?.mfa === true };
    await manager.signinRedirect({ state, ...(options?.mfa ? { acr_values: 'mfa' } : {}) });
  }

  async function currentUser() {
    const user = await manager.getUser();
    if (user?.expired) {
      // En échec, le jeton périmé est envoyé : l'API répond 401 et la connexion est relancée.
      return (await manager.signinSilent().catch(() => null)) ?? user;
    }
    return user;
  }

  /** Ferme la session Keycloak par POST : le jeton de rafraîchissement ne passe dans aucune adresse. */
  async function closeSession() {
    const user = await manager.getUser();
    const url = await manager.metadataService.getEndSessionEndpoint();
    if (user?.refresh_token && url) {
      await fetch(url, {
        method: 'POST',
        // Un Keycloak muet ne doit pas bloquer la déconnexion.
        signal: AbortSignal.timeout(5_000),
        body: new URLSearchParams({
          client_id: manager.settings.client_id,
          refresh_token: user.refresh_token,
        }),
      });
    }
  }

  async function logout() {
    try {
      // En échec, Keycloak demandera confirmation sur sa page de déconnexion.
      await closeSession().catch(() => {});
    } finally {
      // Avant la redirection : la bibliothèque mettrait sinon l'id_token (nom, courriel) dans l'adresse.
      await manager.removeUser();
    }
    await manager.signoutRedirect();
  }

  return {
    login,
    async start() {
      const { pathname, search, hash, href, origin } = window.location;
      if (pathname === callbackPath) {
        try {
          const user = await manager.signinRedirectCallback(href);
          const state = (user.state ?? {}) as Partial<RedirectState>;
          return {
            kind: 'authenticated',
            returnTo: safeReturnTo(state.returnTo, origin),
            elevated: state.elevated === true,
          };
        } catch {
          return { kind: 'error', reason: 'callback' };
        }
      }

      const returnTo = safeReturnTo(pathname + search + hash, origin);
      const user = await manager.getUser();
      if (user && !user.expired) {
        return { kind: 'authenticated', returnTo, elevated: false };
      }
      try {
        await login(returnTo);
        return { kind: 'redirecting' };
      } catch {
        return { kind: 'error', reason: 'unreachable' };
      }
    },
    logout,
    getAccessToken: async () => (await currentUser())?.access_token,
    async getAcr() {
      const user = await currentUser();
      if (!user) {
        return undefined;
      }
      const acr = (user.profile as { acr?: unknown } | undefined)?.acr;
      return decodeAcr(user.access_token) ?? (typeof acr === 'string' ? acr : undefined);
    },
  };
}
