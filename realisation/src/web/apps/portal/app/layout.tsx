import '@mantine/core/styles.css';

import { ColorSchemeScript, MantineProvider, mantineHtmlProps } from '@mantine/core';
import { theme } from '@pnmt/ui';
import type { Metadata } from 'next';
import type { ReactNode } from 'react';
import { messages } from '../messages/fr';
import { PortalShell } from './PortalShell';

export const metadata: Metadata = {
  title: { default: messages.title, template: `%s | ${messages.brand}` },
  description: messages.description,
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="fr" {...mantineHtmlProps}>
      <head>
        <ColorSchemeScript />
      </head>
      <body>
        <MantineProvider theme={theme}>
          <PortalShell>{children}</PortalShell>
        </MantineProvider>
      </body>
    </html>
  );
}
