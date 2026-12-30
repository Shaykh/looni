// @vitest-environment node
import { describe, expect, it } from 'vitest';
import { safeCallbackPath, safeRedirect } from '../features/auth/redirect';

const external = [
  'https://evil.example/x',
  '//evil.example',
  '/\\evil.example',
  '/\t/evil.example',
  '/.//evil.example',
  'javascript:alert(1)',
  'evil.example',
  '//[',
];

describe('callbackUrl', () => {
  it.each(external)('refuses the external target %j', (value) => {
    expect(safeCallbackPath(value, '/mon-compte')).toBe('/mon-compte');
  });

  it('keeps a local path with its query', () => {
    expect(safeCallbackPath('/mon-compte?x=1')).toBe('/mon-compte?x=1');
  });

  it('redirects only to the portal origin', () => {
    const base = 'https://portal.example';

    expect(safeRedirect('/mon-compte', base)).toBe(`${base}/mon-compte`);
    expect(safeRedirect(`${base}/a-propos`, base)).toBe(`${base}/a-propos`);
    expect(safeRedirect('https://evil.example', base)).toBe(base);
    expect(safeRedirect('//evil.example', base)).toBe(base);
    expect(safeRedirect('https://portal.example.evil.example', base)).toBe(base);
  });
});
