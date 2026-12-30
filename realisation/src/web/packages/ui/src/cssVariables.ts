import type { CSSVariablesResolver } from '@mantine/core';

// Texte secondaire et messages d'erreur : les gris et rouge par défaut sont sous 4,5:1 (RGAA).
// Fonction : elle ne passe pas d'un composant serveur à un composant client.
export const cssVariablesResolver: CSSVariablesResolver = (theme) => ({
  variables: {},
  light: {
    '--mantine-color-dimmed': theme.colors.gray[7],
    '--mantine-color-error': theme.colors.red[9],
  },
  dark: {},
});
