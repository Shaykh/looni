import { render, screen } from '@testing-library/react';
import { createMemoryRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { describe, expect, it } from 'vitest';
import { Providers } from './Providers';
import { routes } from './routes';

describe('routes', () => {
  it('shows the 404 page for an unknown route', async () => {
    const router = createMemoryRouter(routes, { initialEntries: ['/inconnue'] });

    render(
      <Providers>
        <RouterProvider router={router} />
      </Providers>,
    );

    expect(await screen.findByRole('heading', { name: 'Page introuvable' })).toBeDefined();
  });
});
