'use server';

// Deconnexion : en POST, protegee contre le CSRF par le controle d'origine des Server Actions.
import { cookies } from 'next/headers';
import {
  closeSession,
  isSessionCookie,
  logoutConfirmationUrl,
  readAuthConfig,
  sessionCookieOptions,
} from '../../auth';
import { readSession } from './session';

/** Renvoie l'adresse ou mener le navigateur ; elle ne porte aucun jeton. */
export async function signOut(): Promise<string> {
  const session = await readSession();
  // Cookies effaces avant l'appel a Keycloak : quel qu'en soit le resultat.
  const store = await cookies();
  for (const { name } of store.getAll()) {
    if (isSessionCookie(name)) {
      store.set(name, '', sessionCookieOptions(0));
    }
  }
  if (!session?.refreshToken) {
    return '/';
  }
  const config = readAuthConfig();
  return (await closeSession(config, session.refreshToken)) ? '/' : logoutConfirmationUrl(config);
}
