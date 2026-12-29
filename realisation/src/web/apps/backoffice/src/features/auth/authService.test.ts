import { User, type INavigator } from 'oidc-client-ts';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createAuthService, createUserManager } from './authService';

const authority = 'https://id.test/realms/pnmt';
const config = {
  apiBaseUrl: 'https://api.test',
  oidcAuthority: authority,
  oidcClientId: 'pnmt-backoffice',
};
const part = (value: object) => btoa(JSON.stringify(value)).replace(/=+$/, '');
const jwt = `${part({ alg: 'none' })}.${part({ sub: 's', iss: authority, aud: config.oidcClientId, exp: 4_000_000_000 })}.x`;

/** UserManager réel : seuls le réseau et la navigation sont simulés. */
function realManager() {
  const tokenRequests: URLSearchParams[] = [];
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input instanceof Request ? input.url : input);
    if (url.endsWith('/.well-known/openid-configuration')) {
      return Response.json({
        issuer: authority,
        authorization_endpoint: `${authority}/auth`,
        token_endpoint: `${authority}/token`,
      });
    }
    tokenRequests.push(new URLSearchParams(String(init?.body)));
    return Response.json({
      access_token: 'access-secret',
      id_token: jwt,
      refresh_token: 'refresh-secret',
      token_type: 'Bearer',
      expires_in: 300,
    });
  });
  const visited: URL[] = [];
  const navigator: INavigator = {
    prepare: async () => ({
      navigate: async ({ url }) => {
        visited.push(new URL(url));
        return { url };
      },
      close: () => {},
    }),
    callback: async () => {},
  };
  return { manager: createUserManager(config, navigator), tokenRequests, visited };
}

const stored = () => JSON.stringify([{ ...window.localStorage }, { ...window.sessionStorage }]);

beforeEach(() => {
  window.localStorage.clear();
  window.sessionStorage.clear();
});
afterEach(() => vi.unstubAllGlobals());

describe('createUserManager', () => {
  it('uses PKCE and keeps the tokens in memory, in neither web storage', async () => {
    const { manager, visited, tokenRequests } = realManager();
    const auth = createAuthService(manager);

    await auth.login('/referentiel');

    const authorize = visited[0]!.searchParams;
    expect(authorize.get('code_challenge_method')).toBe('S256');
    expect(authorize.get('code_challenge')).toBeTruthy();
    // Seul l'état de la redirection survit à l'aller-retour, dans sessionStorage.
    expect(window.sessionStorage.length).toBe(1);
    expect(window.localStorage.length).toBe(0);

    await manager.signinRedirectCallback(
      `http://localhost/auth/callback?code=c&state=${authorize.get('state')}`,
    );

    expect(tokenRequests[0]?.get('code_verifier')).toBeTruthy();
    expect(await auth.getAccessToken()).toBe('access-secret');
    expect(stored()).not.toMatch(/access-secret|refresh-secret|eyJ/);
  });

  it('renews an expired token with the refresh token', async () => {
    const { manager, tokenRequests } = realManager();
    await manager.storeUser(
      new User({
        access_token: 'old',
        refresh_token: 'previous-refresh',
        token_type: 'Bearer',
        expires_at: 1,
        profile: { sub: 's', iss: authority, aud: config.oidcClientId, exp: 1, iat: 0 },
      }),
    );

    expect(await createAuthService(manager).getAccessToken()).toBe('access-secret');

    expect(tokenRequests[0]?.get('grant_type')).toBe('refresh_token');
    expect(tokenRequests[0]?.get('refresh_token')).toBe('previous-refresh');
  });
});
