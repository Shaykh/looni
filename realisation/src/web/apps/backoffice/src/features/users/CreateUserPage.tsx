import { zodResolver } from '@hookform/resolvers/zod';
import { Anchor, Button, Fieldset, Group, Stack, TextInput } from '@mantine/core';
import { useMutation } from '@tanstack/react-query';
import { useFieldArray, useForm, useWatch } from 'react-hook-form';
import { Link, useNavigate } from 'react-router';
import { z } from 'zod';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { today } from '../../shared/dates';
import { FailureAlert } from '../../shared/FailureAlert';
import { useFailure } from '../../shared/forms';
import { PageTitle } from '../../shared/PageTitle';
import { optionalText, requiredText } from '../../shared/schemas';
import { useAllUnits } from '../../shared/units';
import { useSession } from '../auth/session';
import { useInvalidateUsers } from './api';
import { RoleFields } from './RoleFields';
import { roleSchema, toRoleInput } from './roleSchema';
import { assignableRoles } from './rules';

const texts = messages.users;

const fields = [
  'email',
  'displayName',
  'providerCompany',
  'accountEndDate',
  'roleAssignments.*.role',
  'roleAssignments.*.scopeUnitId',
  'roleAssignments.*.endDate',
];

function buildSchema(isNational: boolean) {
  return z
    .object({
      email: z.email(messages.validation.email).max(254, messages.validation.maxLength(254)),
      displayName: requiredText(200),
      providerCompany: optionalText(200),
      accountEndDate: z.string(),
      roleAssignments: z.array(roleSchema(isNational)).min(1),
    })
    .superRefine((value, context) => {
      if (!value.roleAssignments.some((a) => a.role === 'digitization-provider')) {
        return;
      }
      // RG-023.
      const issue = (path: string, message: string) =>
        context.addIssue({ code: 'custom', path: [path], message });
      if (!value.providerCompany) issue('providerCompany', messages.validation.required);
      if (!value.accountEndDate) issue('accountEndDate', messages.validation.required);
      else if (value.accountEndDate <= today())
        issue('accountEndDate', messages.validation.futureDate);
    });
}
type Values = z.infer<ReturnType<typeof buildSchema>>;

export function CreateUserPage() {
  const api = useApi();
  const navigate = useNavigate();
  const announce = useAnnounce();
  const invalidate = useInvalidateUsers();
  const { isNational } = useSession();
  const units = useAllUnits();
  const emptyRole = { role: assignableRoles(isNational)[0]!, scopeUnitId: '', endDate: '' };
  const form = useForm<Values>({
    resolver: zodResolver(buildSchema(isNational)),
    defaultValues: {
      email: '',
      displayName: '',
      providerCompany: '',
      accountEndDate: '',
      roleAssignments: [emptyRole],
    },
  });
  const assignments = useFieldArray({ control: form.control, name: 'roleAssignments' });
  const watched = useWatch({ control: form.control, name: 'roleAssignments' });
  const provider = watched.some((a) => a.role === 'digitization-provider');
  const { failure, report, clear } = useFailure(form, fields);
  const errors = form.formState.errors;

  const create = useMutation({
    mutationFn: async (values: Values) => {
      const withProvider = values.roleAssignments.some((a) => a.role === 'digitization-provider');
      return unwrap(
        await api.POST('/api/backoffice/v1/users', {
          body: {
            email: values.email,
            displayName: values.displayName,
            providerCompany: withProvider ? values.providerCompany : undefined,
            accountEndDate: withProvider ? values.accountEndDate : undefined,
            roleAssignments: values.roleAssignments.map(toRoleInput),
          },
        }),
      );
    },
    onSuccess: async (user) => {
      await invalidate();
      await navigate(`/utilisateurs/${user.id}`);
      announce(texts.createdAnnounce);
    },
    onError: report,
  });

  return (
    <Stack>
      <Anchor component={Link} to="/utilisateurs">
        {texts.back}
      </Anchor>
      <PageTitle>{texts.createTitle}</PageTitle>
      <form
        noValidate
        aria-label={texts.createTitle}
        onSubmit={form.handleSubmit((values) => {
          clear();
          create.mutate(values);
        })}
      >
        <Stack>
          <TextInput
            type="email"
            label={texts.email}
            required
            autoComplete="off"
            {...form.register('email')}
            error={errors.email?.message}
          />
          <TextInput
            label={texts.displayName}
            required
            autoComplete="off"
            {...form.register('displayName')}
            error={errors.displayName?.message}
          />
          {assignments.fields.map((field, index) => (
            <Fieldset key={field.id} legend={texts.assignment(index + 1)}>
              <Stack>
                <RoleFields
                  role={watched[index]?.role ?? field.role}
                  units={units.data ?? []}
                  roleInput={form.register(`roleAssignments.${index}.role`)}
                  scopeInput={form.register(`roleAssignments.${index}.scopeUnitId`)}
                  endDateInput={form.register(`roleAssignments.${index}.endDate`)}
                  errors={{
                    role: errors.roleAssignments?.[index]?.role?.message,
                    scopeUnitId: errors.roleAssignments?.[index]?.scopeUnitId?.message,
                    endDate: errors.roleAssignments?.[index]?.endDate?.message,
                  }}
                />
                {assignments.fields.length > 1 ? (
                  <Group>
                    <Button
                      variant="default"
                      aria-label={texts.removeAssignment(index + 1)}
                      onClick={() => assignments.remove(index)}
                    >
                      <span aria-hidden>×</span>
                    </Button>
                  </Group>
                ) : null}
              </Stack>
            </Fieldset>
          ))}
          <Group>
            <Button variant="default" onClick={() => assignments.append(emptyRole)}>
              {texts.addAssignment}
            </Button>
          </Group>
          {provider ? (
            <>
              <TextInput
                label={texts.providerCompany}
                required
                {...form.register('providerCompany')}
                error={errors.providerCompany?.message}
              />
              <TextInput
                type="date"
                label={texts.accountEndDate}
                required
                {...form.register('accountEndDate')}
                error={errors.accountEndDate?.message}
              />
            </>
          ) : null}
          <FailureAlert failure={failure} />
          <Group>
            <Button type="submit" loading={create.isPending}>
              {messages.common.create}
            </Button>
          </Group>
        </Stack>
      </form>
    </Stack>
  );
}
