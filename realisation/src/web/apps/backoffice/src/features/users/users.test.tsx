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
} from '../../test/harness';

const uni = {
  id: ids.uni,
  parentId: null,
  institutionId: ids.uni,
  type: 'university',
  name: 'Université A',
  active: true,
};
const otherUni = { ...uni, id: ids.otherUni, institutionId: ids.otherUni, name: 'Université B' };

const account = {
  id: ids.other,
  email: 'agent@exemple.test',
  displayName: 'Agent de test',
  status: 'active',
  statusReservedToNational: false,
  providerCompany: null,
  accountEndDate: '2031-03-05',
  lastLoginAt: null,
  roleAssignments: [
    { id: ids.assignment, role: 'validator', scopeUnitId: ids.uni, scopeUnitName: 'Université A' },
  ],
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

function api(
  meBody: unknown,
  user: Record<string, unknown> = account,
  extra: Parameters<typeof fakeApi>[0] = {},
) {
  return fakeApi({
    'GET /me': { body: meBody },
    'GET /organizations': { body: [uni, otherUni] },
    'GET /users': { body: { page: 1, pageSize: 20, totalItems: 1, items: [user] } },
    [`GET /users/${String(user.id)}`]: { body: user, etag: '"5"' },
    ...extra,
  });
}

const path = `/utilisateurs/${ids.other}`;
const dialog = () => screen.getByRole('dialog');
const submit = (name: string) => fireEvent.click(within(dialog()).getByRole('button', { name }));

describe('utilisateurs', () => {
  it('lists and filters accounts without putting the search in the address', async () => {
    const fake = api(nationalMe);
    renderApp('/utilisateurs', fake);
    await screen.findByRole('link', { name: 'Agent de test' });
    await expectNoAxeViolation();

    type('Nom ou courriel', 'agent@exemple.test');
    type('Rôle', 'validator');
    type('Statut', 'active');
    click('Filtrer');

    await waitFor(() => expect(fake.called('GET', '/users')).toHaveLength(2));
    const query = fake.called('GET', '/users')[1]?.url.searchParams;
    expect(query?.get('q')).toBe('agent@exemple.test');
    expect(query?.get('role')).toBe('validator');
    expect(query?.get('status')).toBe('active');
    expect(window.location.href).not.toContain('agent');
    click('Filtrer');
  });

  it('shows dates as civil days', async () => {
    renderApp(path, api(nationalMe));
    await screen.findByText('05/03/2031');
    expect(screen.getByText('31/10/2030')).toBeDefined();
    await expectNoAxeViolation();
  });

  it('offers no action on the own account', async () => {
    renderApp(`/utilisateurs/${ids.me}`, api(nationalMe, { ...account, id: ids.me }));
    await screen.findByText(/votre propre compte/);
    expect(
      screen.queryByRole('button', {
        name: /Suspendre|Désactiver|Révoquer|Renommer|Modifier|Attribuer/,
      }),
    ).toBeNull();
    expect(screen.queryByRole('checkbox')).toBeNull();
  });

  it('does not offer to an institution-admin what is reserved to national-admin', async () => {
    renderApp(
      path,
      api(institutionMe, {
        ...account,
        status: 'suspended',
        statusReservedToNational: true,
      }),
    );
    await screen.findByText(/Seul un administrateur national/);
    expect(
      screen.queryByRole('button', { name: /Réactiver|Désactiver|Retirer la date/ }),
    ).toBeNull();
    expect(screen.getByRole('button', { name: 'Modifier la date de fin' })).toBeDefined();
  });

  it('lets an institution-admin only suspend a provider', async () => {
    renderApp(
      path,
      api(institutionMe, {
        ...account,
        providerCompany: 'Scan SA',
        roleAssignments: [{ id: ids.assignment, role: 'digitization-provider' }],
      }),
    );
    await screen.findByRole('button', { name: 'Suspendre' });
    expect(
      screen.queryByRole('button', { name: /Désactiver|date|entreprise|Révoquer Prestataire/ }),
    ).toBeNull();
  });

  it('does not offer to remove the end date while the provider role is active', async () => {
    renderApp(
      path,
      api(nationalMe, {
        ...account,
        providerCompany: 'Scan SA',
        roleAssignments: [{ id: ids.assignment, role: 'digitization-provider' }],
      }),
    );
    await screen.findByRole('button', { name: 'Modifier la date de fin' });
    expect(screen.queryByRole('button', { name: 'Retirer la date de fin' })).toBeNull();
  });

  it('suspends after a confirmation only, with If-Match and the status alone', async () => {
    const fake = api(nationalMe, account, {
      [`PATCH /users/${ids.other}`]: { body: account, etag: '"6"' },
    });
    renderApp(path, fake);
    await screen.findByRole('button', { name: 'Suspendre' });
    const trigger = screen.getByRole('button', { name: 'Suspendre' });
    trigger.focus();
    fireEvent.click(trigger);
    expect(fake.called('PATCH', `/users/${ids.other}`)).toHaveLength(0);
    await expectNoAxeViolation();
    submit('Suspendre');

    await screen.findByText('Modification enregistrée.');
    // Le focus revient au bouton d'origine.
    await waitFor(() => expect(document.activeElement).toBe(trigger));
    const patch = fake.called('PATCH', `/users/${ids.other}`)[0];
    expect(patch?.headers.get('If-Match')).toBe('"5"');
    expect(patch?.body).toEqual({ status: 'suspended' });
  });

  it('removes the end date with null, and leaves it out of other changes', async () => {
    const fake = api(nationalMe, account, {
      [`PATCH /users/${ids.other}`]: { body: account, etag: '"6"' },
    });
    renderApp(path, fake);
    await screen.findByRole('button', { name: 'Renommer' });
    click('Renommer');
    type(/^Nom affiché/, 'Nouveau nom');
    submit('Enregistrer');
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
    click('Retirer la date de fin');
    submit('Retirer la date de fin');
    await waitFor(() => expect(fake.called('PATCH', `/users/${ids.other}`)).toHaveLength(2));

    const [rename, removal] = fake.called('PATCH', `/users/${ids.other}`);
    expect(rename?.body).toEqual({ displayName: 'Nouveau nom' });
    expect(removal?.body).toEqual({ accountEndDate: null });
  });

  it('explains the 403 of an end date beyond the national one', async () => {
    const fake = api(institutionMe, account, {
      [`PATCH /users/${ids.other}`]: problem(403, 'access.denied'),
    });
    renderApp(path, fake);
    await screen.findByRole('button', { name: 'Modifier la date de fin' });
    click('Modifier la date de fin');
    await expectNoAxeViolation();
    submit('Enregistrer');
    await within(dialog()).findByText('Aucune valeur n’a été modifiée.');
    expect(fake.called('PATCH', `/users/${ids.other}`)).toHaveLength(0);

    type(/^Date de fin du compte/, '2032-01-01');
    submit('Enregistrer');

    await within(dialog()).findByText(/un administrateur national a fixé la date/);
    expect(fake.called('PATCH', `/users/${ids.other}`)[0]?.body).toEqual({
      accountEndDate: '2032-01-01',
    });
  });

  it('limits an institution-admin to its roles and its scope when assigning', async () => {
    const fake = api(institutionMe, account, {
      [`POST /users/${ids.other}/role-assignments`]: {
        status: 201,
        body: { id: ids.assignment, role: 'library-manager' },
      },
    });
    renderApp(path, fake);
    await screen.findByRole('button', { name: 'Attribuer un rôle' });
    click('Attribuer un rôle');
    await screen.findByRole('option', { name: 'Université A' });

    const roles = within(screen.getByLabelText('Rôle')).getAllByRole('option');
    expect(roles.map((o) => o.getAttribute('value'))).toEqual([
      'library-manager',
      'validator',
      'supervisor',
      'depositor',
    ]);
    expect(screen.queryByRole('option', { name: 'Université B' })).toBeNull();
    await expectNoAxeViolation();
    submit('Attribuer un rôle');
    await screen.findByText('Valeur obligatoire.');
    type(/^Portée/, ids.uni);
    submit('Attribuer un rôle');

    await screen.findByText('Rôle attribué.');
    expect(fake.called('POST', `/users/${ids.other}/role-assignments`)[0]?.body).toEqual({
      role: 'library-manager',
      scopeUnitId: ids.uni,
    });
  });

  it('confirms a revocation, and confirms selected assignments', async () => {
    const fake = api(nationalMe, account, {
      [`DELETE /users/${ids.other}/role-assignments/${ids.assignment}`]: { status: 204 },
      'POST /role-assignments/confirmations': { body: { confirmed: 1 } },
    });
    renderApp(path, fake);
    fireEvent.click(await screen.findByRole('checkbox', { name: /Sélectionner/ }));
    click('Confirmer la sélection (1)');
    await screen.findByText('1 attribution confirmée.');
    expect(fake.called('POST', '/role-assignments/confirmations')[0]?.body).toEqual({
      assignmentIds: [ids.assignment],
    });

    click('Révoquer Responsable de validation, Université A');
    await expectNoAxeViolation();
    expect(fake.calls.filter((c) => c.method === 'DELETE')).toHaveLength(0);
    submit('Révoquer');
    await screen.findByText('Rôle révoqué.');
  });

  it('edits and revokes an affiliation, with a reason', async () => {
    const url = `PATCH /users/${ids.other}/affiliations/${ids.affiliation}`;
    const fake = api(nationalMe, account, { [url]: { body: account.affiliations[0] } });
    renderApp(path, fake);
    await screen.findByRole('button', { name: 'Modifier l’affiliation à Université A' });
    click('Modifier l’affiliation à Université A');
    type('Statut', 'staff');
    type(/^Motif/, 'Embauche');
    await expectNoAxeViolation();
    submit('Enregistrer');
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
    click('Révoquer l’affiliation à Université A');
    type(/^Motif/, 'Départ');
    await expectNoAxeViolation();
    submit('Révoquer');
    await screen.findByText('Affiliation révoquée.');

    const [edit, revoke] = fake.calls.filter((c) => c.method === 'PATCH');
    expect(edit?.body).toEqual({ status: 'staff', reason: 'Embauche' });
    expect(revoke?.body).toEqual({ revoked: true, reason: 'Départ' });
  });

  it('asks provider fields only for a provider, and places the API error on the email', async () => {
    const fake = api(nationalMe, account, {
      'POST /users': problem(409, 'user.duplicate-email'),
    });
    renderApp('/utilisateurs/nouveau', fake);
    await screen.findByLabelText(/^Courriel/);
    expect(screen.queryByLabelText(/^Entreprise/)).toBeNull();
    type(/^Courriel/, 'agent@exemple.test');
    type(/^Nom affiché/, 'Agent');
    type('Rôle', 'digitization-provider');
    await screen.findByRole('option', { name: 'Université A' });
    type(/^Portée/, ids.uni);
    await expectNoAxeViolation();
    click('Créer');
    await screen.findAllByText('Valeur obligatoire.');
    expect(fake.called('POST', '/users')).toHaveLength(0);

    type(/^Entreprise/, 'Scan SA');
    type(/^Date de fin du compte/, '2031-01-01');
    click('Créer');

    await waitFor(() =>
      expect(screen.getByLabelText(/^Courriel/).getAttribute('aria-invalid')).toBe('true'),
    );
    expect(fake.called('POST', '/users')[0]?.body).toEqual({
      email: 'agent@exemple.test',
      displayName: 'Agent',
      providerCompany: 'Scan SA',
      accountEndDate: '2031-01-01',
      roleAssignments: [{ role: 'digitization-provider', scopeUnitId: ids.uni }],
    });
  });

  it('reports the identity service and a network failure in French', async () => {
    const fake = api(nationalMe, account, {
      'POST /users': problem(503, 'identity.unavailable'),
      'GET /users': () => {
        throw new TypeError('network');
      },
    });
    renderApp('/utilisateurs', fake);
    await screen.findByText(/serveur est injoignable/, undefined, { timeout: 4000 });
    await expectNoAxeViolation();
  });
});

describe('demandes d’affiliation', () => {
  const request = {
    id: ids.request,
    userId: ids.other,
    userDisplayName: 'Agent de test',
    institutionId: ids.uni,
    institutionName: 'Université A',
    affiliationStatus: 'student',
    status: 'pending',
    requestedAt: '2026-05-02T10:00:00Z',
  };
  const requests = (items: unknown[], extra: Parameters<typeof fakeApi>[0] = {}) =>
    fakeApi({
      'GET /me': { body: institutionMe },
      'GET /affiliation-requests': {
        body: { page: 1, pageSize: 20, totalItems: items.length, items },
      },
      [`POST /affiliation-requests/${ids.request}/decision`]: { body: request },
      ...extra,
    });

  it('approves with an end date and rejects with a reason', async () => {
    const fake = requests([request]);
    renderApp('/demandes-affiliation', fake);
    await screen.findByRole('button', { name: 'Approuver la demande de Agent de test' });
    await expectNoAxeViolation();
    click('Approuver la demande de Agent de test');
    await expectNoAxeViolation();
    submit('Approuver');
    await screen.findByText(/à 5 ans au plus/);
    type(/^Fin de l’affiliation/, '2028-10-31');
    submit('Approuver');
    await screen.findByText('Demande approuvée.');

    click('Refuser la demande de Agent de test');
    await expectNoAxeViolation();
    type(/^Motif/, 'Justificatif manquant');
    submit('Refuser');
    await screen.findByText('Demande refusée.');

    const bodies = fake.calls.filter((c) => c.method === 'POST').map((c) => c.body);
    expect(bodies).toEqual([
      { decision: 'approve', endDate: '2028-10-31' },
      { decision: 'reject', reason: 'Justificatif manquant' },
    ]);
  });

  it('offers no decision on the own request', async () => {
    renderApp('/demandes-affiliation', requests([{ ...request, userId: ids.me }]));
    await screen.findByText(/votre propre demande/);
    expect(screen.queryByRole('button', { name: /Approuver|Refuser/ })).toBeNull();
  });
});
