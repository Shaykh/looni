// @vitest-environment node
import { afterEach, describe, expect, it, vi } from 'vitest';
import robots from '../app/robots';

describe('robots.txt', () => {
  afterEach(() => vi.unstubAllEnvs());

  it.each([undefined, '', 'false', 'TRUE', '1'])(
    'disallows indexing when PNMT_INDEXING_ENABLED is %j',
    (value) => {
      vi.stubEnv('PNMT_INDEXING_ENABLED', value);

      expect(robots().rules).toEqual({ userAgent: '*', disallow: '/' });
    },
  );

  it('allows indexing only when PNMT_INDEXING_ENABLED is "true"', () => {
    vi.stubEnv('PNMT_INDEXING_ENABLED', 'true');

    expect(robots().rules).toEqual({ userAgent: '*', allow: '/' });
  });
});
