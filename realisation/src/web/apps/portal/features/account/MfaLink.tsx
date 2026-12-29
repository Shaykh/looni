'use client';

import { Button } from '@mantine/core';
import { signIn } from 'next-auth/react';
import { messages } from '../../messages/fr';

// Action initiee par l'application (AIA) : Keycloak propose l'enrolement TOTP, que l'on peut annuler.
export function MfaLink() {
  return (
    <Button
      variant="outline"
      w="fit-content"
      onClick={() =>
        void signIn('keycloak', { callbackUrl: '/mon-compte' }, { kc_action: 'CONFIGURE_TOTP' })
      }
    >
      {messages.enableMfa}
    </Button>
  );
}
