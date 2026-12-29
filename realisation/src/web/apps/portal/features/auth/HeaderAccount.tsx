'use client';

// Etat de connexion lu cote navigateur : les pages publiques sont rendues sans session.
import { Anchor, Button, Group } from '@mantine/core';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { getSession, signIn } from 'next-auth/react';
import { useEffect, useState } from 'react';
import { messages } from '../../messages/fr';
import { signOut } from './actions';
import { navigate } from './navigate';

export function HeaderAccount() {
  const pathname = usePathname();
  const [signedIn, setSignedIn] = useState<boolean>();

  useEffect(() => {
    let active = true;
    getSession()
      .catch(() => null)
      .then((session) => {
        if (active) setSignedIn(Boolean(session?.user));
      });
    return () => {
      active = false;
    };
  }, [pathname]);

  async function leave() {
    navigate(await signOut());
  }

  if (signedIn === undefined) {
    return null;
  }
  return (
    <nav aria-label={messages.accountNavigation}>
      <Group gap="xs" wrap="nowrap">
        {signedIn ? (
          <>
            <Anchor component={Link} href="/mon-compte" size="sm">
              {messages.myAccount}
            </Anchor>
            <form action={leave}>
              <Button type="submit" variant="subtle" size="compact-sm">
                {messages.signOut}
              </Button>
            </form>
          </>
        ) : (
          <>
            <Button
              variant="subtle"
              size="compact-sm"
              onClick={() => void signIn('keycloak', { callbackUrl: pathname })}
            >
              {messages.signIn}
            </Button>
            <Button
              variant="outline"
              size="compact-sm"
              onClick={() =>
                void signIn('keycloak', { callbackUrl: pathname }, { prompt: 'create' })
              }
            >
              {messages.createAccount}
            </Button>
          </>
        )}
      </Group>
    </nav>
  );
}
