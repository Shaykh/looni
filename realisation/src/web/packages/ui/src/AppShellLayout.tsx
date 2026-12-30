'use client';

import { AppShell, Container, Group, Text } from '@mantine/core';
import type { ReactNode } from 'react';
import { EnvironmentBanner } from './EnvironmentBanner';

export interface AppShellLayoutProps {
  header: ReactNode;
  footer?: ReactNode;
  children: ReactNode;
}

export function AppShellLayout({ header, footer, children }: AppShellLayoutProps) {
  return (
    <AppShell header={{ height: 60 }} footer={footer ? { height: 60 } : undefined} padding="md">
      <AppShell.Header>
        <Group h="100%" px="md">
          <Text component="div" fw={700}>
            {header}
          </Text>
        </Group>
      </AppShell.Header>
      <AppShell.Main>
        <Container size="md">
          <EnvironmentBanner />
          {children}
        </Container>
      </AppShell.Main>
      {footer ? (
        <AppShell.Footer>
          <Group h="100%" px="md" gap="lg">
            {footer}
          </Group>
        </AppShell.Footer>
      ) : null}
    </AppShell>
  );
}
