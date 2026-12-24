import { Anchor, Stack, Text, Title } from '@mantine/core';
import { Link } from 'react-router';
import { messages } from '../../messages/fr';

export function NotFoundPage() {
  return (
    <Stack>
      <Title order={1}>{messages.notFoundTitle}</Title>
      <Text>{messages.notFoundText}</Text>
      <Anchor component={Link} to="/">
        {messages.backHome}
      </Anchor>
    </Stack>
  );
}
