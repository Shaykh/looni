// Lecture de la session cote serveur uniquement (Server Components et Server Actions).
import { cookies, headers } from 'next/headers';
import { getToken, type JWT } from 'next-auth/jwt';
import { isSecureCookie, sessionCookieName } from '../../auth';

export async function readSession(): Promise<JWT | null> {
  const store = await cookies();
  // Sans cookie, aucune configuration n'est necessaire.
  if (!store.getAll().some((cookie) => cookie.name.startsWith(sessionCookieName()))) {
    return null;
  }
  return getToken({
    req: { cookies: store, headers: await headers() } as unknown as Parameters<
      typeof getToken
    >[0]['req'],
    secureCookie: isSecureCookie(),
    cookieName: sessionCookieName(),
  });
}
