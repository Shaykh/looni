import { Title } from '@mantine/core';
import type { Metadata } from 'next';
import { messages } from '../../messages/fr';

export const metadata: Metadata = { title: messages.about };

export default function AboutPage() {
  return <Title order={1}>{messages.about}</Title>;
}
