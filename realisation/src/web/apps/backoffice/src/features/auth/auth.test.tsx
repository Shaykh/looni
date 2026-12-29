import { screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it } from 'vitest';
import {
  click,
  expectNoAxeViolation,
  fakeApi,
  fakeManager,
  me,
  nationalMe,
  problem,
  renderApp,
} from '../../test/harness';
import { safeReturnTo } from './returnTo';

const callback = '/auth/callback?code=c&state=s';
const meOk = () => fakeApi({ 'GET /me': { body: nationalMe } });

beforeEach(() => window.sessionStorage.clear());

describe('connexion', () => {
  it('redirects to Keycloak, keeping the requested page', async () => {
    const api = meOk();
    const manager = fakeManager({ signedIn: false });

    renderApp('/utilisateurs/nouveau', api, manager);

    await waitFor(() => expect(manager.signinRedirect).toHaveBeenCalledTimes(1));
    expect(manager.signinRedirect.mock.calls[0]?.[0]).toEqual({
      state: { returnTo: '/utilisateurs/nouveau', elevated: false },
    });
    expect(api.calls).toHaveLength(0);
  });

  it('asks for the second factor before any screen when a sensitive role has not got it', async () => {
    const manager = fakeManager({
      acr: '1',
      state: { returnTo: '/referentiel', elevated: false },
    });

    renderApp(callback, meOk(), manager);

    await waitFor(() => expect(manager.signinRedirect).toHaveBeenCalledTimes(1));
    expect(manager.signinRedirect.mock.calls[0]?.[0]).toEqual({
      acr_values: 'mfa',
      state: { returnTo: '/referentiel', elevated: true },
    });
    expect(screen.queryByRole('navigation')).toBeNull();
  });

  it('stops on an error screen when the elevation did not give mfa (no loop)', async () => {
    const manager = fakeManager({ acr: '1', state: { returnTo: '/', elevated: true } });

    renderApp(callback, meOk(), manager);

    expect((await screen.findByRole('alert')).textContent).toContain('deux facteurs');
    expect(manager.signinRedirect).not.toHaveBeenCalled();
    await expectNoAxeViolation();
  });

  it('stops on an error screen when Keycloak refuses, and only retries on demand', async () => {
    const manager = fakeManager({ callbackError: true, signedIn: false });

    renderApp('/auth/callback?error=access_denied&state=s', meOk(), manager);

    expect((await screen.findByRole('alert')).textContent).toContain('n’a pas abouti');
    expect(manager.signinRedirect).not.toHaveBeenCalled();
    click('Se reconnecter');
    expect(manager.signinRedirect).toHaveBeenCalledTimes(1);
  });

  it.each([
    [401, 'auth.required', 'refuse votre session'],
    [500, 'server.error', 'erreur interne'],
  ])('does not redirect again when /me answers %i', async (status, code, text) => {
    const manager = fakeManager();

    renderApp('/', fakeApi({ 'GET /me': problem(status, code) }), manager);

    expect((await screen.findByRole('alert')).textContent).toContain(text);
    expect(manager.signinRedirect).not.toHaveBeenCalled();
  });

  it('tells an account without back-office role, and lets it sign out of Keycloak', async () => {
    const manager = fakeManager({ acr: '1' });

    renderApp('/', fakeApi({ 'GET /me': { body: me('depositor') } }), manager);

    await screen.findByRole('heading', { name: 'Accès non autorisé' });
    expect(manager.signinRedirect).not.toHaveBeenCalled();
    await expectNoAxeViolation();
    click('Se déconnecter');
    await waitFor(() => expect(manager.signoutRedirect).toHaveBeenCalled());
  });

  it('returns to the requested page after sign-in, and shows the menu of the role', async () => {
    const manager = fakeManager({ state: { returnTo: '/inconnue', elevated: false } });

    renderApp(callback, fakeApi({ 'GET /me': { body: me('validator') } }), manager);

    await screen.findByRole('heading', { name: 'Page introuvable' });
    expect(window.location.pathname).toBe('/inconnue');
    expect(screen.queryByRole('link', { name: 'Utilisateurs' })).toBeNull();
    expect(screen.getByRole('link', { name: 'Référentiel' })).toBeDefined();
  });

  it('sends the access token to the API', async () => {
    const api = meOk();

    renderApp('/', api);

    await screen.findByRole('navigation', { name: 'Menu principal' });
    expect(api.calls[0]?.headers.get('Authorization')).toMatch(/^Bearer e30\./);
  });

  it('signs in again after a 401, only once per minute', async () => {
    const api = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /disciplines': problem(401, 'auth.required'),
    });
    const manager = fakeManager();

    renderApp('/referentiel/disciplines', api, manager);

    await waitFor(() => expect(manager.signinRedirect).toHaveBeenCalledTimes(1));
    expect(manager.signinRedirect.mock.calls[0]?.[0]).toEqual({
      state: { returnTo: '/referentiel/disciplines', elevated: false },
    });
  });

  it('shows an error instead of looping when the 401 persists', async () => {
    window.sessionStorage.setItem('pnmt.reauthAt', String(Date.now()));
    const api = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /disciplines': problem(401, 'auth.required'),
    });
    const manager = fakeManager();

    renderApp('/referentiel/disciplines', api, manager);

    await screen.findByRole('heading', { name: 'Connexion impossible' });
    expect(manager.signinRedirect).not.toHaveBeenCalled();
  });
});

