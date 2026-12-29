import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Stack, Text } from '@mantine/core';
import { useMutation } from '@tanstack/react-query';
import { useForm, useWatch } from 'react-hook-form';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { today } from '../../shared/dates';
import { FormDialog } from '../../shared/Dialog';
import { useFailure } from '../../shared/forms';
import { useAllUnits } from '../../shared/units';
import { useSession } from '../auth/session';
import { useInvalidateUsers, type User } from './api';
import { RoleFields } from './RoleFields';
import { roleSchema, toRoleInput, type RoleValues } from './roleSchema';
import { assignableRoles } from './rules';

const texts = messages.users;

export function AssignRoleDialog({
  user,
  onClose,
  onEditAccount,
}: {
  user: User;
  onClose: () => void;
  onEditAccount: (field: 'providerCompany' | 'accountEndDate') => void;
}) {
  const api = useApi();
  const announce = useAnnounce();
  const invalidate = useInvalidateUsers();
  const { isNational } = useSession();
  const units = useAllUnits();
  const form = useForm<RoleValues>({
    resolver: zodResolver(roleSchema(isNational)),
    defaultValues: { role: assignableRoles(isNational)[0], scopeUnitId: '', endDate: '' },
  });
  const role = useWatch({ control: form.control, name: 'role' });
  const { failure, report, refuse, clear } = useFailure(form, ['role', 'scopeUnitId', 'endDate']);
  const errors = form.formState.errors;
  // RG-023 : entreprise et date de fin à venir doivent déjà être enregistrées sur le compte.
  const missing =
    role === 'digitization-provider'
      ? ([
          !user.providerCompany && 'providerCompany',
          !(user.accountEndDate && user.accountEndDate > today()) && 'accountEndDate',
        ].filter(Boolean) as ('providerCompany' | 'accountEndDate')[])
      : [];
  const assign = useMutation({
    mutationFn: async (values: RoleValues) =>
      unwrap(
        await api.POST('/api/backoffice/v1/users/{userId}/role-assignments', {
          params: { path: { userId: user.id } },
          body: toRoleInput(values),
        }),
      ),
    onSuccess: async () => {
      await invalidate();
      announce(texts.assigned);
      onClose();
    },
    onError: report,
  });

  return (
    <FormDialog
      title={texts.assignTitle}
      submitLabel={texts.assign}
      busy={assign.isPending}
      failure={failure}
      onClose={onClose}
      onSubmit={form.handleSubmit((values) => {
        clear();
        if (missing.length > 0) {
          refuse(texts.providerIncomplete);
          return;
        }
        assign.mutate(values);
      })}
    >
      <RoleFields
        role={role}
        units={units.data ?? []}
        roleInput={form.register('role')}
        scopeInput={form.register('scopeUnitId')}
        endDateInput={form.register('endDate')}
        errors={{
          role: errors.role?.message,
          scopeUnitId: errors.scopeUnitId?.message,
          endDate: errors.endDate?.message,
        }}
      />
      {missing.length > 0 ? (
        <Stack gap="xs" align="flex-start">
          <Text size="sm">{texts.providerIncomplete}</Text>
          {missing.map((field) => (
            <Button key={field} variant="default" size="xs" onClick={() => onEditAccount(field)}>
              {field === 'providerCompany' ? texts.enterCompany : texts.enterEndDate}
            </Button>
          ))}
        </Stack>
      ) : null}
    </FormDialog>
  );
}
