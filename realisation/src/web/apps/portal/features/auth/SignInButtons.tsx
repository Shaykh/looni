'use client';

import { Button, Group } from '@mantine/core';
import { signIn } from 'next-auth/react';
import { messages } from '../../messages/fr';
import { safeCallbackPath } from './redirect';

export function SignInButtons({ callbackPath }: { callbackPath: string }) {
  const callbackUrl = safeCallbackPath(callbackPath);
  return (
    <Group>
      <Button onClick={() => void signIn('keycloak', { callbackUrl })}>{messages.signIn}</Button>
      {/* prompt=create : formulaire d'inscription Keycloak, avec le meme state et PKCE. */}
      <Button
        variant="outline"
        onClick={() => void signIn('keycloak', { callbackUrl }, { prompt: 'create' })}
      >
        {messages.createAccount}
      </Button>
    </Group>
  );
}
