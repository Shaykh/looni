import { ApiError, createPnmtClient } from '@pnmt/api-client';
import { Button, Container, Group, Loader, Stack, Text, Title } from '@mantine/core';
import { EnvironmentBanner } from '@pnmt/ui';
import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { ApiContext, unwrap } from '../../api/api';
import { errorMessage } from '../../api/errors';
import { messages } from '../../messages/fr';
import type { AuthService } from './authService';
import { hasSensitiveRole, type MyProfile } from './roles';
import { createSession, SessionContext } from './session';

type GateState =
  | { kind: 'loading' }
  | { kind: 'ready'; me: MyProfile }
  | { kind: 'noAccess' }
  | { kind: 'error'; message: string };

const reauthKey = 'pnmt.reauthAt';
const reauthDelayMs = 60_000;

/** Une seule relance automatique par minute : jamais de boucle de redirection. */
function mayReauthenticate(): boolean {
  const last = Number(window.sessionStorage.getItem(reauthKey) ?? 0);
  if (Date.now() - last < reauthDelayMs) {
    return false;
  }
  window.sessionStorage.setItem(reauthKey, String(Date.now()));
  return true;
}

function currentPath() {
  return window.location.pathname + window.location.search + window.location.hash;
}

export interface AuthGateProps {
  auth: AuthService;
  apiBaseUrl: string;
  fetch?: (request: Request) => Promise<Response>;
  children: ReactNode;
}

export function AuthGate({ auth, apiBaseUrl, fetch, children }: AuthGateProps) {
  const [state, setState] = useState<GateState>({ kind: 'loading' });
  const started = useRef(false);

  const api = useMemo(
    () =>
      createPnmtClient({ baseUrl: apiBaseUrl, getAccessToken: () => auth.getAccessToken(), fetch }),
    [apiBaseUrl, auth, fetch],
  );

  const redirect = useCallback(
    async (returnTo: string, mfa: boolean) => {
      try {
        await auth.login(returnTo, { mfa });
      } catch {
        setState({ kind: 'error', message: messages.auth.unreachable });
      }
    },
    [auth],
  );

  const [queryClient] = useState(() => {
    // 401 et second facteur manquant survenus en cours de session.
    const onError = async (error: unknown) => {
      if (!(error instanceof ApiError)) {
        return;
      }
      const mfa = error.code === 'auth.mfa-required';
      if (error.status !== 401 && !mfa) {
        return;
      }
      if (mfa && (await auth.getAcr()) === 'mfa') {
        return;
      }
      if (mayReauthenticate()) {
        await redirect(currentPath(), mfa);
      } else {
        setState({
          kind: 'error',
          message: mfa ? messages.auth.mfaFailed : messages.auth.refused,
        });
      }
    };
    return new QueryClient({
      queryCache: new QueryCache({ onError: (error) => void onError(error) }),
      mutationCache: new MutationCache({ onError: (error) => void onError(error) }),
      defaultOptions: {
        queries: {
          staleTime: 30_000,
          retry: (count, error) => !(error instanceof ApiError) && count < 1,
        },
      },
    });
  });

  const start = useCallback(async () => {
    setState({ kind: 'loading' });
    const result = await auth.start();
    if (result.kind === 'redirecting') {
      return;
    }
    if (result.kind === 'error') {
      setState({
        kind: 'error',
        message: result.reason === 'callback' ? messages.auth.callback : messages.auth.unreachable,
      });
      return;
    }
    window.history.replaceState(null, '', result.returnTo);
    try {
      const me = unwrap(await api.GET('/api/public/v1/me'));
      // D1 : élévation avant tout écran.
      if (hasSensitiveRole(me) && (await auth.getAcr()) !== 'mfa') {
        if (result.elevated) {
          setState({ kind: 'error', message: messages.auth.mfaFailed });
        } else {
          await redirect(result.returnTo, true);
        }
        return;
      }
      setState(hasSensitiveRole(me) ? { kind: 'ready', me } : { kind: 'noAccess' });
    } catch (error) {
      const refused = error instanceof ApiError && error.status === 401;
      setState({ kind: 'error', message: refused ? messages.auth.refused : errorMessage(error) });
    }
  }, [api, auth, redirect]);

  // Aucune exception du démarrage ne doit laisser « Connexion en cours ».
  const load = useCallback(
    () => start().catch(() => setState({ kind: 'error', message: messages.auth.unreachable })),
    [start],
  );

  useEffect(() => {
    // Le retour de Keycloak ne se traite qu'une fois (StrictMode exécute les effets deux fois).
    if (!started.current) {
      started.current = true;
      void load();
    }
  }, [load]);

  const logout = useCallback(() => {
    auth.logout().catch(() => setState({ kind: 'error', message: messages.auth.unreachable }));
  }, [auth]);

  if (state.kind === 'ready') {
    return (
      <ApiContext.Provider value={api}>
        <QueryClientProvider client={queryClient}>
          <SessionContext.Provider value={createSession(state.me, logout)}>
            {children}
          </SessionContext.Provider>
        </QueryClientProvider>
      </ApiContext.Provider>
    );
  }

  return (
    <Container component="main" size="sm" py="xl">
      <EnvironmentBanner />
      {state.kind === 'loading' ? (
        <Group role="status">
          <Loader size="sm" aria-hidden />
          <Text>{messages.auth.loading}</Text>
        </Group>
      ) : (
        <Stack>
          <Title order={1}>
            {state.kind === 'noAccess' ? messages.auth.noAccessTitle : messages.auth.errorTitle}
          </Title>
          <Text role="alert">
            {state.kind === 'noAccess' ? messages.auth.noAccessText : state.message}
          </Text>
          <Group>
            {state.kind === 'error' ? (
              <Button onClick={() => void redirect('/', false)}>{messages.auth.retry}</Button>
            ) : null}
            <Button variant="default" onClick={logout}>
              {messages.auth.logout}
            </Button>
          </Group>
        </Stack>
      )}
    </Container>
  );
}
