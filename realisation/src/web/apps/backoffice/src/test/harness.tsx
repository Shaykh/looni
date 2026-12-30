import { fireEvent, render, screen } from '@testing-library/react';
import axe from 'axe-core';
import type { User as OidcUser } from 'oidc-client-ts';
import { expect, vi } from 'vitest';
import { App } from '../app/App';
import { Providers } from '../app/Providers';
import { createAuthService, type OidcManager } from '../features/auth/authService';
import type { RoleCode } from '../features/auth/roles';

export const origin = () => window.location.origin;

export const ids = {
  me: '00000000-0000-4000-8000-000000000001',
  other: '00000000-0000-4000-8000-000000000002',
  uni: '10000000-0000-4000-8000-000000000001',
  ufr: '10000000-0000-4000-8000-000000000002',
  otherUni: '10000000-0000-4000-8000-000000000003',
  assignment: '20000000-0000-4000-8000-000000000001',
  affiliation: '30000000-0000-4000-8000-000000000001',
  request: '40000000-0000-4000-8000-000000000001',
};

export function token(acr: string): string {
  return `e30.${btoa(JSON.stringify({ acr }))}.sig`;
}

function oidcUser(acr: string, state?: unknown): OidcUser {
  return { access_token: token(acr), expired: false, profile: { acr }, state } as OidcUser;
}

/** UserManager simulé : `acr` du jeton et état rendu au retour de Keycloak. */
export function fakeManager({
  acr = 'mfa',
  signedIn = true,
  state,
  callbackError = false,
}: {
  acr?: string;
  signedIn?: boolean;
  state?: { returnTo: string; elevated: boolean };
  callbackError?: boolean;
} = {}) {
  return {
    getUser: vi.fn(async () => (signedIn ? oidcUser(acr) : null)),
    signinRedirect: vi.fn<OidcManager['signinRedirect']>(async () => {}),
    signinRedirectCallback: vi.fn(async () => {
      if (callbackError) throw new Error('access_denied');
      signedIn = true;
      return oidcUser(acr, state);
    }),
    signinSilent: vi.fn(async () => null),
    signoutRedirect: vi.fn(async () => {}),
    removeUser: vi.fn(async () => {
      signedIn = false;
    }),
    metadataService: { getEndSessionEndpoint: async () => undefined },
    settings: { client_id: 'pnmt-backoffice' },
  } satisfies OidcManager;
}

export function me(role: RoleCode, scopeUnitId: string | null = null) {
  return {
    id: ids.me,
    email: 'moi@exemple.test',
    displayName: 'Compte de test',
    roles: [{ id: 'r-me', role, scopeUnitId }],
  };
}

export const nationalMe = me('national-admin');
export const institutionMe = me('institution-admin', ids.uni);

export interface Reply {
  status?: number;
  body?: unknown;
  etag?: string;
}

type Handler = Reply | ((request: { url: URL; body: unknown }) => Reply);

export interface Call {
  method: string;
  path: string;
  url: URL;
  body: unknown;
  headers: Headers;
}

export function problem(status: number, code: string, errors?: Record<string, string[]>): Reply {
  return { status, body: { type: 'about:blank', title: code, status, code, errors } };
}

/** API simulée, indexée par « MÉTHODE /chemin ». */
export function fakeApi(routes: Record<string, Handler>) {
  const calls: Call[] = [];
  const fetch = async (request: Request) => {
    const url = new URL(request.url);
    const text = await request.text();
    const body: unknown = text ? JSON.parse(text) : undefined;
    const path = url.pathname.replace('/api/backoffice/v1', '').replace('/api/public/v1', '');
    calls.push({ method: request.method, path, url, body, headers: request.headers });
    const handler = routes[`${request.method} ${path}`];
    if (!handler) {
      throw new Error(`unexpected ${request.method} ${path}`);
    }
    const reply = typeof handler === 'function' ? handler({ url, body }) : handler;
    const status = reply.status ?? 200;
    const headers: Record<string, string> = {
      'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json',
    };
    if (reply.etag) headers.ETag = reply.etag;
    return new Response(status === 204 ? null : JSON.stringify(reply.body ?? {}), {
      status,
      headers,
    });
  };
  return {
    fetch,
    calls,
    called: (method: string, path: string) =>
      calls.filter((call) => call.method === method && call.path === path),
  };
}

export function renderApp(
  path: string,
  api: ReturnType<typeof fakeApi>,
  manager: ReturnType<typeof fakeManager> = fakeManager(),
  banner?: string,
) {
  // Repris de index.html.
  document.documentElement.lang = 'fr';
  document.title = 'Back-office PNMT-CI';
  window.history.pushState(null, '', path);
  render(
    <Providers env="test" banner={banner}>
      <App auth={createAuthService(manager)} apiBaseUrl="http://api.test" fetch={api.fetch} />
    </Providers>,
  );
  return { manager };
}

export async function expectNoAxeViolation() {
  // Contrastes non calculables sous jsdom (D11).
  const result = await axe.run(document.documentElement, {
    rules: { 'color-contrast': { enabled: false } },
  });
  expect(
    result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.html).join(' | ')}`),
  ).toEqual([]);
}

export function type(label: RegExp | string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

export function click(name: RegExp | string) {
  fireEvent.click(screen.getByRole('button', { name }));
}
