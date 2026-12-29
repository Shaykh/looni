import { Text } from '@mantine/core';
import { messages } from '../../messages/fr';
import { PageTitle } from '../../shared/PageTitle';

export function HomePage() {
  return (
    <>
      <PageTitle>{messages.title}</PageTitle>
      <Text>{messages.homeText}</Text>
    </>
  );
}
