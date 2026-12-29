import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Fieldset, Group, NativeSelect, Stack, Text, Textarea, Title } from '@mantine/core';
import type { components } from '@pnmt/api-client/schema';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useFieldArray, useForm } from 'react-hook-form';
import { z } from 'zod';
import { tagged, useApi, type Tagged } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { FailureAlert } from '../../shared/FailureAlert';
import { LoadError, Loading, RefreshWarning, isGone } from '../../shared/Feedback';
import { useFailure } from '../../shared/forms';
import { unitOptions, useAllUnits, type Unit } from '../../shared/units';
import { useSession } from '../auth/session';
import { lines } from './lines';

const texts = messages.settings;
const accessLevels = ['public', 'authenticated', 'institution', 'guests', 'none'] as const;

type Data = components['schemas']['InstitutionSettings'];

const schema = z.object({
  validationLevels: z.array(
    z.object({ kind: z.enum(['supervisor_opinion', 'validator']), unitId: z.string() }),
  ),
  defaultAccessPolicy: z.object({
    viewLevel: z.enum(accessLevels),
    downloadLevel: z.enum(accessLevels),
    recordVisibility: z.enum(['public', 'hidden']),
  }),
  emailDomains: z.string(),
  additionalRequiredFields: z.string(),
});
type Values = z.infer<typeof schema>;

const fields = [
  'validationLevels',
  'defaultAccessPolicy.viewLevel',
  'defaultAccessPolicy.downloadLevel',
  'defaultAccessPolicy.recordVisibility',
  'emailDomains',
  'additionalRequiredFields',
];

function SettingsForm({
  institution,
  units,
  snapshot,
  onReload,
  onSaved,
}: {
  institution: Unit;
  units: Unit[];
  snapshot: Tagged<Data>;
  onReload: () => Promise<boolean>;
  onSaved: (saved: Tagged<Data>) => void;
}) {
  const api = useApi();
  const client = useQueryClient();
  const announce = useAnnounce();
  const { isNational } = useSession();
  const current = snapshot.data;
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      validationLevels: [...current.validationLevels]
        .sort((a, b) => a.order - b.order)
        .map((level) => ({ kind: level.kind, unitId: level.unitId ?? '' })),
      defaultAccessPolicy: {
        viewLevel: current.defaultAccessPolicy.viewLevel,
        downloadLevel: current.defaultAccessPolicy.downloadLevel,
        recordVisibility: current.defaultAccessPolicy.recordVisibility,
      },
      emailDomains: (current.emailDomains ?? []).join('\n'),
      additionalRequiredFields: (current.additionalRequiredFields ?? []).join('\n'),
    },
  });
  const levels = useFieldArray({ control: form.control, name: 'validationLevels' });
  const { failure, report, clear } = useFailure(form, fields);
  const errors = form.formState.errors;
  const unitChoices = [
    { value: '', label: texts.anyUnit },
    ...unitOptions(units, (unit) => unit.institutionId === institution.id),
  ];

  const save = useMutation({
    mutationFn: async (values: Values) =>
      tagged(
        await api.PUT('/api/backoffice/v1/organizations/{unitId}/settings', {
          params: { path: { unitId: institution.id }, header: { 'If-Match': snapshot.etag } },
          body: {
            validationLevels: values.validationLevels.map((level, index) => ({
              order: index + 1,
              kind: level.kind,
              unitId: level.unitId || null,
            })),
            defaultAccessPolicy: {
              ...values.defaultAccessPolicy,
              licenseCode: current.defaultAccessPolicy.licenseCode,
            },
            // Absent : inchangés. Seul un national-admin les envoie (RG-006).
            emailDomains: isNational ? lines(values.emailDomains) : undefined,
            additionalRequiredFields: lines(values.additionalRequiredFields),
          },
        }),
      ),
    onSuccess: (saved) => {
      // La réponse porte la nouvelle version : aucune relecture n'est nécessaire.
      client.setQueryData(['settings', institution.id], saved);
      announce(texts.saved);
      onSaved(saved);
    },
    onError: report,
  });

  const accessOptions = accessLevels.map((value) => ({ value, label: texts.accessLevels[value] }));

  return (
    <form
      noValidate
      aria-labelledby="settings-title"
      onSubmit={form.handleSubmit((values) => {
        clear();
        save.mutate(values);
      })}
    >
      <Stack>
        <Fieldset legend={texts.levels}>
          <Stack>
            {levels.fields.length === 0 ? <Text size="sm">{texts.noLevel}</Text> : null}
            {levels.fields.map((field, index) => (
              <Fieldset key={field.id} legend={texts.level(index + 1)} variant="unstyled">
                <Group align="flex-end">
                  <NativeSelect
                    label={texts.kind}
                    {...form.register(`validationLevels.${index}.kind`)}
                    data={(['supervisor_opinion', 'validator'] as const).map((value) => ({
                      value,
                      label: texts.kinds[value],
                    }))}
                  />
                  <NativeSelect
                    label={texts.levelUnit}
                    maw="100%"
                    {...form.register(`validationLevels.${index}.unitId`)}
                    data={unitChoices}
                  />
                  <Button
                    variant="default"
                    disabled={index === 0}
                    aria-label={texts.up(index + 1)}
                    onClick={() => levels.move(index, index - 1)}
                  >
                    <span aria-hidden>↑</span>
                  </Button>
                  <Button
                    variant="default"
                    disabled={index === levels.fields.length - 1}
                    aria-label={texts.down(index + 1)}
                    onClick={() => levels.move(index, index + 1)}
                  >
                    <span aria-hidden>↓</span>
                  </Button>
                  <Button
                    variant="default"
                    aria-label={texts.remove(index + 1)}
                    onClick={() => levels.remove(index)}
                  >
                    <span aria-hidden>×</span>
                  </Button>
                </Group>
              </Fieldset>
            ))}
            {errors.validationLevels?.message ? (
              <Text size="sm" c="red.9" role="alert">
                {errors.validationLevels.message}
              </Text>
            ) : null}
            <Group>
              <Button
                variant="default"
                onClick={() => levels.append({ kind: 'validator', unitId: '' })}
              >
                {texts.addLevel}
              </Button>
            </Group>
          </Stack>
        </Fieldset>
        <Fieldset legend={texts.policy}>
          <Stack>
            <NativeSelect
              label={texts.viewLevel}
              {...form.register('defaultAccessPolicy.viewLevel')}
              data={accessOptions}
              error={errors.defaultAccessPolicy?.viewLevel?.message}
            />
            <NativeSelect
              label={texts.downloadLevel}
              {...form.register('defaultAccessPolicy.downloadLevel')}
              data={accessOptions}
              error={errors.defaultAccessPolicy?.downloadLevel?.message}
            />
            <NativeSelect
              label={texts.visibility}
              {...form.register('defaultAccessPolicy.recordVisibility')}
              data={(['public', 'hidden'] as const).map((value) => ({
                value,
                label: texts.visibilities[value],
              }))}
              error={errors.defaultAccessPolicy?.recordVisibility?.message}
            />
          </Stack>
        </Fieldset>
        <Textarea
          label={messages.organizations.emailDomains}
          description={
            isNational
              ? messages.organizations.emailDomainsHelp
              : messages.organizations.emailDomainsReadOnly
          }
          readOnly={!isNational}
          autosize
          minRows={2}
          {...form.register('emailDomains')}
          error={errors.emailDomains?.message}
        />
        <Textarea
          label={texts.additionalFields}
          description={texts.additionalFieldsHelp}
          autosize
          minRows={2}
          {...form.register('additionalRequiredFields')}
          error={errors.additionalRequiredFields?.message}
        />
        <FailureAlert failure={failure} onReload={onReload} />
        <Group>
          <Button type="submit" loading={save.isPending}>
            {messages.common.save}
          </Button>
        </Group>
      </Stack>
    </form>
  );
}

