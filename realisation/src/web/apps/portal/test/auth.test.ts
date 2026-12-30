// @vitest-environment node
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  buildAuthOptions,
  readAuthConfig,
  refreshSession,
  sessionCookieChunks,
  sessionCookieOptions,
} from '../auth';
import { env, session, stubEnv } from './session-env';

beforeEach(stubEnv);
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const options = () => buildAuthOptions(readAuthConfig());
const tokenResponse = (body: object, status = 200) => Response.json(body, { status });

describe('configuration', () => {
  it('names the missing variables without showing any value', () => {
    vi.stubEnv('PNMT_PORTAL_CLIENT_SECRET', '');
    vi.stubEnv('PNMT_KEYCLOAK_ISSUER', '');

    expect(readAuthConfig).toThrow(
      'Portal configuration: missing environment variable(s): PNMT_KEYCLOAK_ISSUER, PNMT_PORTAL_CLIENT_SECRET',
    );
    expect(readAuthConfig).not.toThrow(env.NEXTAUTH_SECRET);
  });

  it('uses PKCE and state, the public issuer for the browser and the internal one for the server', () => {
    const provider = options().providers[0] as unknown as { options: Record<string, unknown> };

    expect(provider.options.checks).toEqual(['pkce', 'state']);
    expect(provider.options.authorization).toMatchObject({
      url: `${env.PNMT_KEYCLOAK_ISSUER}/protocol/openid-connect/auth`,
    });
    expect(provider.options.token).toBe(
      `${env.PNMT_KEYCLOAK_INTERNAL_URL}/protocol/openid-connect/token`,
    );
  });

  it('marks the cookie HttpOnly, SameSite=Lax and Secure over HTTPS', () => {
    expect(sessionCookieOptions()).toMatchObject({
      httpOnly: true,
      sameSite: 'lax',
      secure: false,
    });
    vi.stubEnv('NEXTAUTH_URL', 'https://portal.example');
    expect(sessionCookieOptions()).toMatchObject({ secure: true });
  });
});

describe('session callbacks', () => {
  it('US009_session_endpoint_never_exposes_a_token', async () => {
    const callbacks = options().callbacks!;
    const token = await callbacks.jwt!({
      token: { sub: 'u1', name: 'Awa Test', email: 'awa@example.org' },
      account: {
        provider: 'keycloak',
        type: 'oauth',
        providerAccountId: 'u1',
        access_token: 'SENTINEL-ACCESS',
        refresh_token: 'SENTINEL-REFRESH',
        id_token: 'SENTINEL-ID',
        expires_at: 123,
      },
    } as never);
    expect(token).toMatchObject({ accessToken: 'SENTINEL-ACCESS', accessTokenExpires: 123 });
    expect(JSON.stringify(token)).not.toContain('SENTINEL-ID');

    const exposed = await callbacks.session!({
      session: { user: { name: 'x' }, expires: 'later' },
      token,
    } as never);

    expect(exposed).toEqual({ user: { name: 'Awa Test' }, expires: 'later' });
    expect(JSON.stringify(exposed)).not.toContain('SENTINEL');
  });

  it('logs the error code only', () => {
    const log = vi.spyOn(console, 'error').mockImplementation(() => {});
    const logger = options().logger!;

    logger.error!('OAUTH_CALLBACK_ERROR', new Error('SENTINEL-ACCESS'));
    logger.error!('SENTINEL from the browser', {} as never);

    expect(log.mock.calls).toEqual([['auth: OAUTH_CALLBACK_ERROR'], ['auth: UNKNOWN']]);
  });
});

describe('refresh', () => {
  it('rotates the tokens on the internal endpoint, once for simultaneous requests', async () => {
    const fetch = vi.fn(async () =>
      tokenResponse({ access_token: 'a2', refresh_token: 'r2', id_token: 'i2', expires_in: 300 }),
    );
    vi.stubGlobal('fetch', fetch);
    const config = readAuthConfig();

    const [first, second] = await Promise.all([
      refreshSession(session(0), config),
      refreshSession(session(0), config),
    ]);

    expect(fetch).toHaveBeenCalledTimes(1);
    expect(first).toEqual(second);
    expect(first).toMatchObject({
      kind: 'refreshed',
      token: { accessToken: 'a2', refreshToken: 'r2' },
    });
    expect((fetch.mock.calls[0] as unknown[])[0]).toBe(
      `${env.PNMT_KEYCLOAK_INTERNAL_URL}/protocol/openid-connect/token`,
    );
  });

  it.each([
    [400, 'rejected'],
    [401, 'rejected'],
    [500, 'unavailable'],
  ])('answers %i with %s', async (status, kind) => {
    vi.stubGlobal('fetch', async () => tokenResponse({ error: 'x' }, status));

    await expect(refreshSession(session(0), readAuthConfig())).resolves.toEqual({ kind });
  });

  it('keeps the session when Keycloak cannot be reached', async () => {
    vi.stubGlobal('fetch', async () => Promise.reject(new TypeError('network')));

    await expect(refreshSession(session(0), readAuthConfig())).resolves.toEqual({
      kind: 'unavailable',
    });
  });
});

describe('cookie', () => {
  it('splits a large session into chunks', async () => {
    const chunks = await sessionCookieChunks(
      { ...session(300), accessToken: 'x'.repeat(6000) },
      readAuthConfig(),
    );

    expect(chunks.length).toBeGreaterThan(1);
    expect(chunks.every((chunk) => chunk.value.length <= 3933)).toBe(true);
    expect(chunks[1]!.name).toBe('next-auth.session-token.1');
  });
});
