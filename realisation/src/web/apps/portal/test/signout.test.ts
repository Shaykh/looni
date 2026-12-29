// @vitest-environment node
import { cookies } from 'next/headers';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { signOut } from '../features/auth/actions';
import { readSession } from '../features/auth/session';
import { env, session, stubEnv } from './session-env';

vi.mock('next/headers', () => ({ cookies: vi.fn() }));
vi.mock('../features/auth/session', () => ({ readSession: vi.fn() }));

const set = vi.fn();
const fetch = vi.fn<(url: string, init: RequestInit) => Promise<Response>>();
const confirmation =
  'http://kc.example/realms/pnmt/protocol/openid-connect/logout?client_id=pnmt-portal' +
  '&post_logout_redirect_uri=http%3A%2F%2Flocalhost%3A3000%2F';

beforeEach(() => {
  stubEnv();
  vi.clearAllMocks();
  vi.stubGlobal('fetch', fetch);
  vi.mocked(readSession).mockResolvedValue(session(300));
  vi.mocked(cookies).mockResolvedValue({
    getAll: () => [
      { name: 'next-auth.session-token.0' },
      { name: 'next-auth.session-token.1' },
      { name: 'other' },
    ],
    set,
  } as never);
});
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

const cleared = () => {
  expect(set.mock.calls.map(([name, value]) => [name, value])).toEqual([
    ['next-auth.session-token.0', ''],
    ['next-auth.session-token.1', ''],
  ]);
};

describe('sign out', () => {
  it('US009_sign_out_closes_the_keycloak_session_without_any_token_in_a_url', async () => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }));

    await expect(signOut()).resolves.toBe('/');

    const [url, init] = fetch.mock.calls[0]!;
    expect(url).toBe(`${env.PNMT_KEYCLOAK_INTERNAL_URL}/protocol/openid-connect/logout`);
    expect(init.method).toBe('POST');
    expect(Object.fromEntries(init.body as URLSearchParams)).toEqual({
      client_id: 'pnmt-portal',
      client_secret: env.PNMT_PORTAL_CLIENT_SECRET,
      refresh_token: 'SENTINEL-REFRESH',
    });
    cleared();
  });

  it('treats an already closed session (400) as signed out', async () => {
    fetch.mockResolvedValue(Response.json({ error: 'invalid_grant' }, { status: 400 }));

    await expect(signOut()).resolves.toBe('/');
    cleared();
  });

  it.each([
    ['5xx', () => Promise.resolve(new Response('', { status: 503 }))],
    ['network', () => Promise.reject(new TypeError('down'))],
  ])('asks Keycloak to confirm after a %s failure, without any token', async (_, failure) => {
    fetch.mockImplementation(failure);

    const location = await signOut();

    expect(location).toBe(confirmation);
    expect(location).not.toContain('SENTINEL');
    expect(location).not.toContain('id_token_hint');
    cleared();
  });

  it('goes home without calling Keycloak when there is no session', async () => {
    vi.mocked(readSession).mockResolvedValue(null);

    await expect(signOut()).resolves.toBe('/');
    expect(fetch).not.toHaveBeenCalled();
    cleared();
  });
});
