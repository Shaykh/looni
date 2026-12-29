'use client';

import { Alert, Anchor } from '@mantine/core';
import { messages } from '../../messages/fr';
import { errorText } from './errorText';
import type { ActionResult } from './schemas';

/** Annonce le resultat d'un envoi ; la region reste presente pour les lecteurs d'ecran. */
export function FormStatus({ result, success }: { result?: ActionResult; success: string }) {
  return (
    <>
      <div role="status">{result?.ok ? <Alert color="pnmt">{success}</Alert> : null}</div>
      {result && !result.ok && result.code !== 'auth.required' ? (
        <Alert color="red" role="alert">
          {errorText(result.code)}
        </Alert>
      ) : null}
      {/* Nouvel onglet : la saisie reste dans celui-ci, sans passer par une URL ni un stockage. */}
      {result?.code === 'auth.required' ? (
        <Alert color="red" role="alert">
          {messages.sessionExpiredInForm}{' '}
          <Anchor
            href="/connexion?callbackUrl=%2Fmon-compte"
            target="_blank"
            rel="noopener"
            inherit
            c="var(--mantine-color-black)"
            underline="always"
          >
            {messages.signInAgain}
          </Anchor>
        </Alert>
      ) : null}
    </>
  );
}
