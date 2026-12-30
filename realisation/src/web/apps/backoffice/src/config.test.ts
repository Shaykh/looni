import { describe, expect, it, vi } from 'vitest';
import { loadConfig } from './config';

const valid = {
  apiBaseUrl: 'https://api.test/',
  oidcAuthority: 'https://id.test/realms/pnmt',
  oidcClientId: 'pnmt-backoffice',
};

describe('loadConfig', () => {
  it('reads /config.json without cache', async () => {
    const fetch = vi.fn(async () => Response.json(valid));

    const config = await loadConfig(fetch);

    expect(fetch).toHaveBeenCalledWith('/config.json', { cache: 'no-store' });
    expect(config.apiBaseUrl).toBe('https://api.test');
  });

  it('has no environment banner unless the environment provides one', async () => {
    const load = (value: object) => loadConfig(async () => Response.json(value));

    expect((await load(valid)).environmentBanner).toBeUndefined();
    expect((await load({ ...valid, environmentBanner: ' Recette ' })).environmentBanner).toBe(
      'Recette',
    );
  });

  it.each([
    { ...valid, apiBaseUrl: 'javascript:alert(1)' },
    { ...valid, oidcClientId: '' },
    {},
    { ...valid, environmentBanner: '  ' },
    { ...valid, environmentBanner: 'x'.repeat(201) },
    { ...valid, environmentBanner: true },
  ])('rejects an invalid configuration', async (value) => {
    await expect(loadConfig(async () => Response.json(value))).rejects.toThrow();
  });
});
