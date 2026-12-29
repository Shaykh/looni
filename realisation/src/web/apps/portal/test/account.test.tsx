import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import axe from 'axe-core';
import { signIn, getSession } from 'next-auth/react';
import type { ReactNode } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import SignInPage from '../app/connexion/page';
import { AccountView } from '../features/account/AccountView';
import { requestAffiliation, updateProfile } from '../features/account/actions';
import { formatCivilDate, formatDay } from '../features/account/format';
import { signOut } from '../features/auth/actions';
import { HeaderAccount } from '../features/auth/HeaderAccount';
import { navigate } from '../features/auth/navigate';
import { profile } from './account-data';

vi.mock('next-auth/react', () => ({ signIn: vi.fn(), getSession: vi.fn() }));
vi.mock('next/navigation', () => ({ usePathname: () => '/a-propos' }));
vi.mock('../features/auth/actions', () => ({ signOut: vi.fn() }));
vi.mock('../features/auth/navigate', () => ({ navigate: vi.fn() }));
vi.mock('../features/account/actions', () => ({
  updateProfile: vi.fn(),
  requestAffiliation: vi.fn(),
}));

const institutions = [{ id: '0198a000-0000-7000-8000-000000000001', name: 'Université A' }];
const show = (node: ReactNode) => render(<MantineProvider>{node}</MantineProvider>);
const view = (value = profile) => show(<AccountView profile={value} institutions={institutions} />);

// Le contraste n'est pas mesurable sous jsdom (D11).
async function violations(container: Element) {
  const result = await axe.run(container, {
    rules: { 'color-contrast': { enabled: false }, region: { enabled: false } },
  });
  return result.violations.map((violation) => violation.id);
}

const form = (name: string) => within(screen.getByRole('form', { name }));
function fillAffiliation() {
  const fields = form('Demander une affiliation');
  fireEvent.change(fields.getByRole('combobox', { name: /Établissement/ }), {
    target: { value: institutions[0]!.id },
  });
  fireEvent.change(fields.getByRole('combobox', { name: /Statut/ }), {
    target: { value: 'student' },
  });
  fireEvent.change(fields.getByRole('textbox', { name: /Commentaire/ }), {
    target: { value: 'Inscrit en master' },
  });
  fireEvent.click(fields.getByRole('button', { name: 'Envoyer la demande' }));
}

beforeEach(() => vi.clearAllMocks());

describe('dates', () => {
  it('formats a civil date without time zone shift', () => {
    expect(formatCivilDate('2027-10-31')).toBe('31/10/2027');
    expect(formatDay('2026-12-01T23:30:00Z')).toBe('01/12/2026');
  });
});

