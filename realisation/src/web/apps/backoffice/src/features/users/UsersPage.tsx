import {
  Anchor,
  Badge,
  Button,
  Group,
  NativeSelect,
  Stack,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { Loaded, Loading } from '../../shared/Feedback';
import { Pager, useClampPage } from '../../shared/Pager';
import { PageTitle } from '../../shared/PageTitle';
import { unitOptions, useAllUnits } from '../../shared/units';
import type { RoleCode } from '../auth/roles';
import { useSession } from '../auth/session';

const texts = messages.users;
const pageSize = 20;

interface Filters {
  q: string;
  role: string;
  unitId: string;
  status: string;
  page: number;
}

const emptyFilters: Filters = { q: '', role: '', unitId: '', status: '', page: 1 };

// Conservés en mémoire seulement : la recherche peut contenir un nom ou un courriel, jamais placé dans l'adresse.
let remembered = emptyFilters;

export function UsersPage() {
  const api = useApi();
  const session = useSession();
  const units = useAllUnits();
  const [filters, setFilters] = useState(remembered);
  const [draft, setDraft] = useState(remembered);

  function apply(next: Filters) {
    remembered = next;
    setFilters(next);
  }

  const users = useQuery({
    queryKey: ['users', filters],
    placeholderData: keepPreviousData,
    queryFn: async () =>
      unwrap(
        await api.GET('/api/backoffice/v1/users', {
          params: {
            query: {
              q: filters.q || undefined,
              role: (filters.role || undefined) as RoleCode | undefined,
              unitId: filters.unitId || undefined,
              status: (filters.status || undefined) as
                'active' | 'suspended' | 'disabled' | undefined,
              page: filters.page,
              pageSize,
            },
          },
        }),
      ),
  });

  useClampPage(users.data, filters.page, (page) => apply({ ...filters, page }));

  const scoped = unitOptions(
    units.data ?? [],
    (unit) => session.isNational || session.adminInstitutionIds.includes(unit.institutionId ?? ''),
  );

  return (
    <Stack>
      <PageTitle>{texts.title}</PageTitle>
      <Group>
        <Button component={Link} to="/utilisateurs/nouveau">
          {texts.newUser}
        </Button>
      </Group>
      <form
        role="search"
        onSubmit={(event) => {
          event.preventDefault();
          apply({ ...draft, q: draft.q.trim(), page: 1 });
        }}
      >
        <Group align="flex-end">
          <TextInput
            label={texts.search}
            autoComplete="off"
            value={draft.q}
            onChange={(event) => setDraft({ ...draft, q: event.currentTarget.value })}
          />
          <NativeSelect
            label={texts.role}
            value={draft.role}
            onChange={(event) => setDraft({ ...draft, role: event.currentTarget.value })}
            data={[
              { value: '', label: texts.allRoles },
              ...Object.entries(messages.roles).map(([value, label]) => ({ value, label })),
            ]}
          />
          <NativeSelect
            label={texts.unit}
            maw="100%"
            value={draft.unitId}
            onChange={(event) => setDraft({ ...draft, unitId: event.currentTarget.value })}
            data={[{ value: '', label: texts.allUnits }, ...scoped]}
          />
          <NativeSelect
            label={texts.status}
            value={draft.status}
            onChange={(event) => setDraft({ ...draft, status: event.currentTarget.value })}
            data={[
              { value: '', label: texts.allStatuses },
              ...Object.entries(texts.statuses).map(([value, label]) => ({ value, label })),
            ]}
          />
          <Button type="submit" variant="default">
            {texts.filter}
          </Button>
        </Group>
      </form>
      <Loaded query={users}>
        {(data) =>
          data.totalItems === 0 ? (
            <Text role="status">{texts.empty}</Text>
          ) : data.items.length === 0 ? (
            // Page devenue vide : retour à la dernière page en cours.
            <Loading />
          ) : (
            <>
              <Table.ScrollContainer minWidth={320} type="native">
                <Table aria-label={texts.tableLabel}>
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>{texts.name}</Table.Th>
                      <Table.Th>{texts.roles}</Table.Th>
                      <Table.Th>{texts.status}</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {data.items.map((user) => (
                      <Table.Tr key={user.id}>
                        <Table.Td style={{ overflowWrap: 'anywhere' }}>
                          <Anchor component={Link} to={`/utilisateurs/${user.id}`}>
                            {user.displayName}
                          </Anchor>
                          <Text size="sm">{user.email}</Text>
                        </Table.Td>
                        <Table.Td>
                          {[...new Set((user.roleAssignments ?? []).map((a) => a.role))]
                            .map((role) => messages.roles[role])
                            .join(', ') || messages.common.none}
                        </Table.Td>
                        <Table.Td>
                          <Badge color="dark" variant="outline">
                            {texts.statuses[user.status]}
                          </Badge>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
              <Pager
                page={data.page}
                pageSize={data.pageSize}
                totalItems={data.totalItems}
                onChange={(page) => apply({ ...filters, page })}
              />
            </>
          )
        }
      </Loaded>
    </Stack>
  );
}
