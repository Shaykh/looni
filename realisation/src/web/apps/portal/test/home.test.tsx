import { MantineProvider } from '@mantine/core';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import HomePage from '../app/page';

describe('home page', () => {
  it('shows the platform title and a disabled search field', () => {
    render(
      <MantineProvider>
        <HomePage />
      </MantineProvider>,
    );

    expect(
      screen.getByRole('heading', {
        level: 1,
        name: "Plateforme nationale des mémoires et thèses de Côte d'Ivoire",
      }),
    ).toBeDefined();
    expect(screen.getByRole('searchbox').hasAttribute('disabled')).toBe(true);
  });
});
