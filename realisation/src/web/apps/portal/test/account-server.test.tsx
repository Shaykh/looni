// @vitest-environment node
import { MantineProvider } from '@mantine/core';
import { renderToStaticMarkup } from 'react-dom/server';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { revalidatePath } from 'next/cache';
import MyAccountPage from '../app/mon-compte/page';
import { requestAffiliation, updateProfile } from '../features/account/actions';
import { readSession } from '../features/auth/session';
import { session, stubEnv } from './session-env';
import { profile } from './account-data';

vi.mock('../features/auth/session', () => ({ readSession: vi.fn() }));
vi.mock('next/cache', () => ({ revalidatePath: vi.fn() }));

const requests: Request[] = [];
let answer: (request: Request) => Response | Promise<Response>;

beforeEach(() => {
  stubEnv();
  requests.length = 0;
  vi.mocked(readSession).mockResolvedValue(session(300));
  vi.stubGlobal('fetch', async (input: Request | string, init?: RequestInit) => {
    const request = new Request(input, init);
    requests.push(request.clone());
    return answer(request);
  });
});
afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const problem = (status: number, code: string, errors?: Record<string, string[]>) =>
  new Response(JSON.stringify({ title: 't', status, code, errors }), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });

const affiliation = {
  institutionId: '0198a000-0000-7000-8000-000000000001',
  status: 'student',
  studentNumber: 'NUM-SECRET-42',
  comment: '',
};

describe('account page (server)', () => {
  const render = async () =>
    renderToStaticMarkup(<MantineProvider>{await MyAccountPage()}</MantineProvider>);

  it('US013_Portal_account_page_never_carries_a_token', async () => {
    answer = (request) =>
      request.url.includes('organizations') ? Response.json([]) : Response.json(profile);
    const tree = await MyAccountPage();

    // Elements et props tels qu'ils partiraient dans le flux RSC.
    expect(JSON.stringify(tree)).not.toContain('SENTINEL');
    expect(await render()).not.toContain('SENTINEL');
    const me = requests.find((request) => request.url.endsWith('/api/public/v1/me'))!;
    expect(me.headers.get('Authorization')).toBe('Bearer SENTINEL-ACCESS');
    const organizations = requests.find((request) => request.url.includes('organizations'))!;
    expect(organizations.url).toContain('rootsOnly=true');
    expect(organizations.headers.get('Authorization')).toBeNull();
  });

  it('offers to sign in without a session and calls nothing', async () => {
    vi.mocked(readSession).mockResolvedValue(null);

    const html = await render();

    expect(html).toContain('Connectez-vous pour consulter votre compte.');
    expect(requests).toEqual([]);
  });

  it.each([
    [() => problem(401, 'auth.required'), 'Votre session a expiré'],
    [() => problem(503, 'identity.unavailable'), 'momentanément indisponible'],
    [() => Promise.reject(new TypeError('down')), 'Le service est injoignable'],
  ])('explains a failing API (%#)', async (failure, text) => {
    answer = failure;

    expect(await render()).toContain(text);
  });

  it('does not call the API with an expired access token when Keycloak is down', async () => {
    vi.mocked(readSession).mockResolvedValue(session(-10));
    answer = () => new Response('', { status: 503 });

    expect(await render()).toContain('momentanément indisponible');
    expect(requests).toEqual([]);
  });
});

describe('account actions', () => {
  it('sends the profile and only the optional e-mail preference', async () => {
    answer = () => Response.json(profile);

    await expect(updateProfile({ displayName: ' Awa ', email: false })).resolves.toEqual({
      ok: true,
    });

    expect(requests[0]!.method).toBe('PATCH');
    await expect(requests[0]!.json()).resolves.toEqual({
      displayName: 'Awa',
      notificationPreferences: { email: false },
    });
    expect(revalidatePath).toHaveBeenCalledWith('/mon-compte');
  });

  it('keeps the student number out of the URL, the result and the logs', async () => {
    const logs = ['log', 'warn', 'error'].map((level) =>
      vi.spyOn(console, level as 'log').mockImplementation(() => {}),
    );
    answer = () => problem(422, 'validation.failed', { StudentNumber: ['NUM-SECRET-42'] });

    const result = await requestAffiliation(affiliation);

    expect(result).toEqual({ ok: false, code: 'validation.failed', fields: ['studentNumber'] });
    expect(requests[0]!.url).not.toContain('NUM-SECRET-42');
    expect(logs.flatMap((log) => log.mock.calls)).toEqual([]);
  });

  it('bounds every call to the API to 10 seconds', async () => {
    const limit = new AbortController().signal;
    const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limit);
    const sent: unknown[] = [];
    vi.stubGlobal('fetch', async (_: Request, init?: RequestInit) => {
      sent.push(init?.signal);
      return Response.json(profile);
    });

    await updateProfile({ displayName: 'Awa', email: true });

    expect(timeout).toHaveBeenCalledWith(10_000);
    expect(sent).toEqual([limit]);
  });

  it.each([
    [() => problem(409, 'affiliation.request-pending'), 'affiliation.request-pending'],
    [() => problem(412, 'concurrency.stale'), 'concurrency.stale'],
    [() => problem(503, 'identity.unavailable'), 'identity.unavailable'],
    [() => problem(401, 'auth.required'), 'auth.required'],
    [() => new Response('', { status: 502 }), 'server.error'],
    [() => Promise.reject(new TypeError('down')), 'network'],
  ])('reports a stable code (%#)', async (failure, code) => {
    answer = failure;

    await expect(requestAffiliation(affiliation)).resolves.toMatchObject({ ok: false, code });
  });

  it.each([
    [400, 'auth.required'],
    [503, 'identity.unavailable'],
  ])('with an expired token and a refresh answered %i, reports %s', async (status, code) => {
    vi.mocked(readSession).mockResolvedValue(session(-10));
    answer = () => Response.json({ error: 'x' }, { status });

    await expect(requestAffiliation(affiliation)).resolves.toEqual({ ok: false, code });
    expect(requests.map((request) => new URL(request.url).host)).toEqual(['keycloak:8080']);
  });

  it('refuses invalid input and a missing session without calling the API', async () => {
    await expect(requestAffiliation({ ...affiliation, status: 'admin' })).resolves.toMatchObject({
      code: 'validation.failed',
      fields: ['status'],
    });
    vi.mocked(readSession).mockResolvedValue(null);
    await expect(requestAffiliation(affiliation)).resolves.toEqual({
      ok: false,
      code: 'auth.required',
    });
    expect(requests).toEqual([]);
  });
});
