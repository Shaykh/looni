import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { focusManager } from '@tanstack/react-query';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  click,
  expectNoAxeViolation,
  fakeApi,
  ids,
  institutionMe,
  nationalMe,
  problem,
  renderApp,
  type,
  type Reply,
} from '../test/harness';
import { backgroundRefetch } from '../test/refetch';
import { addYears, today } from '../shared/dates';

afterEach(() => {
  vi.restoreAllMocks();
  focusManager.setFocused(undefined);
});

const uni = {
  id: ids.uni,
  parentId: null,
  institutionId: ids.uni,
  type: 'university',
  name: 'Université A',
  acronym: 'UA',
  active: true,
  validFrom: '2026-01-01',
};
const lab = {
  id: ids.ufr,
  parentId: ids.uni,
  institutionId: ids.uni,
  type: 'laboratory',
  name: 'Laboratoire',
  active: true,
  validFrom: '2026-01-01',
};
const ufrA = { ...lab, id: 'ufr-a', type: 'ufr', name: 'UFR A' };
const team = { ...lab, id: 'team', type: 'research_team', name: 'Équipe' };
const uniB = { ...uni, id: ids.otherUni, institutionId: ids.otherUni, name: 'Université B' };
const ufrB = {
  ...ufrA,
  id: 'ufr-b',
  parentId: ids.otherUni,
  institutionId: ids.otherUni,
  name: 'UFR B',
};
const settings = {
  validationLevels: [{ order: 1, kind: 'validator', unitId: null }],
  defaultAccessPolicy: {
    viewLevel: 'authenticated',
    downloadLevel: 'authenticated',
    recordVisibility: 'public',
  },
  emailDomains: ['ua.test'],
  additionalRequiredFields: [],
};
const account = {
  id: ids.other,
  email: 'agent@exemple.test',
  displayName: 'Agent de test',
  status: 'active',
  roleAssignments: [] as unknown[],
  affiliations: [
    {
      id: ids.affiliation,
      institutionId: ids.uni,
      institutionName: 'Université A',
      status: 'student',
      source: 'manual',
      endDate: '2030-10-31',
    },
  ],
} as Record<string, unknown>;

const userPath = `/users/${ids.other}`;
const settingsPath = `/organizations/${ids.uni}/settings`;
const page = (items: unknown[], url: URL) => {
  const number = Number(url.searchParams.get('page') ?? 1);
  return {
    body: {
      page: number,
      pageSize: 20,
      totalItems: items.length,
      items: items.slice((number - 1) * 20, number * 20),
    },
  };
};
const down = problem(503, 'server.error');
const value = (label: RegExp | string) => (screen.getByLabelText(label) as HTMLInputElement).value;
const dialog = () => screen.getByRole('dialog');
const submit = (name: string) => fireEvent.click(within(dialog()).getByRole('button', { name }));
const warned = () => screen.findByText(/Actualisation impossible/, undefined, { timeout: 3000 });

