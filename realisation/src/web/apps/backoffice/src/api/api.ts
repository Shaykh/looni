import { ApiError, createPnmtClient } from '@pnmt/api-client';
import { createContext, useContext } from 'react';

export type Api = ReturnType<typeof createPnmtClient>;

export const ApiContext = createContext<Api | null>(null);

export function useApi(): Api {
  const api = useContext(ApiContext);
  if (!api) {
    throw new Error('ApiContext missing');
  }
  return api;
}

const codeByStatus: Record<number, string> = {
  401: 'auth.required',
  403: 'access.denied',
  503: 'identity.unavailable',
};

/** Les réponses problem+json lèvent déjà ; les autres échecs (proxy) sont normalisés ici. */
export function unwrap<T>(result: { data?: T; response: Response }): T {
  const { response, data } = result;
  if (!response.ok) {
    throw new ApiError({
      status: response.status,
      code: codeByStatus[response.status] ?? 'server.error',
      title: response.statusText,
    });
  }
  return data as T;
}

export interface Tagged<T> {
  data: T;
  etag: string;
}

export function tagged<T>(result: { data?: T; response: Response }): Tagged<T> {
  const data = unwrap(result);
  return { data, etag: result.response.headers.get('ETag') ?? '' };
}
