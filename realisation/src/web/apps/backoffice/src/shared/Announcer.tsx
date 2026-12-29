import { Text } from '@mantine/core';
import { createContext, useContext, useState, type ReactNode } from 'react';
import { useLocation } from 'react-router';

const AnnouncerContext = createContext<(message: string) => void>(() => {});

export function useAnnounce() {
  return useContext(AnnouncerContext);
}

/** Zone d'annonce des succès, présente en permanence pour être lue par les lecteurs d'écran. */
export function AnnouncerProvider({ children }: { children: ReactNode }) {
  const { pathname } = useLocation();
  const [notice, setNotice] = useState({ message: '', pathname });
  const announce = (message: string) => setNotice({ message, pathname: window.location.pathname });

  return (
    <AnnouncerContext.Provider value={announce}>
      <Text role="status" c="pnmt.9" fw={600} mb="xs">
        {notice.pathname === pathname ? notice.message : ''}
      </Text>
      {children}
    </AnnouncerContext.Provider>
  );
}
