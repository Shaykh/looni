import { zodResolver } from '@hookform/resolvers/zod';
import {
  Button,
  Group,
  NativeSelect,
  Stack,
  Table,
  Text,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useNavigate } from 'react-router';
import { z } from 'zod';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { addYears, formatDay, today } from '../../shared/dates';
import { FormDialog } from '../../shared/Dialog';
import { isGone } from '../../shared/Feedback';
import { useFailure } from '../../shared/forms';
import { requiredText } from '../../shared/schemas';
import { useSession } from '../auth/session';
import { useInvalidateUsers, type Affiliation, type User } from './api';

const texts = messages.affiliations;
const statuses = ['student', 'staff', 'researcher', 'alumni'] as const;

function AffiliationDialog({
  userId,
  affiliation,
  revoke,
  onClose,
}: {
  userId: string;
  affiliation: Affiliation;
  revoke: boolean;
  onClose: () => void;
}) {
  const api = useApi();
  const announce = useAnnounce();
  const invalidate = useInvalidateUsers();
  const client = useQueryClient();
  const navigate = useNavigate();
  const initialEnd = affiliation.endDate ?? '';
  const schema = z.object({
    status: z.enum(statuses),
    endDate: z
      .string()
      .refine(
        (day) => day === initialEnd || (day >= today() && day <= addYears(today(), 5)),
        messages.validation.notPastWithinFiveYears,
      ),
    reason: requiredText(1000),
  });
  type Values = z.infer<typeof schema>;
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { status: affiliation.status, endDate: initialEnd, reason: '' },
  });
  const { failure, report, refuse, clear } = useFailure(form, Object.keys(schema.shape));
  const errors = form.formState.errors;
  const save = useMutation({
    mutationFn: async (body: {
      status?: Values['status'];
      endDate?: string;
      revoked?: boolean;
      reason: string;
    }) =>
      unwrap(
        await api.PATCH('/api/backoffice/v1/users/{userId}/affiliations/{affiliationId}', {
          params: { path: { userId, affiliationId: affiliation.id! } },
          body,
        }),
      ),
    onSuccess: async () => {
      await invalidate();
      // La seule affiliation d'un compte révoquée : il sort du périmètre de l'administrateur d'établissement.
      if (revoke && isGone(client.getQueryState(['user', userId])?.error)) {
        await navigate('/utilisateurs');
        announce(texts.revokedOutOfScope);
        return;
      }
      announce(revoke ? texts.revoked : messages.common.saved);
      onClose();
    },
    onError: report,
  });

  return (
    <FormDialog
      title={revoke ? texts.revokeTitle : texts.editTitle}
      submitLabel={revoke ? texts.revoke : messages.common.save}
      busy={save.isPending}
      failure={failure}
      danger={revoke}
      onClose={onClose}
      onSubmit={form.handleSubmit((values) => {
        clear();
        if (revoke) {
          save.mutate({ revoked: true, reason: values.reason });
          return;
        }
        const status = values.status !== affiliation.status ? values.status : undefined;
        const endDate =
          values.endDate && values.endDate !== initialEnd ? values.endDate : undefined;
        if (!status && !endDate) {
          refuse(messages.validation.nothingChanged);
          return;
        }
        save.mutate({ status, endDate, reason: values.reason });
      })}
    >
      {revoke ? (
        <Text>{texts.revokeText}</Text>
      ) : (
        <>
          <NativeSelect
            label={texts.status}
            {...form.register('status')}
            data={statuses.map((value) => ({ value, label: texts.statuses[value] }))}
            error={errors.status?.message}
          />
          <TextInput
            type="date"
            label={texts.endDate}
            {...form.register('endDate')}
            error={errors.endDate?.message}
          />
        </>
      )}
      <Textarea
        label={texts.reason}
        required
        {...form.register('reason')}
        error={errors.reason?.message}
      />
    </FormDialog>
  );
}

export function Affiliations({ user }: { user: User }) {
  const { me } = useSession();
  const [dialog, setDialog] = useState<{ affiliation: Affiliation; revoke: boolean } | null>(null);
  const affiliations = user.affiliations ?? [];

  return (
    <section aria-labelledby="affiliations-title">
      <Stack>
        <Title order={2} size="h3" id="affiliations-title">
          {texts.title}
        </Title>
        {affiliations.length === 0 ? (
          <Text>{texts.none}</Text>
        ) : (
          <Table.ScrollContainer minWidth={320} type="native">
            <Table aria-labelledby="affiliations-title">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>{texts.institution}</Table.Th>
                  <Table.Th>{texts.status}</Table.Th>
                  <Table.Th>{texts.source}</Table.Th>
                  <Table.Th>{texts.endDate}</Table.Th>
                  <Table.Th>{messages.common.actions}</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {affiliations.map((affiliation) => {
                  const name = affiliation.institutionName ?? affiliation.institutionId;
                  // Sans identifiant : affiliation calculée depuis un rôle (RG-037).
                  const editable = Boolean(affiliation.id) && user.id !== me.id;
                  return (
                    <Table.Tr key={affiliation.id ?? `role-${affiliation.institutionId}`}>
                      <Table.Td>{name}</Table.Td>
                      <Table.Td>{texts.statuses[affiliation.status]}</Table.Td>
                      <Table.Td>{texts.sources[affiliation.source]}</Table.Td>
                      <Table.Td>{formatDay(affiliation.endDate)}</Table.Td>
                      <Table.Td>
                        {editable ? (
                          <Group gap="xs">
                            <Button
                              variant="default"
                              size="xs"
                              aria-label={texts.editLabel(name)}
                              onClick={() => setDialog({ affiliation, revoke: false })}
                            >
                              {texts.edit}
                            </Button>
                            <Button
                              variant="default"
                              size="xs"
                              aria-label={texts.revokeLabel(name)}
                              onClick={() => setDialog({ affiliation, revoke: true })}
                            >
                              {texts.revoke}
                            </Button>
                          </Group>
                        ) : null}
                      </Table.Td>
                    </Table.Tr>
                  );
                })}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
        {dialog ? (
          <AffiliationDialog userId={user.id} {...dialog} onClose={() => setDialog(null)} />
        ) : null}
      </Stack>
    </section>
  );
}
