import { Title } from '@mantine/core';
import { messages } from '../../messages/fr';

export function HomePage() {
  return <Title order={1}>{messages.title}</Title>;
}
