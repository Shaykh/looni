import '@mantine/core/styles.css';

import { ColorSchemeScript, mantineHtmlProps } from '@mantine/core';
import type { Metadata } from 'next';
import { connection } from 'next/server';
import type { ReactNode } from 'react';
import { messages } from '../messages/fr';
import { PortalProvider } from './PortalProvider';
import { PortalShell } from './PortalShell';

export const metadata: Metadata = {
  title: { default: messages.title, template: `%s | ${messages.brand}` },
  description: messages.description,
};

export default async function RootLayout({ children }: { children: ReactNode }) {
  // Rendu a la demande : sans cela les pages publiques seraient figees a la construction, sans le bandeau.
  await connection();
  const banner = process.env.PNMT_ENVIRONMENT_BANNER?.trim() || undefined;
  return (
    <html lang="fr" {...mantineHtmlProps}>
      <head>
        <ColorSchemeScript />
      </head>
      <body>
        <PortalProvider banner={banner}>
          <PortalShell>{children}</PortalShell>
        </PortalProvider>
      </body>
    </html>
  );
}
