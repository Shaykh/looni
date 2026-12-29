import { Anchor, Button, Group, Text, VisuallyHidden } from '@mantine/core';
import { AppShellLayout } from '@pnmt/ui';
import { NavLink, Outlet } from 'react-router';
import { useSession } from '../features/auth/session';
import { messages } from '../messages/fr';
import { AnnouncerProvider } from '../shared/Announcer';
import { PageTitle } from '../shared/PageTitle';

export function RootLayout() {
  const { me, isAdmin, logout } = useSession();
  const links = [
    { to: '/', label: messages.nav.home, show: true },
    { to: '/referentiel', label: messages.nav.organizations, show: true },
    { to: '/referentiel/disciplines', label: messages.nav.disciplines, show: true },
    { to: '/utilisateurs', label: messages.nav.users, show: isAdmin },
    { to: '/demandes-affiliation', label: messages.nav.affiliationRequests, show: isAdmin },
  ];

  return (
    <AppShellLayout header={messages.title}>
      <nav aria-label={messages.nav.label}>
        <Group gap="md" mb="sm">
          {links
            .filter((link) => link.show)
            .map((link) => (
              <Anchor key={link.to} component={NavLink} to={link.to} end>
                {link.label}
              </Anchor>
            ))}
        </Group>
      </nav>
      <Group justify="space-between" mb="md" gap="xs">
        <Text size="sm">
          <VisuallyHidden>{messages.nav.signedInAs} </VisuallyHidden>
          {me.displayName}
        </Text>
        <Button variant="default" size="xs" onClick={logout}>
          {messages.auth.logout}
        </Button>
      </Group>
      <AnnouncerProvider>
        <Outlet />
      </AnnouncerProvider>
    </AppShellLayout>
  );
}

/** Confort d'affichage seulement : l'API reste seule juge. */
export function AdminOnly() {
  const { isAdmin } = useSession();
  return isAdmin ? (
    <Outlet />
  ) : (
    <>
      <PageTitle>{messages.auth.forbiddenTitle}</PageTitle>
      <Text>{messages.auth.forbiddenText}</Text>
    </>
  );
}
