'use client';

// Composant client : le resolveur de couleurs est une fonction, non transmissible depuis le serveur.
import { MantineProvider } from '@mantine/core';
import { cssVariablesResolver, EnvironmentBannerProvider, theme } from '@pnmt/ui';
import type { ReactNode } from 'react';

export function PortalProvider({ banner, children }: { banner?: string; children: ReactNode }) {
  return (
    <MantineProvider theme={theme} cssVariablesResolver={cssVariablesResolver}>
      <EnvironmentBannerProvider text={banner}>{children}</EnvironmentBannerProvider>
    </MantineProvider>
  );
}
