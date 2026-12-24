import { describe, expect, it } from 'vitest';
import { ApiError, createPnmtClient } from './client';

const baseUrl = 'http://api.test';

function problemResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });
}

describe('createPnmtClient', () => {
  it('turns a 422 problem+json response into an ApiError', async () => {
    const client = createPnmtClient({
      baseUrl,
      fetch: async () =>
        problemResponse(422, {
          type: 'about:blank',
          title: 'Données invalides',
          status: 422,
          code: 'validation.failed',
          errors: { title: ['Obligatoire'] },
          traceId: 'trace-1',
        }),
    });

    const error = await client.GET('/api/public/v1/me').then(
      () => undefined,
      (reason: unknown) => reason,
    );

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({
      status: 422,
      code: 'validation.failed',
      title: 'Données invalides',
      errors: { title: ['Obligatoire'] },
      traceId: 'trace-1',
    });
  });

  it('adds the Authorization header only when a token is provided', async () => {
    const headers: (string | null)[] = [];
    const fetch = async (request: Request) => {
      headers.push(request.headers.get('Authorization'));
      return Response.json({});
    };

    await createPnmtClient({ baseUrl, fetch, getAccessToken: () => 'abc' }).GET(
      '/api/public/v1/me',
    );
    await createPnmtClient({ baseUrl, fetch, getAccessToken: () => undefined }).GET(
      '/api/public/v1/me',
    );
    await createPnmtClient({ baseUrl, fetch }).GET('/api/public/v1/me');

    expect(headers).toEqual(['Bearer abc', null, null]);
  });
});
