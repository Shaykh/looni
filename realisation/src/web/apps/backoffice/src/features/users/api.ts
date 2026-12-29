import type { components } from '@pnmt/api-client/schema';
import { useQueryClient } from '@tanstack/react-query';

export type User = components['schemas']['User'];
export type RoleAssignment = components['schemas']['RoleAssignment'];
export type Affiliation = components['schemas']['Affiliation'];

export function useInvalidateUsers() {
  const client = useQueryClient();
  return () =>
    Promise.all(['users', 'user'].map((key) => client.invalidateQueries({ queryKey: [key] })));
}
