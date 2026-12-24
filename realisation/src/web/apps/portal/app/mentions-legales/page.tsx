import { Title } from '@mantine/core';
import type { Metadata } from 'next';
import { messages } from '../../messages/fr';

export const metadata: Metadata = { title: messages.legalNotice };

export default function LegalNoticePage() {
  return <Title order={1}>{messages.legalNotice}</Title>;
}
