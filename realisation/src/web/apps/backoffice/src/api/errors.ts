import { ApiError } from '@pnmt/api-client';
import { errorMessagesFr } from '@pnmt/ui';
import { messages } from '../messages/fr';

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    const known = (errorMessagesFr as Record<string, string>)[error.code];
    return known ?? errorMessagesFr['server.error'];
  }
  // fetch rejette en TypeError quand le serveur est injoignable.
  return error instanceof TypeError ? messages.errors.network : errorMessagesFr['server.error'];
}