describe('my account', () => {
  it('US013_Portal_shows_roles_affiliations_and_requests', async () => {
    const { container } = view();

    for (const text of [
      'Utilisateur authentifié',
      'Responsable de validation documentaire',
      'Portée : UFR Sciences',
      'Portée : Toute la plateforme',
      'Jusqu’au 31/10/2027',
      'Refusée',
      'Motif : Justificatif manquant',
    ]) {
      expect(screen.getByText(text)).toBeDefined();
    }
    expect(screen.getByText(/notifications obligatoires .* ne peuvent pas/)).toBeDefined();
    expect(screen.getAllByRole('checkbox')).toHaveLength(1);
    expect(await violations(container)).toEqual([]);
  });

  it('proposes to request an affiliation when there is none', async () => {
    const { container } = view({ ...profile, affiliations: [], affiliationRequests: [] });

    expect(screen.getByText(/Vous n’avez aucune affiliation/)).toBeDefined();
    expect(await violations(container)).toEqual([]);
  });

  it('US009_offers_the_optional_totp_enrolment', () => {
    view();

    fireEvent.click(screen.getByRole('button', { name: 'Activer la double authentification' }));

    expect(signIn).toHaveBeenCalledWith(
      'keycloak',
      { callbackUrl: '/mon-compte' },
      { kc_action: 'CONFIGURE_TOTP' },
    );
  });

  it('announces missing fields and focuses the first one', async () => {
    const { container } = view();

    fireEvent.click(screen.getByRole('button', { name: 'Envoyer la demande' }));

    await screen.findByText('Choisissez un établissement.');
    const select = form('Demander une affiliation').getByRole('combobox', {
      name: /Établissement/,
    });
    expect(select.getAttribute('aria-invalid')).toBe('true');
    expect(select.getAttribute('aria-describedby')).toBeTruthy();
    expect(document.activeElement).toBe(select);
    expect(requestAffiliation).not.toHaveBeenCalled();
    expect(await violations(container)).toEqual([]);
  });

  it('puts server errors on the fields and keeps the input', async () => {
    vi.mocked(requestAffiliation).mockResolvedValue({
      ok: false,
      code: 'validation.failed',
      fields: ['institutionId'],
    });
    const { container } = view();

    fillAffiliation();

    await screen.findByText('Cet établissement est inconnu ou n’est plus actif.');
    expect(screen.getByRole('alert').textContent).toContain('Certaines données saisies');
    expect(screen.getByDisplayValue('Inscrit en master')).toBeDefined();
    expect(await violations(container)).toEqual([]);
  });

  it.each([
    ['network', 'Le service est injoignable'],
    ['affiliation.request-pending', 'Vous avez déjà une demande en attente'],
  ])('explains %s and keeps the input', async (code, text) => {
    vi.mocked(requestAffiliation).mockResolvedValue({ ok: false, code });
    view();

    fillAffiliation();

    await waitFor(() => expect(screen.getByRole('alert').textContent).toContain(text));
    expect(screen.getByDisplayValue('Inscrit en master')).toBeDefined();
  });

  it('keeps the input when the portal itself cannot be reached', async () => {
    vi.mocked(updateProfile).mockRejectedValue(new TypeError('offline'));
    view();

    fireEvent.change(screen.getByRole('textbox', { name: /Nom affiché/ }), {
      target: { value: 'Awa Nouveau' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await waitFor(() =>
      expect(screen.getByRole('alert').textContent).toContain('Le service est injoignable'),
    );
    expect(screen.getByDisplayValue('Awa Nouveau')).toBeDefined();
  });

  it('confirms a sent request and clears the form', async () => {
    vi.mocked(requestAffiliation).mockResolvedValue({ ok: true });
    view();

    fillAffiliation();

    await screen.findByText('Votre demande est enregistrée.');
    expect(screen.queryByDisplayValue('Inscrit en master')).toBeNull();
  });
});

describe('sign in', () => {
  it('US008_registration_starts_from_the_portal_and_returns_to_the_requested_page', async () => {
    vi.stubEnv('NEXTAUTH_URL', 'http://localhost:3000');
    const { container } = show(
      await SignInPage({
        searchParams: Promise.resolve({ callbackUrl: 'http://localhost:3000/mon-compte' }),
      }),
    );

    fireEvent.click(screen.getByRole('button', { name: 'Créer un compte' }));

    expect(signIn).toHaveBeenCalledWith(
      'keycloak',
      { callbackUrl: '/mon-compte' },
      { prompt: 'create' },
    );
    expect(await violations(container)).toEqual([]);
    vi.unstubAllEnvs();
  });

  it('never keeps an external callbackUrl', async () => {
    show(
      await SignInPage({
        searchParams: Promise.resolve({
          callbackUrl: 'https://evil.example/x',
          error: 'OAuthCallback',
        }),
      }),
    );

    fireEvent.click(screen.getByRole('button', { name: 'Se connecter' }));

    expect(signIn).toHaveBeenCalledWith('keycloak', { callbackUrl: '/mon-compte' });
    expect(screen.getByRole('alert').textContent).toContain('La connexion n’a pas abouti');
  });

  it('leaves through a full page load after signing out', async () => {
    vi.mocked(getSession).mockResolvedValue({ user: { name: 'Awa' }, expires: '' });
    vi.mocked(signOut).mockResolvedValue('/');
    show(<HeaderAccount />);

    fireEvent.click(await screen.findByRole('button', { name: 'Se déconnecter' }));

    await waitFor(() => expect(navigate).toHaveBeenCalledWith('/'));
  });

  it.each([
    [null, ['Se connecter', 'Créer un compte']],
    [{ user: { name: 'Awa' }, expires: '' }, ['Se déconnecter']],
  ])('shows the header actions (%#)', async (session, buttons) => {
    vi.mocked(getSession).mockResolvedValue(session);
    const { container } = show(<HeaderAccount />);

    for (const name of buttons) {
      expect(await screen.findByRole('button', { name })).toBeDefined();
    }
    expect(await violations(container)).toEqual([]);
  });
});
