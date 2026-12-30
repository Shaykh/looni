import { Anchor, Button, Group, Stack, Table, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { tagged, useApi, type Tagged } from '../../api/api';
import { messages } from '../../messages/fr';
import { formatDay } from '../../shared/dates';
import { Loaded } from '../../shared/Feedback';
import { PageTitle } from '../../shared/PageTitle';
import { childTypes, type Unit } from '../../shared/units';
import { useSession } from '../auth/session';
import { History } from './History';
import { Settings } from './Settings';
import { ChildDialog, EditUnitDialog, UnitActionDialog } from './UnitDialogs';

const texts = messages.organizations;

type Action = 'edit' | 'move' | 'deactivate' | 'reactivate';

export function UnitPage() {
  const { unitId = '' } = useParams();
  // Clé : un changement d'unité repart d'un écran neuf.
  return <UnitDetail key={unitId} unitId={unitId} />;
}

function UnitDetail({ unitId }: { unitId: string }) {
  const api = useApi();
  const { isNational, adminInstitutionIds } = useSession();
  const [dialog, setDialog] = useState<{
    action: Action;
    snapshot: Tagged<Unit>;
    version: number;
  } | null>(null);
  const [addingChild, setAddingChild] = useState(false);
  const [showHistory, setShowHistory] = useState(false);
  const query = useQuery({
    queryKey: ['unit', unitId],
    queryFn: async () =>
      tagged(
        await api.GET('/api/backoffice/v1/organizations/{unitId}', {
          params: { path: { unitId } },
        }),
      ),
  });

  const unit = query.data?.data;
  const root = !unit?.parentId;
  const inScope = isNational || adminInstitutionIds.includes(unit?.institutionId ?? '');
  // Modifier un établissement racine exige POL-001.
  const canEdit = inScope && (!root || isNational);

  function open(action: Action) {
    if (query.data) {
      setDialog({ action, snapshot: query.data, version: 0 });
    }
  }

  async function reload() {
    const result = await query.refetch();
    if (!result.isSuccess || !dialog) {
      return false;
    }
    setDialog({ ...dialog, snapshot: result.data, version: dialog.version + 1 });
    return true;
  }

  const rows = unit
    ? [
        [texts.type, messages.unitTypes[unit.type]],
        [texts.acronym, unit.acronym],
        [texts.sector, unit.sector ? messages.sectors[unit.sector] : undefined],
        [texts.city, unit.city],
        [texts.website, unit.website],
        [texts.status, unit.active ? texts.active : texts.inactive],
        [texts.validFrom, formatDay(unit.validFrom)],
        [texts.validTo, formatDay(unit.validTo)],
      ].filter(([, value]) => value)
    : [];

  return (
    <Stack>
      <Anchor component={Link} to="/referentiel">
        {texts.backToTree}
      </Anchor>
      <PageTitle>{unit?.name ?? texts.unit}</PageTitle>
      <Loaded query={query}>
        {({ data: unit }) => (
          <>
            <Table variant="vertical" layout="fixed" withTableBorder>
              <Table.Tbody>
                {rows.map(([label, value]) => (
                  <Table.Tr key={label}>
                    <Table.Th scope="row">{label}</Table.Th>
                    <Table.Td style={{ overflowWrap: 'anywhere' }}>{value}</Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
            <Group>
              {canEdit ? (
                <Button variant="default" onClick={() => open('edit')}>
                  {texts.edit}
                </Button>
              ) : null}
              {canEdit && !root ? (
                <Button variant="default" onClick={() => open('move')}>
                  {texts.move}
                </Button>
              ) : null}
              {canEdit ? (
                <Button
                  variant="default"
                  onClick={() => open(unit.active ? 'deactivate' : 'reactivate')}
                >
                  {unit.active ? texts.deactivate : texts.reactivate}
                </Button>
              ) : null}
              {inScope && unit.active && childTypes(unit).length > 0 ? (
                <Button onClick={() => setAddingChild(true)}>{texts.addChild}</Button>
              ) : null}
            </Group>
            {inScope ? (
              <>
                <section aria-labelledby="history-title">
                  <Title order={2} size="h3" id="history-title" mb="sm">
                    {texts.history}
                  </Title>
                  {showHistory ? (
                    <History unitId={unit.id} />
                  ) : (
                    <Button variant="default" onClick={() => setShowHistory(true)}>
                      {texts.showHistory}
                    </Button>
                  )}
                </section>
                {root ? <Settings institution={unit} /> : null}
              </>
            ) : null}
            {dialog?.action === 'edit' ? (
              <EditUnitDialog
                key={dialog.version}
                snapshot={dialog.snapshot}
                onClose={() => setDialog(null)}
                onReload={reload}
              />
            ) : dialog ? (
              <UnitActionDialog
                key={dialog.version}
                action={dialog.action as 'move' | 'deactivate' | 'reactivate'}
                snapshot={dialog.snapshot}
                onClose={() => setDialog(null)}
                onReload={reload}
              />
            ) : null}
            {addingChild ? (
              <ChildDialog parent={unit} onClose={() => setAddingChild(false)} />
            ) : null}
          </>
        )}
      </Loaded>
    </Stack>
  );
}
