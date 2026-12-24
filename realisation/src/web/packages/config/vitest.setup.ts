import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

// Mantine interroge matchMedia, absent de jsdom (rien a faire en environnement node).
if (typeof window !== 'undefined') {
  window.matchMedia ??= (query: string) =>
    ({
      matches: false,
      media: query,
      onchange: null,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
    }) as MediaQueryList;
}

afterEach(cleanup);
