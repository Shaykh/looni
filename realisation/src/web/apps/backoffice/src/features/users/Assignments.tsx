import { Button, Checkbox, Group, Stack, Table, Text, Title } from '@mantine/core';
import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { formatDateTime, formatDay } from '../../shared/dates';
import { ConfirmDialog } from '../../shared/Dialog';
import { FailureAlert } from '../../shared/FailureAlert';
import { useFailure } from '../../shared/forms';
import { useSession } from '../auth/session';
import { useInvalidateUsers, type RoleAssignment, type User } from './api';
import { AssignRoleDialog } from './AssignRoleDialog';
import { canManageAssignment } from './rules';

const texts = messages.users;

export function Assignments({
  user,
  onEditAccount,
}: {
  user: User;
  onEditAccount: (field: 'providerCompany' | 'accountEndDate') => void;
}) {
  const api = useApi();
  const session = useSession();
  const announce = useAnnounce();
  const invalidate = useInvalidateUsers();
  const [selected, setSelected] = useState<string[]>([]);
  const [assigning, setAssigning] = useState(false);
  const [revoking, setRevoking] = useState<RoleAssignment | null>(null);
  const { failure, report, clear } = useFailure(null, []);
  const assignments = user.roleAssignments ?? [];
  const self = user.id === session.me.id;
  const scopeName = (a: RoleAssignment) =>
    a.scopeUnitId ? (a.scopeUnitName ?? a.scopeUnitId) : texts.nationalScope;
  const chosen = selected.filter((id) => assignments.some((a) => a.id === id));

  const confirm = useMutation({
    mutationFn: async (assignmentIds: string[]) =>
      unwrap(
        await api.POST('/api/backoffice/v1/role-assignments/confirmations', {
          body: { assignmentIds },
        }),
      ),
    onSuccess: async (result) => {
      await invalidate();
      setSelected([]);
      announce(texts.confirmed(result.confirmed));
    },
    onError: report,
  });

  return (
    <section aria-labelledby="assignments-title">
      <Stack>
        <Title order={2} size="h3" id="assignments-title">
          {texts.assignmentsTitle}
        </Title>
        {assignments.length === 0 ? (
          <Text>{texts.noAssignment}</Text>
        ) : (
          <Table.ScrollContainer minWidth={320} type="native">
            <Table aria-labelledby="assignments-title">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>{texts.role}</Table.Th>
                  <Table.Th>{texts.scope}</Table.Th>
                  <Table.Th>{texts.endDate}</Table.Th>
                  <Table.Th>{texts.confirmedAt}</Table.Th>
                  <Table.Th>{messages.common.actions}</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {assignments.map((a) => {
                  const manageable = canManageAssignment(session, user, a.role);
                  const role = messages.roles[a.role];
                  return (
                    <Table.Tr key={a.id}>
                      <Table.Td>
                        {manageable ? (
                          <Checkbox
                            label={role}
                            aria-label={texts.select(role, scopeName(a))}
                            checked={chosen.includes(a.id)}
                            onChange={(event) =>
                              setSelected(
                                event.currentTarget.checked
                                  ? [...chosen, a.id]
                                  : chosen.filter((id) => id !== a.id),
                              )
                            }
                          />
                        ) : (
                          role
                        )}
                      </Table.Td>
                      <Table.Td>{scopeName(a)}</Table.Td>
                      <Table.Td>{formatDay(a.endDate)}</Table.Td>
                      <Table.Td>{formatDateTime(a.confirmedAt)}</Table.Td>
                      <Table.Td>
                        {manageable ? (
                          <Button
                            variant="default"
                            size="xs"
                            aria-label={texts.revokeLabel(role, scopeName(a))}
                            onClick={() => setRevoking(a)}
                          >
                            {texts.revoke}
                          </Button>
                        ) : null}
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
        <FailureAlert failure={failure} />
        {self ? null : (
          <Group>
            <Button onClick={() => setAssigning(true)}>{texts.assign}</Button>
            {chosen.length > 0 ? (
              <Button
                variant="default"
                loading={confirm.isPending}
                onClick={() => {
                  clear();
                  confirm.mutate(chosen);
                }}
              >
                {texts.confirmSelection(chosen.length)}
              </Button>
            ) : null}
          </Group>
        )}
        {assigning ? (
          <AssignRoleDialog
            user={user}
            onClose={() => setAssigning(false)}
            onEditAccount={(field) => {
              setAssigning(false);
              onEditAccount(field);
            }}
          />
        ) : null}
        {revoking ? (
          <ConfirmDialog
            title={texts.revokeTitle}
            text={texts.revokeText(messages.roles[revoking.role], scopeName(revoking))}
            confirmLabel={texts.revoke}
            action={async () => {
              unwrap(
                await api.DELETE(
                  '/api/backoffice/v1/users/{userId}/role-assignments/{assignmentId}',
                  { params: { path: { userId: user.id, assignmentId: revoking.id } } },
                ),
              );
              await invalidate();
            }}
            onClose={() => setRevoking(null)}
            onDone={() => {
              setRevoking(null);
              announce(texts.revoked);
            }}
          />
        ) : null}
      </Stack>
    </section>
  );
}
