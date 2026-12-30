'use client';

import { Text } from '@mantine/core';
import { createContext, useContext, type ReactNode } from 'react';

// Contraste 12:1, verifie par contrast.test.ts ; identique en theme clair et sombre.
export const bannerColors = { background: '#fff3bf', text: '#3b2a00', border: '#8a6100' };

const BannerText = createContext<string | undefined>(undefined);

/** Texte propre a l'environnement (recette) ; sans texte, rien n'est affiche. */
export function EnvironmentBannerProvider({
  text,
  children,
}: {
  text: string | undefined;
  children: ReactNode;
}) {
  return <BannerText.Provider value={text}>{children}</BannerText.Provider>;
}

/** Dans le flux de la page : ne masque ni l'entete ni l'element qui a le focus. */
export function EnvironmentBanner() {
  const text = useContext(BannerText);
  return text ? (
    <Text
      role="note"
      size="sm"
      fw={700}
      ta="center"
      p="xs"
      mb="md"
      style={{
        backgroundColor: bannerColors.background,
        color: bannerColors.text,
        border: `1px solid ${bannerColors.border}`,
        overflowWrap: 'anywhere',
      }}
    >
      {text}
    </Text>
  ) : null;
}
