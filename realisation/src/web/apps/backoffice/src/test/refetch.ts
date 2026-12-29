import { focusManager } from '@tanstack/react-query';
import { vi } from 'vitest';

/** Retour sur l'onglet plus de 30 s après la lecture : les données sont relues en arrière-plan. */
export function backgroundRefetch() {
  const later = Date.now() + 60_000;
  vi.spyOn(Date, 'now').mockReturnValue(later);
  focusManager.setFocused(false);
  focusManager.setFocused(true);
}
