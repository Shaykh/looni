import { MantineProvider } from '@mantine/core';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { FormStatus } from '../features/account/FormStatus';

describe('expired session while sending a form', () => {
  it('says so and reconnects in another tab, leaving the form in place', () => {
    render(
      <MantineProvider>
        <FormStatus result={{ ok: false, code: 'auth.required' }} success="ok" />
      </MantineProvider>,
    );

    expect(screen.getByRole('alert').textContent).toContain('Votre session a expiré');
    const link = screen.getByRole('link', { name: 'Se reconnecter (nouvel onglet)' });
    expect(link.getAttribute('target')).toBe('_blank');
    expect(link.getAttribute('href')).toBe('/connexion?callbackUrl=%2Fmon-compte');
    expect(screen.queryByRole('button')).toBeNull();
  });
});
