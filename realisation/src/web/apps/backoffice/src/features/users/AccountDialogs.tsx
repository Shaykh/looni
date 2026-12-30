import { zodResolver } from '@hookform/resolvers/zod';
import { TextInput } from '@mantine/core';
import { ApiError } from '@pnmt/api-client';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { tagged, useApi, type Tagged } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { today } from '../../shared/dates';
import { ConfirmDialog, FormDialog } from '../../shared/Dialog';
import { useFailure } from '../../shared/forms';
import { optionalText, requiredText } from '../../shared/schemas';
import { useSession } from '../auth/session';
import { useInvalidateUsers, type User } from './api';

const texts = messages.users;

export interface UserUpdate {
  displayName?: string;
  status?: 'active' | 'suspended' | 'disabled';
  providerCompany?: string;
  /** null : retirer ; absent : inchangée. */
  accountEndDate?: string | null;
}

function useUpdateUser(snapshot: Tagged<User>) {
  const api = useApi();
  const invalidate = useInvalidateUsers();
  const client = useQueryClient();
  return async (body: UserUpdate) => {
    const saved = tagged(
      await api.PATCH('/api/backoffice/v1/users/{userId}', {
        params: { path: { userId: snapshot.data.id }, header: { 'If-Match': snapshot.etag } },
        body,
      }),
    );
    // Version de la réponse : une relecture en échec ne doit pas laisser l'ancien ETag.
    client.setQueryData(['user', saved.data.id], saved);
    await invalidate();
  };
}

export type AccountField = 'displayName' | 'providerCompany' | 'accountEndDate';

interface DialogProps {
  snapshot: Tagged<User>;
  onClose: () => void;
  onReload: () => Promise<boolean>;
}

export function AccountFieldDialog({
  field,
  snapshot,
  onClose,
  onReload,
}: DialogProps & { field: AccountField }) {
  const { isNational } = useSession();
  const announce = useAnnounce();
  const patch = useUpdateUser(snapshot);
  const initial = snapshot.data[field] ?? '';
  const date = field === 'accountEndDate';
  // RG-023 : une entreprise saisie par erreur s'efface, sauf tant que le rôle prestataire est en cours.
  const clearable =
    field === 'providerCompany' &&
    !(snapshot.data.roleAssignments ?? []).some((a) => a.role === 'digitization-provider');
  const schema = z.object({
    value: date
      ? z
          .string()
          .min(1, messages.validation.required)
          .refine((day) => day === initial || day > today(), messages.validation.futureDate)
      : clearable
        ? optionalText(200)
        : requiredText(200),
  });
  const form = useForm<{ value: string }>({
    resolver: zodResolver(schema),
    defaultValues: { value: initial },
  });
  const { failure, report, refuse, clear } = useFailure<{ value: string }>(
    null,
    [],
    // RG-018 : report au-delà de la date fixée par un administrateur national.
    (error) =>
      date && !isNational && error instanceof ApiError && error.code === 'access.denied'
        ? texts.endDateCeiling
        : undefined,
  );
  const save = useMutation({
    mutationFn: (value: string) => patch({ [field]: value }),
    onSuccess: () => {
      announce(messages.common.saved);
      onClose();
    },
    onError: (error) => {
      // Le seul champ de ce dialogue reçoit les erreurs 422 de l'API sur ce champ.
      const message = error instanceof ApiError ? error.errors?.[field]?.join(' ') : undefined;
      if (message) form.setError('value', { message }, { shouldFocus: true });
      report(error);
    },
  });
  const title = {
    displayName: texts.rename,
    providerCompany: texts.editCompany,
    accountEndDate: texts.editEndDate,
  }[field];
  const label = {
    displayName: texts.displayName,
    providerCompany: texts.providerCompany,
    accountEndDate: texts.accountEndDate,
  }[field];

  return (
    <FormDialog
      title={title}
      submitLabel={messages.common.save}
      busy={save.isPending}
      failure={failure}
      onClose={onClose}
      onReload={onReload}
      onSubmit={form.handleSubmit(({ value }) => {
        clear();
        // N'envoyer que ce qui a changé.
        if (value === initial) {
          refuse(messages.validation.nothingChanged);
          return;
        }
        save.mutate(value);
      })}
    >
      <TextInput
        type={date ? 'date' : 'text'}
        label={label}
        required={!clearable}
        autoComplete="off"
        {...form.register('value')}
        error={form.formState.errors.value?.message}
      />
    </FormDialog>
  );
}

export type StatusAction = 'suspend' | 'disable' | 'reactivate' | 'removeEndDate';

export function AccountConfirmDialog({
  action,
  snapshot,
  onClose,
  onReload,
}: DialogProps & { action: StatusAction }) {
  const announce = useAnnounce();
  const patch = useUpdateUser(snapshot);
  const config = {
    suspend: {
      title: texts.suspend,
      text: texts.suspendText,
      body: { status: 'suspended' } as UserUpdate,
    },
    disable: {
      title: texts.disable,
      text: texts.disableText,
      body: { status: 'disabled' } as UserUpdate,
    },
    reactivate: {
      title: texts.reactivate,
      text: texts.reactivateText,
      body: { status: 'active' } as UserUpdate,
    },
    removeEndDate: {
      title: texts.removeEndDate,
      text: texts.removeEndDateText,
      body: { accountEndDate: null } as UserUpdate,
    },
  }[action];

  return (
    <ConfirmDialog
      title={config.title}
      text={config.text}
      confirmLabel={config.title}
      action={() => patch(config.body)}
      onClose={onClose}
      onReload={onReload}
      onDone={() => {
        announce(messages.common.saved);
        onClose();
      }}
    />
  );
}
