import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { focusManager } from '@tanstack/react-query';
import { DEFAULT_THEME } from '@mantine/core';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Providers } from '../app/Providers';
import {
  click,
  fakeApi,
  ids,
  nationalMe,
  institutionMe,
  problem,
  renderApp,
  type,
} from '../test/harness';
import { backgroundRefetch } from '../test/refetch';

afterEach(() => {
  vi.restoreAllMocks();
  focusManager.setFocused(undefined);
});

const userPath = `/users/${ids.other}`;
const unitPath = `/organizations/${ids.uni}`;
const settingsPath = `${unitPath}/settings`;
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
const settings = {
  validationLevels: [],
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
};
const down = problem(503, 'server.error');
const submit = (name: string) =>
  fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name }));
const closed = () => waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());

describe('accès perdu ou élément disparu (REV-01-059)', () => {
  it.each([
    [404, 'user.not-found', 'Ce compte est introuvable'],
    [403, 'access.out-of-scope', 'ne relève pas de votre périmètre'],
  ])('removes the stale account on a %s', async (status, code, message) => {
    let gone = false;
    renderApp(
      `/utilisateurs/${ids.other}`,
      fakeApi({
        'GET /me': { body: institutionMe },
        [`GET ${userPath}`]: () => (gone ? problem(status, code) : { body: account, etag: '"5"' }),
      }),
    );
    await screen.findByRole('button', { name: 'Renommer' });

    gone = true;
    backgroundRefetch();

    await screen.findByText(new RegExp(message), undefined, { timeout: 3000 });
    expect(screen.queryByRole('button', { name: /Renommer|Révoquer|Suspendre/ })).toBeNull();
  });

  it('removes the stale settings form on a 404', async () => {
    let gone = false;
    renderApp(
      `/referentiel/unites/${ids.uni}`,
      fakeApi({
        'GET /me': { body: nationalMe },
        'GET /organizations': { body: [uni] },
        [`GET ${unitPath}`]: { body: uni, etag: '"1"' },
        [`GET ${settingsPath}`]: () =>
          gone ? problem(404, 'organization.not-found') : { body: settings, etag: '"3"' },
      }),
    );
    await screen.findByLabelText(/^Domaines de courriel/);

    gone = true;
    backgroundRefetch();

    await waitFor(() => expect(screen.queryByLabelText(/^Domaines de courriel/)).toBeNull(), {
      timeout: 3000,
    });
  });

  it('goes back to the list, with a message, after revoking the only affiliation', async () => {
    let revoked = false;
    renderApp(
      `/utilisateurs/${ids.other}`,
      fakeApi({
        'GET /me': { body: institutionMe },
        'GET /organizations': { body: [uni] },
        'GET /users': { body: { page: 1, pageSize: 20, totalItems: 0, items: [] } },
        [`GET ${userPath}`]: () =>
          revoked ? problem(404, 'user.not-found') : { body: account, etag: '"5"' },
        [`PATCH ${userPath}/affiliations/${ids.affiliation}`]: () => {
          revoked = true;
          return { body: account.affiliations[0] };
        },
      }),
    );
    await screen.findByRole('button', { name: 'Révoquer l’affiliation à Université A' });
    click('Révoquer l’affiliation à Université A');
    type(/^Motif/, 'Départ');
    submit('Révoquer');

    await screen.findByText(/n’est plus dans votre périmètre/, undefined, { timeout: 3000 });
    await screen.findByText('Aucun compte ne correspond.');
    expect(screen.queryByRole('alert')).toBeNull();
  });
});

describe('version de la réponse après enregistrement (REV-01-060)', () => {
  it('sends the new ETag for the settings, even when the re-read fails', async () => {
    let saved = false;
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      [`GET ${unitPath}`]: { body: uni, etag: '"1"' },
      [`GET ${settingsPath}`]: () => (saved ? down : { body: settings, etag: '"3"' }),
      [`PUT ${settingsPath}`]: () => {
        saved = true;
        return { body: settings, etag: '"4"' };
      },
    });
    renderApp(`/referentiel/unites/${ids.uni}`, fake);
    await screen.findByLabelText(/^Domaines de courriel/);

    click('Enregistrer');
    await screen.findByText('Paramétrage enregistré.');
    click('Enregistrer');

    await waitFor(() => expect(fake.called('PUT', settingsPath)).toHaveLength(2));
    expect(fake.called('PUT', settingsPath)[1]?.headers.get('If-Match')).toBe('"4"');
  });

  it.each([
    {
      page: `/referentiel/unites/${ids.uni}`,
      path: unitPath,
      entity: uni as Record<string, unknown>,
      action: 'Modifier',
      field: /^Nom/,
      reason: true,
    },
    {
      page: `/utilisateurs/${ids.other}`,
      path: userPath,
      entity: account as Record<string, unknown>,
      action: 'Renommer',
      field: /^Nom affiché/,
      reason: false,
    },
  ])('does the same after $action', async ({ page, path, entity, action, field, reason }) => {
    let saved = false;
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      [`GET ${settingsPath}`]: { body: settings, etag: '"3"' },
      [`GET ${path}`]: () => (saved ? down : { body: entity, etag: '"1"' }),
      [`PATCH ${path}`]: ({ body }) => {
        saved = true;
        return { body: { ...entity, ...(body as object) }, etag: '"2"' };
      },
    });
    renderApp(page, fake);

    for (const name of ['Premier', 'Second']) {
      await screen.findByRole('button', { name: action });
      click(action);
      type(field, name);
      if (reason) type(/^Motif/, 'Motif');
      submit('Enregistrer');
      await closed();
    }

    expect(fake.called('PATCH', path)[1]?.headers.get('If-Match')).toBe('"2"');
  });
});

describe('effacer une entreprise (REV-01-061)', () => {
  function open(roleAssignments: unknown[]) {
    const fake = fakeApi({
      'GET /me': { body: nationalMe },
      'GET /organizations': { body: [uni] },
      [`GET ${userPath}`]: {
        body: { ...account, providerCompany: 'Scan SA', roleAssignments },
        etag: '"5"',
      },
      [`PATCH ${userPath}`]: { body: account, etag: '"6"' },
    });
    renderApp(`/utilisateurs/${ids.other}`, fake);
    return fake;
  }

  async function empty() {
    await screen.findByRole('button', { name: 'Modifier l’entreprise' });
    click('Modifier l’entreprise');
    type(/^Entreprise/, '');
    submit('Enregistrer');
  }

  it('sends an empty value when no provider role is running', async () => {
    const fake = open([]);
    await empty();
    await closed();

    expect(fake.called('PATCH', userPath)[0]?.body).toEqual({ providerCompany: '' });
  });

  it('refuses it while the provider role is running', async () => {
    const fake = open([{ id: 'a', role: 'digitization-provider', scopeUnitId: ids.uni }]);
    await empty();

    await within(screen.getByRole('dialog')).findByText(/obligatoire/i);
    expect(fake.called('PATCH', userPath)).toHaveLength(0);
  });
});

describe('couleurs partagées (REV-01-062)', () => {
  it('applies the accessible error colour to the back-office', () => {
    render(<Providers>x</Providers>);

    const css = [...document.querySelectorAll('style')].map((style) => style.textContent).join();
    expect(css).toContain(`--mantine-color-error: ${DEFAULT_THEME.colors.red[9]};`);
  });
});
