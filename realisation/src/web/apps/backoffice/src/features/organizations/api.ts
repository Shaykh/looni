import { useQueryClient } from '@tanstack/react-query';

/** Après une écriture : arbre, listes de choix, détail et historique. */
export function useInvalidateUnits() {
  const client = useQueryClient();
  return () =>
    Promise.all(
      ['units', 'unit', 'history', 'settings'].map((key) =>
        client.invalidateQueries({ queryKey: [key] }),
      ),
    );
}
