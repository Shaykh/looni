import { Alert, Button, List, Stack, Text } from '@mantine/core';
import { useState } from 'react';
import { messages } from '../messages/fr';
import type { Failure } from './forms';

export function FailureAlert({
  failure,
  onReload,
}: {
  failure: Failure | null;
  onReload?: () => Promise<boolean>;
}) {
  const [reloadFailed, setReloadFailed] = useState(false);
  if (!failure) {
    return null;
  }
  return (
    <Alert color="red" role="alert">
      <Stack align="flex-start" gap="xs">
        <Text size="sm">{failure.message}</Text>
        {failure.details.length > 0 ? (
          <List size="sm">
            {failure.details.map((detail) => (
              <List.Item key={detail}>{detail}</List.Item>
            ))}
          </List>
        ) : null}
        {failure.stale && onReload ? (
          <>
            <Text size="sm">{messages.common.staleHelp}</Text>
            <Button
              variant="default"
              size="xs"
              onClick={() => {
                setReloadFailed(false);
                void onReload().then((done) => setReloadFailed(!done));
              }}
            >
              {messages.common.reload}
            </Button>
            {reloadFailed ? <Text size="sm">{messages.common.reloadFailed}</Text> : null}
          </>
        ) : null}
      </Stack>
    </Alert>
  );
}
