import { Anchor, Badge, Group, Text } from '@mantine/core';
import { Link } from 'react-router';
import { messages } from '../../messages/fr';
import type { Unit } from '../../shared/units';

export function UnitLine({ unit }: { unit: Unit }) {
  return (
    <Group gap="xs" component="span">
      <Anchor component={Link} to={`/referentiel/unites/${unit.id}`}>
        {unit.name}
      </Anchor>
      <Text size="sm" c="dark.3" component="span">
        {[unit.acronym, messages.unitTypes[unit.type]].filter(Boolean).join(' · ')}
      </Text>
      {unit.active ? null : (
        <Badge color="dark" variant="outline">
          {messages.organizations.inactive}
        </Badge>
      )}
    </Group>
  );
}