describe('relecture en échec : la saisie reste (REV-01-048)', () => {
  function api() {
    const state = { down: false };
    const reply = (ok: Reply) => () => (state.down ? down : ok);
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': reply({ body: [uni, lab] }),
      [`GET /organizations/${ids.uni}`]: reply({ body: uni, etag: '"1"' }),
      [`GET ${settingsPath}`]: reply({ body: settings, etag: '"3"' }),
      [`GET ${userPath}`]: reply({ body: account, etag: '"5"' }),
      'GET /disciplines': reply({ body: [{ id: 'd', code: 'D', label: 'Droit', active: true }] }),
      'GET /users': reply({ body: { page: 1, pageSize: 20, totalItems: 1, items: [account] } }),
      [`PATCH /organizations/${ids.uni}`]: problem(412, 'concurrency.stale'),
    });
    return { fake, state };
  }

  it('keeps the unit dialog and the settings form', async () => {
    const { fake, state } = api();
    renderApp(`/referentiel/unites/${ids.uni}`, fake);
    await screen.findByLabelText(/^Domaines de courriel/);
    type(/^Champs obligatoires/, 'matricule');
    click('Modifier');
    type(/^Nom/, 'Saisie en cours');

    state.down = true;
    backgroundRefetch();
    await waitFor(() => expect(screen.getAllByText(/Actualisation impossible/)).toHaveLength(2));

    expect(value(/^Nom/)).toBe('Saisie en cours');
    expect(value(/^Champs obligatoires/)).toBe('matricule');
    await expectNoAxeViolation();
  });

  it('keeps the input when the reload asked after a 412 fails', async () => {
    const { fake, state } = api();
    renderApp(`/referentiel/unites/${ids.uni}`, fake);
    await screen.findByRole('button', { name: 'Modifier' });
    click('Modifier');
    type(/^Nom/, 'Saisie en cours');
    type(/^Motif/, 'Motif');
    submit('Enregistrer');
    await within(dialog()).findByText(/modifiée entre-temps/);

    state.down = true;
    click('Recharger la version actuelle');

    await within(dialog()).findByText(/Le rechargement a échoué/);
    expect(value(/^Nom/)).toBe('Saisie en cours');
  });

  it('keeps the account dialog', async () => {
    const { fake, state } = api();
    renderApp(`/utilisateurs/${ids.other}`, fake);
    await screen.findByRole('button', { name: 'Renommer' });
    click('Renommer');
    type(/^Nom affiché/, 'Saisie en cours');

    state.down = true;
    backgroundRefetch();
    await warned();

    expect(value(/^Nom affiché/)).toBe('Saisie en cours');
  });

  it('keeps the discipline dialog and the lists', async () => {
    const { fake, state } = api();
    renderApp('/referentiel/disciplines', fake);
    await screen.findByText('D — Droit');
    click('Ajouter une discipline');
    type(/^Libellé/, 'Saisie en cours');

    state.down = true;
    backgroundRefetch();
    await warned();

    expect(value(/^Libellé/)).toBe('Saisie en cours');
    expect(screen.getAllByText('D — Droit').length).toBeGreaterThan(0);
  });

  it('keeps a list already shown', async () => {
    const { fake, state } = api();
    renderApp('/utilisateurs', fake);
    await screen.findByRole('link', { name: 'Agent de test' });

    state.down = true;
    backgroundRefetch();
    await warned();

    expect(screen.getByRole('link', { name: 'Agent de test' })).toBeDefined();
  });
});

describe('prestataire sur un compte existant (REV-01-049)', () => {
  it('leads from an account without company to the assigned role', async () => {
    let user: Record<string, unknown> = { ...account, affiliations: [] };
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      [`GET ${userPath}`]: () => ({ body: user, etag: '"5"' }),
      [`PATCH ${userPath}`]: ({ body }) => {
        user = { ...user, ...(body as object) };
        return { body: user };
      },
      [`POST ${userPath}/role-assignments`]: { status: 201, body: { id: 'a' } },
    });
    renderApp(`/utilisateurs/${ids.other}`, fake);
    await screen.findByRole('button', { name: 'Attribuer un rôle' });

    const chooseProvider = async () => {
      click('Attribuer un rôle');
      await screen.findByRole('option', { name: 'Université A' });
      type('Rôle', 'digitization-provider');
      type(/^Portée/, ids.uni);
    };
    // Un compte ordinaire permet déjà au national-admin de saisir l'entreprise.
    expect(screen.getByRole('button', { name: /entreprise/ })).toBeDefined();
    await chooseProvider();
    await expectNoAxeViolation();
    submit('Attribuer un rôle');
    await within(dialog()).findByRole('alert');
    expect(fake.calls.filter((call) => call.method === 'POST')).toHaveLength(0);

    click('Saisir l’entreprise');
    type(/^Entreprise/, 'Scan SA');
    submit('Enregistrer');
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());

    await chooseProvider();
    expect(screen.queryByRole('button', { name: 'Saisir l’entreprise' })).toBeNull();
    click('Saisir la date de fin du compte');
    type(/^Date de fin du compte/, '2031-01-01');
    submit('Enregistrer');
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());

    await chooseProvider();
    submit('Attribuer un rôle');
    await screen.findByText('Rôle attribué.');
    expect(fake.called('POST', `${userPath}/role-assignments`)[0]?.body).toEqual({
      role: 'digitization-provider',
      scopeUnitId: ids.uni,
    });
  });
});