describe('second facteur et droits en cours de session', () => {
  const api = () =>
    fakeApi({
      'GET /me': { body: nationalMe },
      'GET /disciplines': problem(403, 'auth.mfa-required'),
    });

  it('elevates when the API asks for the second factor and the token has lost it', async () => {
    const manager = fakeManager();
    const base = api();
    const fetch: typeof base.fetch = async (request) => {
      if (request.url.includes('/disciplines')) {
        const user = await fakeManager({ acr: '1' }).getUser();
        manager.getUser.mockResolvedValue(user);
      }
      return base.fetch(request);
    };

    renderApp('/referentiel/disciplines', { ...base, fetch }, manager);

    await waitFor(() => expect(manager.signinRedirect).toHaveBeenCalledTimes(1));
    expect(manager.signinRedirect.mock.calls[0]?.[0]).toMatchObject({ acr_values: 'mfa' });
  });

  it('only reports the refusal when the token already carries mfa', async () => {
    const manager = fakeManager();

    renderApp('/referentiel/disciplines', api(), manager);

    expect((await screen.findByRole('alert')).textContent).toContain('deux facteurs');
    expect(manager.signinRedirect).not.toHaveBeenCalled();
  });

  it.each(['/utilisateurs', '/utilisateurs/nouveau', '/utilisateurs/x', '/demandes-affiliation'])(
    'closes %s to a role without administration, even by direct address',
    async (path) => {
      const fake = fakeApi({ 'GET /me': { body: me('validator') } });

      renderApp(path, fake);

      await screen.findByRole('heading', { name: 'Écran non autorisé' });
      expect(fake.calls.map((call) => call.path)).toEqual(['/me']);
    },
  );
});

describe('démarrage', () => {
  it('shows an error, not an endless loading, when the sign-in fails unexpectedly', async () => {
    const manager = fakeManager();
    manager.getUser.mockRejectedValue(new Error('unexpected'));

    renderApp('/', meOk(), manager);

    await screen.findByRole('heading', { name: 'Connexion impossible' });
  });
});

describe('safeReturnTo', () => {
  const base = 'https://bo.test';

  it('keeps an internal address', () => {
    expect(safeReturnTo('/demandes-affiliation?x=1', base)).toBe('/demandes-affiliation?x=1');
  });

  it.each([
    'https://evil.test/',
    '//evil.test/',
    '/\\evil.test',
    '/\t/evil.test',
    '/.//evil.test',
    'javascript:alert(1)',
    '/auth/callback?code=1',
    '//[',
    undefined,
  ])('refuses %s', (value) => {
    expect(safeReturnTo(value, base)).toBe('/');
  });
});
