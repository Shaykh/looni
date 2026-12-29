import { vi } from 'vitest';

export const env = {
  NEXTAUTH_URL: 'http://localhost:3000',
  NEXTAUTH_SECRET: 'test-secret-test-secret-test-secret-0',
  PNMT_KEYCLOAK_ISSUER: 'http://kc.example/realms/pnmt',
  PNMT_KEYCLOAK_INTERNAL_URL: 'http://keycloak:8080/realms/pnmt',
  PNMT_PORTAL_CLIENT_SECRET: 'client-secret-value',
  PNMT_API_BASE_URL: 'http://api.example',
};

export function stubEnv() {
  for (const [name, value] of Object.entries(env)) vi.stubEnv(name, value);
}

export const now = () => Math.floor(Date.now() / 1000);

export const session = (expiresIn: number) => ({
  sub: 'u1',
  name: 'Awa Test',
  accessToken: 'SENTINEL-ACCESS',
  refreshToken: 'SENTINEL-REFRESH',
  accessTokenExpires: now() + expiresIn,
});
