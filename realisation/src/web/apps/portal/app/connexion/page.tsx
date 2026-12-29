import { Alert, Stack, Text, Title } from '@mantine/core';
import type { Metadata } from 'next';
import { safeCallbackPath } from '../../features/auth/redirect';
import { SignInButtons } from '../../features/auth/SignInButtons';
import { messages } from '../../messages/fr';

export const metadata: Metadata = { title: messages.signIn, robots: { index: false } };

export default async function SignInPage({
  searchParams,
}: {
  searchParams: Promise<{ callbackUrl?: string | string[]; error?: string | string[] }>;
}) {
  const { callbackUrl, error } = await searchParams;
  return (
    <Stack gap="lg">
      <Title order={1}>{messages.signIn}</Title>
      {error ? (
        <Alert color="red" role="alert">
          {messages.signInFailed}
        </Alert>
      ) : null}
      <Text>{messages.signInIntro}</Text>
      <SignInButtons callbackPath={relativePath(callbackUrl)} />
    </Stack>
  );
}

// next-auth transmet une adresse absolue du portail : seul son chemin est conserve.
function relativePath(value: string | string[] | undefined): string {
  const portal = process.env.NEXTAUTH_URL;
  if (typeof value === 'string' && portal && URL.canParse(value)) {
    const url = new URL(value);
    if (url.origin === new URL(portal).origin) {
      return safeCallbackPath(`${url.pathname}${url.search}`, '/mon-compte');
    }
  }
  return safeCallbackPath(value, '/mon-compte');
}
