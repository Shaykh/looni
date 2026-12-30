import { Alert, Button, Group, Loader, Stack, Text } from '@mantine/core';
import { ApiError } from '@pnmt/api-client';
import type { ReactNode } from 'react';
import { errorMessage } from '../api/errors';
import { messages } from '../messages/fr';

export function Loading() {
  return (
    <Group role="status">
      <Loader size="sm" aria-hidden />
      <Text>{messages.common.loading}</Text>
    </Group>
  );
}

export function LoadError({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  return (
    <Alert color="red" role="alert">
      <Stack align="flex-start" gap="xs">
        <Text>{errorMessage(error)}</Text>
        <Button variant="default" size="xs" onClick={onRetry}>
          {messages.common.retry}
        </Button>
      </Stack>
    </Alert>
  );
}

/** Accès perdu ou élément disparu : contrairement à une panne, la réponse est définitive. */
export function isGone(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 403 || error.status === 404);
}

/** Relecture en panne : les données affichées restent, avec un avertissement non bloquant. */
export function RefreshWarning({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  return (
    <Alert color="yellow" role="status" mb="sm">
      <Stack align="flex-start" gap="xs">
        <Text size="sm">
          {messages.common.refreshFailed} {errorMessage(error)}
        </Text>
        <Button variant="default" size="xs" onClick={onRetry}>
          {messages.common.retry}
        </Button>
      </Stack>
    </Alert>
  );
}

interface LoadedQuery<T> {
  data: T | undefined;
  isError: boolean;
  error: unknown;
  refetch: () => unknown;
}

/**
 * Seul point qui choisit entre chargement, erreur et contenu : une panne ne remplace l'écran qu'en l'absence de
 * données, pour ne jamais démonter un formulaire ou un dialogue en cours de saisie. Un 403 ou un 404 retire les
 * données périmées.
 */
export function Loaded<T>({
  query,
  children,
}: {
  query: LoadedQuery<T>;
  children: (data: T) => ReactNode;
}) {
  const retry = () => void query.refetch();
  if (query.data === undefined || (query.isError && isGone(query.error))) {
    return query.isError ? <LoadError error={query.error} onRetry={retry} /> : <Loading />;
  }
  return (
    <>
      {query.isError ? <RefreshWarning error={query.error} onRetry={retry} /> : null}
      {children(query.data)}
    </>
  );
}