export function Settings({ institution }: { institution: Unit }) {
  const api = useApi();
  // La liste précède le formulaire : sinon l'unité d'un niveau s'afficherait « Non précisée ».
  const units = useAllUnits();
  const settings = useQuery({
    queryKey: ['settings', institution.id],
    queryFn: async () =>
      tagged(
        await api.GET('/api/backoffice/v1/organizations/{unitId}/settings', {
          params: { path: { unitId: institution.id } },
        }),
      ),
  });
  // La saisie part d'une version figée ; seul un rechargement demandé la remplace.
  const [loaded, setLoaded] = useState<{ value: Tagged<Data>; version: number } | null>(null);
  if (settings.data && loaded === null) {
    setLoaded({ value: settings.data, version: 0 });
  }

  async function reload() {
    // En échec, refetch rend l'ancienne donnée : elle ne doit pas remplacer la saisie.
    const result = await settings.refetch();
    if (!result.isSuccess) {
      return false;
    }
    setLoaded({ value: result.data, version: (loaded?.version ?? 0) + 1 });
    return true;
  }

  function replace(value: Tagged<Data>) {
    setLoaded((previous) => ({ value, version: (previous?.version ?? 0) + 1 }));
  }

  const failed = settings.isError ? settings : units.isError ? units : null;
  const gone = failed !== null && isGone(failed.error);
  const retry = () => void failed?.refetch();

  return (
    <section aria-labelledby="settings-title">
      <Title order={2} size="h3" id="settings-title" mb="sm">
        {texts.title}
      </Title>
      {loaded && units.data && !gone ? (
        <>
          {failed ? <RefreshWarning error={failed.error} onRetry={retry} /> : null}
          <SettingsForm
            key={loaded.version}
            institution={institution}
            units={units.data}
            snapshot={loaded.value}
            onReload={reload}
            onSaved={replace}
          />
        </>
      ) : failed ? (
        <LoadError error={failed.error} onRetry={retry} />
      ) : (
        <Loading />
      )}
    </section>
  );
}
