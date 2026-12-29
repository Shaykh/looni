import { DEFAULT_THEME } from '@mantine/core';
import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { PortalProvider } from '../app/PortalProvider';
import { buildAuthOptions, readAuthConfig } from '../auth';
import nextConfig from '../next.config';
import { config } from '../proxy';
import { stubEnv } from './session-env';

describe('portal settings', () => {
  it('US013_applies_the_contrasted_colors_to_the_page', () => {
    render(<PortalProvider>contenu</PortalProvider>);

    const css = [...document.querySelectorAll('style')].map((style) => style.textContent).join('');
    expect(css).toContain(`--mantine-color-error: ${DEFAULT_THEME.colors.red[9]};`);
    expect(css).toContain(`--mantine-color-dimmed: ${DEFAULT_THEME.colors.gray[7]};`);
  });

  it('refreshes the session before rendering the account page', () => {
    expect(config.matcher).toEqual(['/mon-compte/:path*']);
  });

  it('limits a session to 8 hours', () => {
    stubEnv();

    expect(buildAuthOptions(readAuthConfig()).session?.maxAge).toBe(8 * 60 * 60);
  });

  it('keeps form input out of the development logs', () => {
    expect(nextConfig.logging).toEqual({ serverFunctions: false });
  });
});