describe('pagination (REV-01-050, 052)', () => {
  const request = (index: number) => ({
    id: index === 20 ? ids.request : `q${index}`,
    userId: ids.other,
    userDisplayName: `Demandeur ${index}`,
    institutionId: ids.uni,
    institutionName: 'Université A',
    affiliationStatus: 'student',
    status: 'pending',
    requestedAt: '2026-05-02T10:00:00Z',
  });

  it('resets the page on filter, and comes back to the last page once its request is decided', async () => {
    let items = Array.from({ length: 21 }, (_, index) => request(index));
    const fake = fakeApi({
      'GET /me': { body: institutionMe },
      'GET /affiliation-requests': ({ url }) => page(items, url),
      [`POST /affiliation-requests/${ids.request}/decision`]: () => {
        items = items.slice(0, 20);
        return { body: request(20) };
      },
    });
    renderApp('/demandes-affiliation', fake);
    await screen.findByText('Page 1 sur 2 (21 résultats)');
    click('Suivant');
    await screen.findByText('Demandeur 20');
    // Changer de filtre depuis la page 2 revient à la page 1.
    type('Statut des demandes', 'approved');
    await waitFor(() => {
      const last = fake.called('GET', '/affiliation-requests').at(-1)?.url.searchParams;
      expect([last?.get('status'), last?.get('page')]).toEqual(['approved', '1']);
    });
    type('Statut des demandes', 'pending');
    await screen.findByText('Page 1 sur 2 (21 résultats)');
    click('Suivant');
    await screen.findByText('Demandeur 20');
    expect(
      fake
        .called('GET', '/affiliation-requests')
        .some((c) => c.url.searchParams.get('page') === '2'),
    ).toBe(true);

    click('Approuver la demande de Demandeur 20');
    type(/^Fin de l’affiliation/, '2028-10-31');
    submit('Approuver');

    await screen.findByText('Page 1 sur 1 (20 résultats)');
    expect(screen.queryByText('Aucune demande.')).toBeNull();
  });

  it('does the same for accounts, and goes back to page 1 when filtering', async () => {
    let users = Array.from({ length: 21 }, (_, index) => ({
      ...account,
      id: `u${index}`,
      displayName: `Compte ${index}`,
    }));
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      'GET /users': ({ url }) => page(users, url),
    });
    renderApp('/utilisateurs', fake);
    await screen.findByText('Page 1 sur 2 (21 résultats)');
    click('Suivant');
    await screen.findByRole('link', { name: 'Compte 20' });

    users = users.slice(0, 20);
    backgroundRefetch();
    await screen.findByText('Page 1 sur 1 (20 résultats)', undefined, { timeout: 3000 });
    expect(screen.queryByText('Aucun compte ne correspond.')).toBeNull();

    users = [...users, { ...account, id: 'u20', displayName: 'Compte 20' }];
    type('Nom ou courriel', 'Compte');
    click('Filtrer');
    await screen.findByText('Page 1 sur 2 (21 résultats)');
    click('Suivant');
    await screen.findByRole('link', { name: 'Compte 20' });
    type('Statut', 'active');
    click('Filtrer');
    await waitFor(() => {
      const last = fake.called('GET', '/users').at(-1)?.url.searchParams;
      expect([last?.get('status'), last?.get('page')]).toEqual(['active', '1']);
    });
  });
});

