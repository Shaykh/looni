import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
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
} from '../../test/harness';

const uni = {
  id: ids.uni,
  parentId: null,
  institutionId: ids.uni,
  type: 'university',
  name: 'Université A',
  acronym: 'UA',
  sector: 'public',
  active: true,
  validFrom: '2026-01-01',
};
const ufr = {
  id: ids.ufr,
  parentId: ids.uni,
  institutionId: ids.uni,
  type: 'department',
  name: 'Département de lettres',
  active: true,
  validFrom: '2026-01-01',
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

const unitsReply = ({ url }: { url: URL }): Reply => ({
  body: url.searchParams.has('rootsOnly')
    ? [uni]
    : url.searchParams.has('parentId')
      ? [ufr]
      : [uni, ufr],
});

function api(meBody: unknown, extra: Parameters<typeof fakeApi>[0] = {}) {
  return fakeApi({
    'GET /me': { body: meBody },
    'GET /organizations': unitsReply,
    [`GET /organizations/${ids.uni}`]: { body: uni, etag: '"1"' },
    [`GET /organizations/${ids.ufr}`]: { body: ufr, etag: '"7"' },
    [`GET /organizations/${ids.uni}/settings`]: { body: settings, etag: '"3"' },
    ...extra,
  });
}

const dialog = () => screen.getByRole('dialog');

describe('référentiel', () => {
  it('loads the tree level by level, from the roots', async () => {
    const fake = api(nationalMe);
    renderApp('/referentiel', fake);

    await screen.findByRole('link', { name: 'Université A' });
    expect(fake.called('GET', '/organizations')[0]?.url.searchParams.get('rootsOnly')).toBe('true');
    await expectNoAxeViolation();
    click('Afficher les sous-unités de Université A');
    await screen.findByRole('link', { name: 'Département de lettres' });
    expect(fake.called('GET', '/organizations')[1]?.url.searchParams.get('parentId')).toBe(ids.uni);
  });

  it('sends the read ETag, only the changed values, and keeps the input on 412', async () => {
    let etag = '"7"';
    const fake = api(nationalMe, {
      [`GET /organizations/${ids.ufr}`]: () => ({ body: ufr, etag }),
      [`PATCH /organizations/${ids.ufr}`]: problem(412, 'concurrency.stale'),
    });
    renderApp(`/referentiel/unites/${ids.ufr}`, fake);
    await screen.findByRole('button', { name: 'Modifier' });
    await expectNoAxeViolation();

    click('Modifier');
    type(/^Nom/, 'Département des lettres');
    type(/^Motif/, 'Correction');
    await expectNoAxeViolation();
    click('Enregistrer');

    const alert = await within(dialog()).findByRole('alert');
    expect(alert.textContent).toContain('modifiée entre-temps');
    const patch = fake.called('PATCH', `/organizations/${ids.ufr}`)[0];
    expect(patch?.headers.get('If-Match')).toBe('"7"');
    expect(patch?.body).toEqual({ name: 'Département des lettres', changeReason: 'Correction' });
    expect((screen.getByLabelText(/^Nom/) as HTMLInputElement).value).toBe(
      'Département des lettres',
    );

    // Rechargement demandé : la version actuelle remplace la saisie.
    etag = '"8"';
    click('Recharger la version actuelle');
    await waitFor(() =>
      expect((screen.getByLabelText(/^Nom/) as HTMLInputElement).value).toBe(ufr.name),
    );
    type(/^Nom/, 'Lettres');
    type(/^Motif/, 'Correction');
    click('Enregistrer');
    await waitFor(() => expect(fake.called('PATCH', `/organizations/${ids.ufr}`)).toHaveLength(2));
    expect(fake.called('PATCH', `/organizations/${ids.ufr}`)[1]?.headers.get('If-Match')).toBe(
      '"8"',
    );
  });

  it('puts a 422 on the field, and an unknown field in the summary', async () => {
    const fake = api(nationalMe, {
      [`PATCH /organizations/${ids.ufr}`]: problem(422, 'validation.failed', {
        name: ['Nom refusé.'],
        inconnu: ['Autre refus.'],
      }),
    });
    renderApp(`/referentiel/unites/${ids.ufr}`, fake);
    await screen.findByRole('button', { name: 'Modifier' });
    click('Modifier');
    type(/^Nom/, 'X');
    type(/^Motif/, 'Essai');
    click('Enregistrer');

    const alert = await within(dialog()).findByRole('alert');
    expect(alert.textContent).toContain('Autre refus.');
    expect(alert.textContent).not.toContain('Nom refusé.');
    const name = screen.getByLabelText(/^Nom/);
    expect(name.getAttribute('aria-invalid')).toBe('true');
    expect(screen.getByText('Nom refusé.')).toBeDefined();
    expect(document.activeElement).toBe(name);
  });

  it('offers only the allowed child types', async () => {
    renderApp(`/referentiel/unites/${ids.ufr}`, api(nationalMe));
    await screen.findByRole('button', { name: 'Ajouter une sous-unité' });
    click('Ajouter une sous-unité');

    const options = within(screen.getByLabelText('Type')).getAllByRole('option');
    expect(options.map((o) => o.textContent)).toEqual([
      'Filière',
      'Laboratoire',
      'Équipe de recherche',
    ]);
    await expectNoAxeViolation();
  });

  it('requires a reason to deactivate', async () => {
    const fake = api(nationalMe);
    renderApp(`/referentiel/unites/${ids.ufr}`, fake);
    await screen.findByRole('button', { name: 'Désactiver' });
    click('Désactiver');
    await expectNoAxeViolation();
    fireEvent.click(within(dialog()).getByRole('button', { name: 'Désactiver' }));

    await screen.findByText('Valeur obligatoire.');
    expect(fake.calls.filter((c) => c.method === 'PATCH')).toHaveLength(0);
  });

  it('gives an institution-admin read-only email domains, and never sends them', async () => {
    const fake = api(institutionMe, {
      [`PUT /organizations/${ids.uni}/settings`]: { body: settings, etag: '"4"' },
    });
    renderApp(`/referentiel/unites/${ids.uni}`, fake);

    const domains = await screen.findByLabelText(/^Domaines de courriel/);
    expect((domains as HTMLTextAreaElement).readOnly).toBe(true);
    // Un établissement ne se modifie que par un national-admin (POL-001).
    expect(screen.queryByRole('button', { name: 'Modifier' })).toBeNull();
    await expectNoAxeViolation();
    click('Enregistrer');

    await screen.findByText('Paramétrage enregistré.');
    const put = fake.called('PUT', `/organizations/${ids.uni}/settings`)[0];
    expect(put?.headers.get('If-Match')).toBe('"3"');
    expect(put?.body).not.toHaveProperty('emailDomains');
    expect(put?.body).toMatchObject({ additionalRequiredFields: [] });
  });

  it('keeps the unit of a level, even when the unit list arrives after the settings', async () => {
    const fake = api(nationalMe, {
      [`GET /organizations/${ids.uni}/settings`]: {
        body: { ...settings, validationLevels: [{ order: 1, kind: 'validator', unitId: ids.ufr }] },
        etag: '"3"',
      },
      [`PUT /organizations/${ids.uni}/settings`]: { body: settings, etag: '"4"' },
    });
    const slow: typeof fake.fetch = async (request) => {
      if (request.url.includes('includeInactive=true')) {
        await new Promise((resolve) => setTimeout(resolve, 100));
      }
      return fake.fetch(request);
    };
    renderApp(`/referentiel/unites/${ids.uni}`, { ...fake, fetch: slow });

    await screen.findByRole('option', { name: /Département de lettres/ });
    const select = screen.getByLabelText('Unité chargée du niveau') as HTMLSelectElement;
    expect(select.value).toBe(ids.ufr);
    click('Enregistrer');

    await screen.findByText('Paramétrage enregistré.');
    expect(fake.called('PUT', `/organizations/${ids.uni}/settings`)[0]?.body).toMatchObject({
      validationLevels: [{ order: 1, kind: 'validator', unitId: ids.ufr }],
    });
  });

  it('shows the download level refusal next to its field', async () => {
    const fake = api(nationalMe, {
      [`PUT /organizations/${ids.uni}/settings`]: problem(422, 'rights.download-less-restrictive'),
    });
    renderApp(`/referentiel/unites/${ids.uni}`, fake);
    await screen.findByLabelText('Téléchargement');
    type('Téléchargement', 'public');
    click('Enregistrer');

    await waitFor(() =>
      expect(screen.getByLabelText('Téléchargement').getAttribute('aria-invalid')).toBe('true'),
    );
    expect((screen.getByLabelText('Téléchargement') as HTMLSelectElement).value).toBe('public');
  });

  it('creates an institution and reports a duplicate without losing the input', async () => {
    const fake = api(nationalMe, {
      'POST /organizations': problem(409, 'organization.duplicate'),
    });
    renderApp('/referentiel', fake);
    await screen.findByRole('button', { name: 'Nouvel établissement' });
    click('Nouvel établissement');
    await expectNoAxeViolation();
    type(/^Nom/, 'Université B');
    type(/^Sigle/, 'UB');
    click('Créer');

    const alert = await within(dialog()).findByRole('alert');
    expect(alert.textContent).toContain('déjà utilisé');
    expect(fake.called('POST', '/organizations')[0]?.body).toEqual({
      name: 'Université B',
      acronym: 'UB',
      type: 'university',
      sector: 'public',
      emailDomains: [],
    });
    expect((screen.getByLabelText(/^Sigle/) as HTMLInputElement).value).toBe('UB');
  });

  it('shows the history with readable values', async () => {
    const fake = api(nationalMe, {
      [`GET /organizations/${ids.ufr}/history`]: {
        body: [
          {
            occurredAt: '2026-05-02T10:00:00Z',
            action: 'organization.update-unit',
            actorDisplayName: 'Admin',
            comment: 'Réorganisation',
            changes: [{ field: 'parentId', before: ids.uni, after: null }],
          },
        ],
      },
    });
    renderApp(`/referentiel/unites/${ids.ufr}`, fake);
    await screen.findByRole('button', { name: 'Afficher l’historique' });
    click('Afficher l’historique');

    await screen.findByText('Unité parente : Université A → (vide)');
    await expectNoAxeViolation();
  });
});

describe('disciplines', () => {
  const disciplines = [
    { id: ids.uni, parentId: null, code: 'LET', label: 'Lettres', active: true },
    { id: ids.ufr, parentId: ids.uni, code: 'LET-1', label: 'Linguistique', active: false },
  ];

  it('lists them, and puts a duplicate code on its field', async () => {
    const fake = api(nationalMe, {
      'GET /disciplines': { body: disciplines },
      'POST /disciplines': problem(409, 'discipline.duplicate-code'),
    });
    renderApp('/referentiel/disciplines', fake);
    await screen.findByText('LET-1 — Linguistique');
    expect(screen.getByText('Désactivée')).toBeDefined();
    await expectNoAxeViolation();
    click('Ajouter une discipline');
    type(/^Code/, 'LET');
    type(/^Libellé/, 'Autre');
    await expectNoAxeViolation();
    click('Créer');

    await waitFor(() =>
      expect(screen.getByLabelText(/^Code/).getAttribute('aria-invalid')).toBe('true'),
    );
  });

  it('offers no change to a non national-admin', async () => {
    renderApp(
      '/referentiel/disciplines',
      api(institutionMe, { 'GET /disciplines': { body: disciplines } }),
    );
    await screen.findByText('LET — Lettres');
    expect(screen.queryByRole('button', { name: /Ajouter|Modifier/ })).toBeNull();
  });
});
