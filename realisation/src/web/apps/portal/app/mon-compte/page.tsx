import { ApiError } from '@pnmt/api-client';
import { Alert, Stack, Text, Title } from '@mantine/core';
import type { Metadata } from 'next';
import { isAccessTokenFresh } from '../../auth';
import { SignInButtons } from '../../features/auth/SignInButtons';
import { readSession } from '../../features/auth/session';
import { AccountView } from '../../features/account/AccountView';
import { apiClient } from '../../features/account/api';
import { errorText } from '../../features/account/errorText';
import { messages } from '../../messages/fr';

export const metadata: Metadata = { title: messages.myAccount, robots: { index: false } };

export default async function MyAccountPage() {
  return (
    <Stack gap="lg">
      <Title order={1}>{messages.myAccount}</Title>
      {await content()}
    </Stack>
  );
}

async function content() {
  const session = await readSession();
  if (!session) {
    return signedOut(messages.signInToSeeAccount);
  }
  if (!isAccessTokenFresh(session)) {
    return failure('identity.unavailable');
  }
  const api = apiClient(session.accessToken);
  const [profile, institutions] = await Promise.all([
    api.GET('/api/public/v1/me').then(
      ({ data }) => ({ data, code: data ? undefined : 'server.error' }),
      (error: unknown) => ({ data: undefined, code: codeOf(error) }),
    ),
    apiClient()
      .GET('/api/public/v1/organizations', { params: { query: { rootsOnly: true } } })
      .then(
        ({ data }) => data?.map(({ id, name }) => ({ id, name })) ?? null,
        () => null,
      ),
  ]);
  if (profile.code === 'auth.required') {
    return signedOut(messages.sessionExpired);
  }
  return profile.data ? (
    <AccountView profile={profile.data} institutions={institutions} />
  ) : (
    failure(profile.code)
  );
}

function codeOf(error: unknown): string {
  if (!(error instanceof ApiError)) {
    return 'network';
  }
  return error.status === 401 ? 'auth.required' : error.code;
}

function signedOut(text: string) {
  return (
    <>
      <Text>{text}</Text>
      <SignInButtons callbackPath="/mon-compte" />
    </>
  );
}

function failure(code: string | undefined) {
  return (
    <Alert color="red" role="alert">
      {errorText(code)}
    </Alert>
  );
}
