import { ActionIcon, Button, Checkbox, Group, Stack, Text, TextInput, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { unwrap, useApi } from '../../api/api';
import { useSession } from '../auth/session';
import { messages } from '../../messages/fr';
import { Loaded } from '../../shared/Feedback';
import { PageTitle } from '../../shared/PageTitle';
import type { Unit } from '../../shared/units';
import { InstitutionDialog } from './InstitutionDialog';
import { UnitLine } from './UnitLine';

const texts = messages.organizations;

function useUnitList(query: {
  rootsOnly?: boolean;
  parentId?: string;
  q?: string;
  includeInactive: boolean;
}) {
  const api = useApi();
  return useQuery({
    queryKey: ['units', query],
    queryFn: async () =>
      unwrap(await api.GET('/api/backoffice/v1/organizations', { params: { query } })),
  });
}

function TreeNode({ unit, includeInactive }: { unit: Unit; includeInactive: boolean }) {
  const [open, setOpen] = useState(false);
  return (
    <li>
      <Group gap="xs" wrap="nowrap" align="flex-start">
        <ActionIcon
          variant="default"
          aria-expanded={open}
          aria-label={open ? texts.collapse(unit.name) : texts.expand(unit.name)}
          onClick={() => setOpen(!open)}
        >
          <span aria-hidden>{open ? '−' : '+'}</span>
        </ActionIcon>
        <UnitLine unit={unit} />
      </Group>
      {open ? <Level parentId={unit.id} includeInactive={includeInactive} /> : null}
    </li>
  );
}

/** Un niveau de l'arbre, chargé à la demande. */
function Level({ parentId, includeInactive }: { parentId?: string; includeInactive: boolean }) {
  const units = useUnitList(
    parentId ? { parentId, includeInactive } : { rootsOnly: true, includeInactive },
  );
  return (
    <Loaded query={units}>
      {(found) =>
        found.length === 0 ? (
          <Text size="sm">{parentId ? texts.noChildren : texts.empty}</Text>
        ) : (
          <Stack
            component="ul"
            gap="xs"
            my="xs"
            pl={parentId ? 'lg' : 0}
            style={{ listStyle: 'none' }}
          >
            {found.map((unit) => (
              <TreeNode key={unit.id} unit={unit} includeInactive={includeInactive} />
            ))}
          </Stack>
        )
      }
    </Loaded>
  );
}

function SearchResults({ q, includeInactive }: { q: string; includeInactive: boolean }) {
  const units = useUnitList({ q, includeInactive });
  return (
    <Loaded query={units}>
      {(found) => (
        <section aria-labelledby="search-results">
          <Title order={2} size="h3" id="search-results">
            {texts.searchResults}
          </Title>
          {found.length === 0 ? (
            <Text role="status">{texts.noResult}</Text>
          ) : (
            <ul>
              {found.map((unit) => (
                <li key={unit.id}>
                  <UnitLine unit={unit} />
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </Loaded>
  );
}

export function TreePage() {
  const { isNational } = useSession();
  const [includeInactive, setIncludeInactive] = useState(false);
  const [input, setInput] = useState('');
  const [search, setSearch] = useState('');
  const [creating, setCreating] = useState(false);

  return (
    <Stack>
      <PageTitle>{texts.title}</PageTitle>
      <form
        role="search"
        onSubmit={(event) => {
          event.preventDefault();
          setSearch(input.trim());
        }}
      >
        <Group align="flex-end">
          <TextInput
            label={texts.search}
            value={input}
            onChange={(event) => setInput(event.currentTarget.value)}
          />
          <Button type="submit" variant="default">
            {texts.searchSubmit}
          </Button>
        </Group>
      </form>
      <Checkbox
        label={texts.showInactive}
        checked={includeInactive}
        onChange={(event) => setIncludeInactive(event.currentTarget.checked)}
      />
      {isNational ? (
        <Group>
          <Button onClick={() => setCreating(true)}>{texts.newInstitution}</Button>
        </Group>
      ) : null}
      {search ? (
        <SearchResults q={search} includeInactive={includeInactive} />
      ) : (
        <Level includeInactive={includeInactive} />
      )}
      {creating ? <InstitutionDialog onClose={() => setCreating(false)} /> : null}
    </Stack>
  );
}
