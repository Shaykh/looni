import { MantineProvider } from '@mantine/core';
import { EnvironmentBannerProvider } from '@pnmt/ui';
import { render, screen } from '@testing-library/react';
import axe from 'axe-core';
import type { ReactElement, ReactNode } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import RootLayout from '../app/layout';
import { PortalShell } from '../app/PortalShell';

vi.mock('next/server', () => ({ connection: vi.fn(async () => {}) }));
vi.mock('next/navigation', () => ({ usePathname: () => '/connexion' }));
vi.mock('next-auth/react', () => ({
  signIn: vi.fn(),
  getSession: vi.fn(async () => null),
}));
vi.mock('../features/auth/actions', () => ({ signOut: vi.fn() }));

const text = 'Environnement de recette : données fictives uniquement';
afterEach(() => vi.unstubAllEnvs());

const show = (banner: string | undefined, node: ReactNode) =>
  render(
    <MantineProvider>
      <EnvironmentBannerProvider text={banner}>{node}</EnvironmentBannerProvider>
    </MantineProvider>,
  );

// Banniere transmise par la mise en page racine au fournisseur, sans rendre le document entier.
async function bannerOfLayout() {
  const html = (await RootLayout({ children: null })) as ReactElement<{ children: ReactNode[] }>;
  const body = html.props.children[1] as ReactElement<{ children: ReactElement }>;
  return (body.props.children.props as { banner?: string }).banner;
}

describe('environment banner', () => {
  it('is read from the environment at request time', async () => {
    vi.stubEnv('PNMT_ENVIRONMENT_BANNER', `  ${text}  `);
    expect(await bannerOfLayout()).toBe(text);

    vi.stubEnv('PNMT_ENVIRONMENT_BANNER', 'Autre environnement');
    expect(await bannerOfLayout()).toBe('Autre environnement');
  });

  it.each([undefined, '', '   '])('is absent by default (%#)', async (value) => {
    vi.stubEnv('PNMT_ENVIRONMENT_BANNER', value);
    expect(await bannerOfLayout()).toBeUndefined();
  });

  it('is part of the main content, readable and never focusable', async () => {
    const { container } = show(text, <PortalShell>contenu</PortalShell>);

    const note = screen.getByRole('note');
    expect(note.textContent).toBe(text);
    expect(screen.getByRole('main').contains(note)).toBe(true);
    expect(note.hasAttribute('tabindex')).toBe(false);
    expect(note.getAttribute('aria-hidden')).toBeNull();
    // Le contraste est verifie dans packages/ui (jsdom ne le calcule pas).
    const result = await axe.run(container, {
      rules: { 'color-contrast': { enabled: false }, region: { enabled: false } },
    });
    expect(result.violations.map((violation) => violation.id)).toEqual([]);
  });

  it('renders nothing without a text', () => {
    show(undefined, <PortalShell>contenu</PortalShell>);

    expect(screen.queryByRole('note')).toBeNull();
  });
});
