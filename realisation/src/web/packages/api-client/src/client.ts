import createClient, { type Middleware } from 'openapi-fetch';
import type { paths } from './schema';

export interface PnmtClientOptions {
  baseUrl: string;
  getAccessToken?: () => string | null | undefined | Promise<string | null | undefined>;
  /** Implementation de fetch (tests, rendu serveur). */
  fetch?: (request: Request) => Promise<Response>;
}

export interface ApiErrorDetails {
  status: number;
  code: string;
  title: string;
  errors?: Record<string, string[]>;
  traceId?: string;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly title: string;
  readonly errors?: Record<string, string[]>;
  readonly traceId?: string;

  constructor(details: ApiErrorDetails) {
    super(details.title);
    this.name = 'ApiError';
    this.status = details.status;
    this.code = details.code;
    this.title = details.title;
    this.errors = details.errors;
    this.traceId = details.traceId;
  }
}

function authMiddleware(getAccessToken: PnmtClientOptions['getAccessToken']): Middleware {
  return {
    async onRequest({ request }) {
      const token = await getAccessToken?.();
      if (token) {
        request.headers.set('Authorization', `Bearer ${token}`);
      }
      return request;
    },
  };
}

const problemMiddleware: Middleware = {
  async onResponse({ response }) {
    const contentType = response.headers.get('Content-Type') ?? '';
    if (response.ok || !contentType.includes('application/problem+json')) {
      return undefined;
    }

    // Un corps illisible ou incomplet ne doit pas masquer le statut HTTP.
    const problem = (await response
      .clone()
      .json()
      .catch(() => null)) as Partial<ApiErrorDetails> | null;

    throw new ApiError({
      status: response.status,
      code: problem?.code ?? 'server.error',
      title: problem?.title ?? response.statusText,
      errors: problem?.errors,
      traceId: problem?.traceId,
    });
  },
};

export function createPnmtClient({ baseUrl, getAccessToken, fetch }: PnmtClientOptions) {
  const client = createClient<paths>({ baseUrl, fetch });
  client.use(authMiddleware(getAccessToken), problemMiddleware);
  return client;
}