describe('droits (REV-01-052, 053)', () => {
  it.each(['active', 'suspended'])(
    'offers nothing to an institution-admin on another one (%s)',
    async (status) => {
      const other = {
        ...account,
        status,
        affiliations: [],
        accountEndDate: '2031-01-01',
        roleAssignments: [{ id: 'a', role: 'institution-admin', scopeUnitId: ids.uni }],
      };
      renderApp(
        `/utilisateurs/${ids.other}`,
        fakeApi({
          'GET /me': { body: institutionMe },
          [`GET ${userPath}`]: { body: other, etag: '"5"' },
        }),
      );
      await screen.findByRole('heading', { name: 'Rôles' });

      expect(
        screen.queryByRole('button', {
          name: /Renommer|Suspendre|Désactiver|Réactiver|date|entreprise|Révoquer/,
        }),
      ).toBeNull();
      expect(screen.queryByRole('checkbox')).toBeNull();
    },
  );

  it.each([
    [institutionMe, ['UFR A']],
    [nationalMe, ['UFR A', 'UFR B']],
  ])('proposes as parents only the units of the scope', async (actor, expected) => {
    renderApp(
      `/referentiel/unites/${ids.ufr}`,
      fakeApi({
        'GET /me': { body: actor },
        'GET /organizations': { body: [uni, lab, ufrA, uniB, ufrB, team] },
        [`GET /organizations/${ids.ufr}`]: { body: lab, etag: '"1"' },
      }),
    );
    await screen.findByRole('button', { name: 'Déplacer' });
    click('Déplacer');
    await screen.findByRole('option', { name: /UFR A/ });

    const labels = within(screen.getByLabelText(/^Nouvelle unité parente/))
      .getAllByRole('option')
      .map((option) => option.textContent?.split(' > ').at(-1))
      .filter((label) => label?.startsWith('UFR'));
    expect(labels).toEqual(expected);
    // RG-002 : une équipe de recherche n'accueille aucun laboratoire.
    expect(screen.queryByRole('option', { name: /Équipe/ })).toBeNull();
  });
});

describe('données à jour après écriture (REV-01-052)', () => {
  it('refreshes the account and the list after a change', async () => {
    let user: Record<string, unknown> = { ...account };
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      'GET /users': () => ({ body: { page: 1, pageSize: 20, totalItems: 1, items: [user] } }),
      [`GET ${userPath}`]: () => ({ body: user, etag: '"5"' }),
      [`PATCH ${userPath}`]: ({ body }) => {
        user = { ...user, ...(body as object) };
        return { body: user };
      },
    });
    renderApp('/utilisateurs', fake);
    fireEvent.click(await screen.findByRole('link', { name: 'Agent de test' }));
    await screen.findByRole('button', { name: 'Renommer' });
    click('Renommer');
    type(/^Nom affiché/, 'Nouveau nom');
    submit('Enregistrer');

    await screen.findByRole('heading', { name: 'Nouveau nom' });
    fireEvent.click(screen.getByRole('link', { name: 'Retour aux utilisateurs' }));
    await screen.findByRole('link', { name: 'Nouveau nom' });
  });

  it('refreshes the unit, its history and the tree after a change', async () => {
    let unit = { ...uni };
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': () => ({ body: [unit] }),
      [`GET /organizations/${ids.uni}`]: () => ({ body: unit, etag: '"1"' }),
      [`GET /organizations/${ids.uni}/history`]: { body: [] },
      [`GET ${settingsPath}`]: { body: settings, etag: '"3"' },
      [`PATCH /organizations/${ids.uni}`]: ({ body }) => {
        unit = { ...unit, ...(body as object) };
        return { body: unit };
      },
    });
    renderApp('/referentiel', fake);
    fireEvent.click(await screen.findByRole('link', { name: 'Université A' }));
    await screen.findByRole('button', { name: 'Modifier' });
    click('Afficher l’historique');
    await screen.findByText('Aucun changement enregistré.');
    click('Modifier');
    type(/^Nom/, 'Université renommée');
    type(/^Motif/, 'Motif');
    submit('Enregistrer');

    await screen.findByRole('heading', { name: 'Université renommée' });
    await waitFor(() =>
      expect(fake.called('GET', `/organizations/${ids.uni}/history`)).toHaveLength(2),
    );
    fireEvent.click(screen.getByRole('link', { name: 'Retour au référentiel' }));
    await screen.findByRole('link', { name: 'Université renommée' });
  });

  it('refreshes the disciplines after a creation', async () => {
    const items = [{ id: 'd', code: 'D', label: 'Droit', active: true }];
    renderApp(
      '/referentiel/disciplines',
      fakeApi({
        'GET /me': { body: nationalMe },
        'GET /disciplines': () => ({ body: [...items] }),
        'POST /disciplines': () => {
          items.push({ id: 'e', code: 'E', label: 'Économie', active: true });
          return { status: 201, body: items[1] };
        },
      }),
    );
    await screen.findByText('D — Droit');
    click('Ajouter une discipline');
    type(/^Code/, 'E');
    type(/^Libellé/, 'Économie');
    submit('Créer');

    await screen.findByText('E — Économie');
  });
});

