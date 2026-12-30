import { User, type INavigator } from 'oidc-client-ts';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createAuthService, createUserManager } from './authService';

const authority = 'https://id.test/realms/pnmt';
const endSession = `${authority}/logout`;

/** UserManager réel : seuls le réseau et la navigation sont simulés. */
async function signedIn(closeStatus: number | 'network' | 'silent') {
  const posts: { url: string; method?: string; body: string }[] = [];
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input instanceof Request ? input.url : input);
    if (url.endsWith('/.well-known/openid-configuration')) {
      return Response.json({ issuer: authority, end_session_endpoint: endSession });
    }
    posts.push({ url, method: init?.method, body: String(init?.body) });
    if (closeStatus === 'silent') {
      // Keycloak muet : seule l'annulation met fin à la requête.
      return new Promise<Response>((_, reject) => {
        init?.signal?.addEventListener('abort', () => reject(new Error('aborted')));
      });
    }
    if (closeStatus === 'network') {
      throw new TypeError('network');
    }
    return new Response(null, { status: closeStatus });
  });
  const visited: string[] = [];
  const navigator: INavigator = {
    prepare: async () => ({
      navigate: async ({ url }) => {
        visited.push(url);
        return { url };
      },
      close: () => {},
    }),
    callback: async () => {},
  };
  const manager = createUserManager(
    { apiBaseUrl: 'https://api.test', oidcAuthority: authority, oidcClientId: 'pnmt-backoffice' },
    navigator,
  );
  await manager.storeUser(
    new User({
      id_token: 'id-token-with-name',
      access_token: 'access',
      refresh_token: 'refresh',
      token_type: 'Bearer',
      profile: { sub: 's', iss: authority, aud: 'pnmt-backoffice', exp: 0, iat: 0 },
    }),
  );
  return { manager, posts, visited };
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('déconnexion', () => {
  it('gives up after 5 s when Keycloak never answers', async () => {
    const real = AbortSignal.timeout.bind(AbortSignal);
    const timeout = vi.spyOn(AbortSignal, 'timeout').mockImplementation(() => real(20));
    const { manager, visited } = await signedIn('silent');

    await createAuthService(manager).logout();

    expect(timeout).toHaveBeenCalledWith(5_000);
    expect(visited).toHaveLength(1);
    expect(await manager.getUser()).toBeNull();
  });

  it.each([204, 500, 'network' as const])(
    'closes the session by POST and puts no token in the address (answer: %s)',
    async (status) => {
      const { manager, posts, visited } = await signedIn(status);

      await createAuthService(manager).logout();

      expect(posts).toHaveLength(1);
      expect(posts[0]?.url).toBe(endSession);
      expect(posts[0]?.method).toBe('POST');
      expect(posts[0]?.body).toBe('client_id=pnmt-backoffice&refresh_token=refresh');
      const url = new URL(visited[0]!);
      expect([...url.searchParams.keys()].sort()).toEqual([
        'client_id',
        'post_logout_redirect_uri',
      ]);
      expect(url.href).not.toMatch(/id-token-with-name|refresh|access/);
      // Jetons effacés, que la fermeture ait réussi ou non.
      expect(await manager.getUser()).toBeNull();
    },
  );
});
