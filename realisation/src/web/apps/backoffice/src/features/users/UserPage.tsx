import { Anchor, Button, Group, Stack, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { tagged, useApi, type Tagged } from '../../api/api';
import { messages } from '../../messages/fr';
import { formatDateTime, formatDay } from '../../shared/dates';
import { Loaded } from '../../shared/Feedback';
import { PageTitle } from '../../shared/PageTitle';
import { useSession } from '../auth/session';
import {
  AccountConfirmDialog,
  AccountFieldDialog,
  type AccountField,
  type StatusAction,
} from './AccountDialogs';
import { Affiliations } from './Affiliations';
import type { User } from './api';
import { Assignments } from './Assignments';
import { userRights } from './rules';

const texts = messages.users;

type Action = AccountField | StatusAction;

function isField(action: Action): action is AccountField {
  return ['displayName', 'providerCompany', 'accountEndDate'].includes(action);
}

export function UserPage() {
  const { userId = '' } = useParams();
  return <UserDetail key={userId} userId={userId} />;
}

function UserDetail({ userId }: { userId: string }) {
  const api = useApi();
  const session = useSession();
  const [dialog, setDialog] = useState<{
    action: Action;
    snapshot: Tagged<User>;
    version: number;
  } | null>(null);
  const query = useQuery({
    queryKey: ['user', userId],
    queryFn: async () =>
      tagged(await api.GET('/api/backoffice/v1/users/{userId}', { params: { path: { userId } } })),
  });
  const user = query.data?.data;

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

  return (
    <Stack>
      <Anchor component={Link} to="/utilisateurs">
        {texts.back}
      </Anchor>
      <PageTitle section={texts.detailTitle}>{user?.displayName ?? texts.detailTitle}</PageTitle>
      <Loaded query={query}>
        {({ data: user }) => {
          const rights = userRights(session, user);
          const actions: [boolean | undefined, Action, string][] = [
            [rights.rename, 'displayName', texts.rename],
            [rights.company, 'providerCompany', texts.editCompany],
            [rights.endDate, 'accountEndDate', texts.editEndDate],
            [rights.removeEndDate, 'removeEndDate', texts.removeEndDate],
            [rights.suspend, 'suspend', texts.suspend],
            [rights.disable, 'disable', texts.disable],
            [rights.reactivate, 'reactivate', texts.reactivate],
          ];
          const rows = [
            [texts.email, user.email],
            [texts.status, texts.statuses[user.status]],
            [texts.providerCompany, user.providerCompany],
            [texts.accountEndDate, formatDay(user.accountEndDate)],
            [texts.lastLogin, formatDateTime(user.lastLoginAt) || texts.never],
          ].filter(([, value]) => value);

          return (
            <>
              {rights.self ? <Text>{texts.selfNotice}</Text> : null}
              {rights.reserved ? <Text>{texts.reservedNotice}</Text> : null}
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
                {actions
                  .filter(([allowed]) => allowed)
                  .map(([, action, label]) => (
                    <Button key={action} variant="default" onClick={() => open(action)}>
                      {label}
                    </Button>
                  ))}
              </Group>
              <Assignments user={user} onEditAccount={open} />
              <Affiliations user={user} />
              {dialog ? (
                isField(dialog.action) ? (
                  <AccountFieldDialog
                    key={dialog.version}
                    field={dialog.action}
                    snapshot={dialog.snapshot}
                    onClose={() => setDialog(null)}
                    onReload={reload}
                  />
                ) : (
                  <AccountConfirmDialog
                    key={dialog.version}
                    action={dialog.action}
                    snapshot={dialog.snapshot}
                    onClose={() => setDialog(null)}
                    onReload={reload}
                  />
                )
              ) : null}
            </>
          );
        }}
      </Loaded>
    </Stack>
  );
}
