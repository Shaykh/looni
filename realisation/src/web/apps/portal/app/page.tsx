import { Stack, TextInput, Title } from '@mantine/core';
import { messages } from '../messages/fr';

export default function HomePage() {
  return (
    <Stack gap="lg">
      <Title order={1}>{messages.title}</Title>
      <TextInput
        type="search"
        label={messages.searchLabel}
        description={messages.searchComingSoon}
        placeholder={messages.searchPlaceholder}
        disabled
      />
    </Stack>
  );
}
