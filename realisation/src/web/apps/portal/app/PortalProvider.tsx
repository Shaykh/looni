'use client';

// Composant client : le resolveur de couleurs est une fonction, non transmissible depuis le serveur.
import { MantineProvider } from '@mantine/core';
import { cssVariablesResolver, theme } from '@pnmt/ui';
import type { ReactNode } from 'react';

export function PortalProvider({ children }: { children: ReactNode }) {
  return (
    <MantineProvider theme={theme} cssVariablesResolver={cssVariablesResolver}>
      {children}
    </MantineProvider>
  );
}
