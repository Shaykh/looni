import '@mantine/core/styles.css';

import { ColorSchemeScript, mantineHtmlProps } from '@mantine/core';
import type { Metadata } from 'next';
import type { ReactNode } from 'react';
import { messages } from '../messages/fr';
import { PortalProvider } from './PortalProvider';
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
        <PortalProvider>
          <PortalShell>{children}</PortalShell>
        </PortalProvider>
      </body>
    </html>
  );
}
