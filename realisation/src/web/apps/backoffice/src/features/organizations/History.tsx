import { List, Stack, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { formatDateTime, formatDay } from '../../shared/dates';
import { Loaded } from '../../shared/Feedback';
import { useAllUnits, type Unit } from '../../shared/units';

const texts = messages.organizations;

function display(field: string, value: unknown, units: Unit[]): string {
  if (value === null || value === undefined || value === '') {
    return texts.emptyValue;
  }
  if (typeof value === 'boolean') {
    return value ? texts.yes : texts.no;
  }
  if (field === 'parentId') {
    return units.find((unit) => unit.id === value)?.name ?? texts.emptyValue;
  }
  return field === 'validTo' ? formatDay(String(value)) : String(value);
}

export function History({ unitId }: { unitId: string }) {
  const api = useApi();
  const units = useAllUnits();
  const history = useQuery({
    queryKey: ['history', unitId],
    queryFn: async () =>
      unwrap(
        await api.GET('/api/backoffice/v1/organizations/{unitId}/history', {
          params: { path: { unitId } },
        }),
      ),
  });
  return (
    <Loaded query={history}>
      {(entries) =>
        entries.length === 0 ? (
          <Text>{texts.noHistory}</Text>
        ) : (
          <List listStyleType="none" spacing="sm">
            {entries.map((entry) => (
              <List.Item key={entry.occurredAt}>
                <Stack gap={2}>
                  <Text fw={600}>
                    {formatDateTime(entry.occurredAt)} — {entry.actorDisplayName}
                  </Text>
                  {(entry.changes ?? []).map((change) => (
                    <Text size="sm" key={change.field}>
                      {texts.change(
                        texts.historyFields[change.field ?? ''] ?? change.field ?? '',
                        display(change.field ?? '', change.before, units.data ?? []),
                        display(change.field ?? '', change.after, units.data ?? []),
                      )}
                    </Text>
                  ))}
                  {entry.comment ? (
                    <Text size="sm">
                      {texts.reason} : {entry.comment}
                    </Text>
                  ) : null}
                </Stack>
              </List.Item>
            ))}
          </List>
        )
      }
    </Loaded>
  );
}
