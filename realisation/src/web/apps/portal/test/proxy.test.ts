// @vitest-environment node
import { NextRequest } from 'next/server';
import { getToken } from 'next-auth/jwt';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { readAuthConfig, sessionCookieChunks } from '../auth';
import { proxy } from '../proxy';
import { env, session, stubEnv } from './session-env';

beforeEach(stubEnv);
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

async function request(expiresIn: number, extra: Record<string, string> = {}) {
  const chunks = await sessionCookieChunks(session(expiresIn), readAuthConfig());
  return new NextRequest('http://localhost:3000/mon-compte', {
    method: 'next-action' in extra ? 'POST' : 'GET',
    headers: { ...extra, cookie: chunks.map(({ name, value }) => `${name}=${value}`).join('; ') },
  });
}

describe('proxy', () => {
  it('leaves a fresh session untouched', async () => {
    const fetch = vi.fn();
    vi.stubGlobal('fetch', fetch);

    const response = await proxy(await request(300));

    expect(fetch).not.toHaveBeenCalled();
    expect(response.cookies.getAll()).toEqual([]);
  });

  it('writes the refreshed session for the browser and for the rendering', async () => {
    vi.stubGlobal('fetch', async () =>
      Response.json({ access_token: 'new-access', refresh_token: 'r2', expires_in: 300 }),
    );
    const incoming = await request(10);

    const response = await proxy(incoming);

    const written = response.cookies.get('next-auth.session-token')!;
    expect(written).toMatchObject({ httpOnly: true, sameSite: 'lax' });
    const read = await getToken({ req: incoming, secret: env.NEXTAUTH_SECRET });
    expect(read?.accessToken).toBe('new-access');
    expect(written.value).not.toContain('new-access');
  });

  it('US009_refused_refresh_signs_the_user_out_without_redirect', async () => {
    vi.stubGlobal('fetch', async () => Response.json({ error: 'invalid_grant' }, { status: 400 }));
    const incoming = await request(10);

    const response = await proxy(incoming);

    expect(response.status).toBe(200);
    expect(response.headers.get('location')).toBeNull();
    expect(response.cookies.get('next-auth.session-token')).toMatchObject({
      value: '',
      maxAge: 0,
    });
    expect(incoming.cookies.getAll()).toEqual([]);
  });

  it('US013_refused_refresh_during_a_form_submission_leaves_the_page_in_place', async () => {
    vi.stubGlobal('fetch', async () => Response.json({ error: 'invalid_grant' }, { status: 400 }));
    const incoming = await request(-10, { 'next-action': 'abc' });

    const response = await proxy(incoming);

    // Ni Set-Cookie (la page serait re-rendue) ni cookie retiré (la déconnexion doit les effacer).
    expect(response.cookies.getAll()).toEqual([]);
    expect(incoming.cookies.getAll()).not.toEqual([]);
  });

  it('writes the refreshed session during a form submission too', async () => {
    vi.stubGlobal('fetch', async () =>
      Response.json({ access_token: 'new-access', refresh_token: 'r2', expires_in: 300 }),
    );
    const incoming = await request(-10, { 'next-action': 'abc' });

    const response = await proxy(incoming);

    expect(response.cookies.get('next-auth.session-token')?.value).toBeTruthy();
    const read = await getToken({ req: incoming, secret: env.NEXTAUTH_SECRET });
    expect(read?.accessToken).toBe('new-access');
  });

  it('keeps the session when Keycloak is down', async () => {
    vi.stubGlobal('fetch', async () => new Response('', { status: 503 }));

    const response = await proxy(await request(10));

    expect(response.cookies.getAll()).toEqual([]);
  });

  it('removes an unreadable session cookie', async () => {
    const response = await proxy(
      new NextRequest('http://localhost:3000/mon-compte', {
        headers: { cookie: 'next-auth.session-token=garbage' },
      }),
    );

    expect(response.cookies.get('next-auth.session-token')).toMatchObject({ maxAge: 0 });
  });
});
