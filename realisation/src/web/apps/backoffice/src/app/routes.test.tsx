import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { expectNoAxeViolation, fakeApi, nationalMe, renderApp } from '../test/harness';

describe('routes', () => {
  it('shows the 404 page for an unknown route, with the focus on its title', async () => {
    renderApp('/inconnue', fakeApi({ 'GET /me': { body: nationalMe } }));

    const title = await screen.findByRole('heading', { name: 'Page introuvable' });

    expect(document.activeElement).toBe(title);
    await expectNoAxeViolation();
  });
});
