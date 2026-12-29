'use client';

// Composant client : Anchor recoit le composant Link en prop, ce qu'un composant serveur ne peut pas faire.
import { Anchor, Group } from '@mantine/core';
import { AppShellLayout } from '@pnmt/ui';
import Link from 'next/link';
import type { ReactNode } from 'react';
import { HeaderAccount } from '../features/auth/HeaderAccount';
import { messages } from '../messages/fr';

export function PortalShell({ children }: { children: ReactNode }) {
  return (
    <AppShellLayout
      header={
        <Group component="span" gap="sm" wrap="nowrap">
          <Anchor component={Link} href="/" fw={700}>
            {messages.brand}
          </Anchor>
          <HeaderAccount />
        </Group>
      }
      footer={
        <nav aria-label={messages.footerNavigation}>
          <Anchor component={Link} href="/a-propos" mr="lg">
            {messages.about}
          </Anchor>
          <Anchor component={Link} href="/mentions-legales">
            {messages.legalNotice}
          </Anchor>
        </nav>
      }
    >
      {children}
    </AppShellLayout>
  );
}
