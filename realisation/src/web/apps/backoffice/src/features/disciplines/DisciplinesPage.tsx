import { zodResolver } from '@hookform/resolvers/zod';
import {
  Badge,
  Button,
  Checkbox,
  Group,
  NativeSelect,
  Stack,
  Text,
  TextInput,
} from '@mantine/core';
import type { components } from '@pnmt/api-client/schema';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { FormDialog } from '../../shared/Dialog';
import { Loaded } from '../../shared/Feedback';
import { useFailure } from '../../shared/forms';
import { PageTitle } from '../../shared/PageTitle';
import { requiredText } from '../../shared/schemas';
import { useSession } from '../auth/session';

const texts = messages.disciplines;

type Discipline = components['schemas']['Discipline'];

const schema = z.object({
  code: requiredText(30),
  label: requiredText(200),
  parentId: z.string(),
  active: z.boolean(),
});
type Values = z.infer<typeof schema>;

function DisciplineDialog({
  discipline,
  all,
  onClose,
}: {
  discipline: Discipline | null;
  all: Discipline[];
  onClose: () => void;
}) {
  const api = useApi();
  const client = useQueryClient();
  const announce = useAnnounce();
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      code: discipline?.code ?? '',
      label: discipline?.label ?? '',
      parentId: discipline?.parentId ?? '',
      active: discipline?.active ?? true,
    },
  });
  const { failure, report, clear } = useFailure(form, Object.keys(schema.shape));
  const errors = form.formState.errors;

  const save = useMutation({
    mutationFn: async (values: Values) => {
      const body = { ...values, parentId: values.parentId || null };
      return discipline
        ? unwrap(
            await api.PATCH('/api/backoffice/v1/disciplines/{disciplineId}', {
              params: { path: { disciplineId: discipline.id } },
              body,
            }),
          )
        : unwrap(await api.POST('/api/backoffice/v1/disciplines', { body }));
    },
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['disciplines'] });
      announce(discipline ? messages.common.saved : texts.created);
      onClose();
    },
    onError: report,
  });

  return (
    <FormDialog
      title={discipline ? texts.editTitle : texts.createTitle}
      submitLabel={discipline ? messages.common.save : messages.common.create}
      busy={save.isPending}
      failure={failure}
      onClose={onClose}
      onSubmit={form.handleSubmit((values) => {
        clear();
        save.mutate(values);
      })}
    >
      <TextInput
        label={texts.code}
        required
        {...form.register('code')}
        error={errors.code?.message}
      />
      <TextInput
        label={texts.label}
        required
        {...form.register('label')}
        error={errors.label?.message}
      />
      <NativeSelect
        label={texts.parent}
        {...form.register('parentId')}
        data={[
          { value: '', label: texts.root },
          ...all
            .filter((other) => other.id !== discipline?.id)
            .map((other) => ({ value: other.id, label: `${other.code} — ${other.label}` })),
        ]}
        error={errors.parentId?.message}
      />
      <Checkbox label={texts.active} {...form.register('active')} />
    </FormDialog>
  );
}

export function DisciplinesPage() {
  const api = useApi();
  const { isNational } = useSession();
  const [dialog, setDialog] = useState<{ discipline: Discipline | null } | null>(null);
  const query = useQuery({
    queryKey: ['disciplines'],
    // Lecture authentifiée : les disciplines désactivées sont renvoyées.
    queryFn: async () => unwrap(await api.GET('/api/public/v1/disciplines')),
  });
  const all = query.data ?? [];
  const ids = new Set(all.map((discipline) => discipline.id));

  function level(parentId: string | null) {
    const items = all.filter((d) =>
      parentId ? d.parentId === parentId : !d.parentId || !ids.has(d.parentId),
    );
    if (items.length === 0) {
      return null;
    }
    return (
      <ul>
        {items.map((discipline) => (
          <li key={discipline.id}>
            <Group gap="xs" my={4}>
              <Text component="span">
                {discipline.code} — {discipline.label}
              </Text>
              {discipline.active ? null : (
                <Badge color="dark" variant="outline">
                  {texts.inactive}
                </Badge>
              )}
              {isNational ? (
                <Button
                  variant="default"
                  size="compact-sm"
                  aria-label={texts.edit(discipline.label)}
                  onClick={() => setDialog({ discipline })}
                >
                  {texts.editShort}
                </Button>
              ) : null}
            </Group>
            {level(discipline.id)}
          </li>
        ))}
      </ul>
    );
  }

  return (
    <Stack>
      <PageTitle>{texts.title}</PageTitle>
      {isNational ? (
        <Group>
          <Button onClick={() => setDialog({ discipline: null })}>{texts.add}</Button>
        </Group>
      ) : null}
      <Loaded query={query}>
        {() => (all.length === 0 ? <Text>{texts.empty}</Text> : level(null))}
      </Loaded>
      {dialog ? (
        <DisciplineDialog
          discipline={dialog.discipline}
          all={all}
          onClose={() => setDialog(null)}
        />
      ) : null}
    </Stack>
  );
}
