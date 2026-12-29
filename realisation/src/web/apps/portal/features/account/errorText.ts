import { errorMessagesFr } from '@pnmt/ui';
import { messages } from '../../messages/fr';

export function errorText(code: string | undefined): string {
  const labels: Record<string, string> = errorMessagesFr;
  if (code === 'network') {
    return messages.apiUnreachable;
  }
  return labels[code ?? ''] ?? labels['server.error']!;
}
