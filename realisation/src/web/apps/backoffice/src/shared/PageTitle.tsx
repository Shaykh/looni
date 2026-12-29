import { Title } from '@mantine/core';
import { useEffect, useRef } from 'react';
import { messages } from '../messages/fr';

/**
 * Titre de page : reçoit le focus à l'arrivée sur l'écran. `section` remplace le titre dans celui du document
 * quand il porte un nom de personne.
 */
export function PageTitle({ children, section }: { children: string; section?: string }) {
  const ref = useRef<HTMLHeadingElement>(null);
  const title = section ?? children;

  useEffect(() => {
    ref.current?.focus();
  }, []);

  useEffect(() => {
    document.title = title === messages.title ? title : `${title} – ${messages.title}`;
  }, [title]);

  return (
    <Title order={1} ref={ref} tabIndex={-1} mb="md">
      {children}
    </Title>
  );
}