describe('erreurs et saisies (REV-01-052)', () => {
  const unitApi = (extra: Parameters<typeof fakeApi>[0]) =>
    fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      [`GET /organizations/${ids.uni}`]: { body: uni, etag: '"1"' },
      [`GET ${settingsPath}`]: { body: settings, etag: '"3"' },
      ...extra,
    });

  it('puts a taken email domain on its field', async () => {
    renderApp(
      `/referentiel/unites/${ids.uni}`,
      unitApi({ [`PUT ${settingsPath}`]: problem(409, 'organization.email-domain-taken') }),
    );
    const domains = await screen.findByLabelText(/^Domaines de courriel/);
    click('Enregistrer');

    await waitFor(() => expect(domains.getAttribute('aria-invalid')).toBe('true'));
  });

  it('replaces the settings form with the current values after a reload', async () => {
    let current = { body: settings, etag: '"3"' };
    const fake = unitApi({
      [`GET ${settingsPath}`]: () => current,
      [`PUT ${settingsPath}`]: problem(412, 'concurrency.stale'),
    });
    renderApp(`/referentiel/unites/${ids.uni}`, fake);
    await screen.findByLabelText(/^Domaines de courriel/);
    type(/^Champs obligatoires/, 'ma saisie');
    click('Enregistrer');
    await screen.findByRole('button', { name: 'Recharger la version actuelle' });

    current = { body: { ...settings, emailDomains: ['nouveau.test'] }, etag: '"4"' };
    click('Recharger la version actuelle');

    await waitFor(() => expect(value(/^Domaines de courriel/)).toBe('nouveau.test'));
    expect(value(/^Champs obligatoires/)).toBe('');
    click('Enregistrer');
    await waitFor(() => expect(fake.called('PUT', settingsPath)).toHaveLength(2));
    expect(fake.called('PUT', settingsPath)[1]?.headers.get('If-Match')).toBe('"4"');
  });

  it('places an indexed 422 key on its field', async () => {
    renderApp(
      '/utilisateurs/nouveau',
      fakeApi({
        'GET /me': { body: nationalMe },
        'GET /organizations': { body: [uni] },
        'POST /users': problem(422, 'validation.failed', {
          'roleAssignments[0].scopeUnitId': ['Unité inconnue ou inactive.'],
        }),
      }),
    );
    await screen.findByLabelText(/^Courriel/);
    type(/^Courriel/, 'a@exemple.test');
    type(/^Nom affiché/, 'A');
    await screen.findByRole('option', { name: 'Université A' });
    type(/^Portée/, ids.uni);
    click('Créer');

    await waitFor(() =>
      expect(screen.getByLabelText(/^Portée/).getAttribute('aria-invalid')).toBe('true'),
    );
  });

  it('refuses an affiliation end date beyond five years', async () => {
    const tooFar = addYears(today(), 6);
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      [`GET ${userPath}`]: { body: account, etag: '"5"' },
      'GET /affiliation-requests': {
        body: {
          page: 1,
          pageSize: 20,
          totalItems: 1,
          items: [
            {
              id: ids.request,
              userId: ids.other,
              userDisplayName: 'Agent de test',
              status: 'pending',
              affiliationStatus: 'student',
              requestedAt: '2026-05-02T10:00:00Z',
            },
          ],
        },
      },
    });
    renderApp(`/utilisateurs/${ids.other}`, fake);
    await screen.findByRole('button', { name: 'Modifier l’affiliation à Université A' });
    click('Modifier l’affiliation à Université A');
    type(/^Date de fin/, tooFar);
    type(/^Motif/, 'Essai');
    submit('Enregistrer');
    await within(dialog()).findByText(/à plus de 5 ans/);
    submit('Annuler');

    fireEvent.click(screen.getByRole('link', { name: 'Demandes d’affiliation' }));
    await screen.findByRole('button', { name: 'Approuver la demande de Agent de test' });
    click('Approuver la demande de Agent de test');
    type(/^Fin de l’affiliation/, tooFar);
    submit('Approuver');
    await within(dialog()).findByText(/à 5 ans au plus/);
    expect(fake.calls.filter((call) => call.method !== 'GET')).toHaveLength(0);
  });
});
