import { Anchor, Stack, Text } from '@mantine/core';
import { Link } from 'react-router';
import { messages } from '../../messages/fr';
import { PageTitle } from '../../shared/PageTitle';

export function NotFoundPage() {
  return (
    <Stack>
      <PageTitle>{messages.notFoundTitle}</PageTitle>
      <Text>{messages.notFoundText}</Text>
      <Anchor component={Link} to="/">
        {messages.backHome}
      </Anchor>
    </Stack>
  );
}
