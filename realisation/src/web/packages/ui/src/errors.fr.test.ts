import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { errorMessagesFr } from './errors.fr';

const guide = readFileSync(
  new URL('../../../../../../PNMT-CI-Guide-Conception-Technique.md', import.meta.url),
  'utf8',
);

// Codes du tableau de la section A7 du Guide (source de reference).
function catalogueCodes(): string[] {
  const section = guide.split(/^## A7\./m)[1]?.split(/^## /m)[0] ?? '';
  return [...section.matchAll(/^\| `([a-z0-9.-]+)` \|/gm)].map((match) => match[1] as string);
}

describe('errorMessagesFr', () => {
  it('has a non-empty label for every code of the A7 catalogue', () => {
    const codes = catalogueCodes();
    const messages: Record<string, string> = errorMessagesFr;

    expect(codes.length).toBeGreaterThan(0);
    for (const code of codes) {
      expect(messages[code]?.trim(), code).toBeTruthy();
    }
  });

  it('has no code absent from the A7 catalogue', () => {
    expect(Object.keys(errorMessagesFr).sort()).toEqual(catalogueCodes().sort());
  });
});
