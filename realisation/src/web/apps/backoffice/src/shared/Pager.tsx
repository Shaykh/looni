import { Button, Group, Text } from '@mantine/core';
import { useEffect } from 'react';
import { messages } from '../messages/fr';

export function Pager({
  page,
  pageSize,
  totalItems,
  onChange,
}: {
  page: number;
  pageSize: number;
  totalItems: number;
  onChange: (page: number) => void;
}) {
  const pages = Math.max(1, Math.ceil(totalItems / pageSize));
  return (
    <nav aria-label={messages.common.pagination}>
      <Group>
        <Button variant="default" size="xs" disabled={page <= 1} onClick={() => onChange(page - 1)}>
          {messages.common.previous}
        </Button>
        <Text size="sm" aria-live="polite">
          {messages.common.pageOf(page, pages, totalItems)}
        </Text>
        <Button
          variant="default"
          size="xs"
          disabled={page >= pages}
          onClick={() => onChange(page + 1)}
        >
          {messages.common.next}
        </Button>
      </Group>
    </nav>
  );
}

/** Page devenue vide alors qu'il reste des éléments : retour à la dernière page existante. */
export function useClampPage(
  data: { items: unknown[]; pageSize: number; totalItems: number } | undefined,
  page: number,
  onChange: (page: number) => void,
) {
  const last = data ? Math.ceil(data.totalItems / data.pageSize) : 0;
  const beyond = data?.items.length === 0 && last > 0 && page > last;
  useEffect(() => {
    if (beyond) onChange(last);
  });
}
