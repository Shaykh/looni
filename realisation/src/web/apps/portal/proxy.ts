// Rafraichissement de la session avant le rendu : un composant serveur ne peut pas ecrire de cookie.
import { NextResponse, type NextRequest } from 'next/server';
import { getToken } from 'next-auth/jwt';
import {
  isSessionCookie,
  needsRefresh,
  readAuthConfig,
  refreshSession,
  sessionCookieChunks,
  sessionCookieName,
  sessionCookieOptions,
  isSecureCookie,
} from './auth';

export async function proxy(request: NextRequest) {
  const existing = request.cookies
    .getAll()
    .map((cookie) => cookie.name)
    .filter(isSessionCookie);
  if (existing.length === 0) {
    return NextResponse.next();
  }

  const config = readAuthConfig();
  const token = await getToken({
    req: request,
    secret: config.secret,
    secureCookie: isSecureCookie(),
    cookieName: sessionCookieName(),
  });
  if (token && !needsRefresh(token)) {
    return NextResponse.next();
  }

  const result = token ? await refreshSession(token, config) : { kind: 'rejected' as const };
  if (result.kind === 'unavailable') {
    // Panne passagere : la session est conservee, la page annonce l'indisponibilite.
    return NextResponse.next();
  }

  // Envoi d'un formulaire : effacer les cookies ferait re-rendre la page et perdrait la saisie. L'action
  // constate elle-meme le refus ; les cookies sont effaces au prochain affichage.
  if (result.kind === 'rejected' && request.headers.has('next-action')) {
    return NextResponse.next();
  }

  const chunks = result.kind === 'refreshed' ? await sessionCookieChunks(result.token, config) : [];
  // La requete transmise au rendu porte les nouveaux cookies (ou aucun apres un refus).
  for (const name of existing) {
    request.cookies.delete(name);
  }
  for (const chunk of chunks) {
    request.cookies.set(chunk.name, chunk.value);
  }
  const response = NextResponse.next({ request: { headers: request.headers } });
  for (const name of existing) {
    if (!chunks.some((chunk) => chunk.name === name)) {
      response.cookies.set(name, '', sessionCookieOptions(0));
    }
  }
  for (const chunk of chunks) {
    response.cookies.set(chunk.name, chunk.value, sessionCookieOptions());
  }
  return response;
}

// Pages qui utilisent le jeton ; les pages publiques ne passent pas par ici.
export const config = { matcher: ['/mon-compte/:path*'] };
