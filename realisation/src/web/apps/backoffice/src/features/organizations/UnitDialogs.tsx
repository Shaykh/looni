import { zodResolver } from '@hookform/resolvers/zod';
import { NativeSelect, Text, Textarea, TextInput } from '@mantine/core';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import type { components } from '@pnmt/api-client/schema';
import { useForm } from 'react-hook-form';
import { useNavigate } from 'react-router';
import { z } from 'zod';
import { tagged, unwrap, useApi, type Tagged } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { FormDialog } from '../../shared/Dialog';
import { useFailure } from '../../shared/forms';
import { optionalText, requiredText, websiteText } from '../../shared/schemas';
import { childTypes, unitOptions, useAllUnits, type Unit, type UnitType } from '../../shared/units';
import { useSession } from '../auth/session';
import { useInvalidateUnits } from './api';

const texts = messages.organizations;

type Update = components['schemas']['OrganizationUnitUpdate'];

export interface UnitDialogProps {
  /** Unité et ETag lus à l'ouverture : jamais rafraîchis à l'insu de la saisie. */
  snapshot: Tagged<Unit>;
  onClose: () => void;
  onReload: () => Promise<boolean>;
}

function useUpdateUnit(snapshot: Tagged<Unit>, onClose: () => void, report: (e: unknown) => void) {
  const api = useApi();
  const announce = useAnnounce();
  const invalidate = useInvalidateUnits();
  const client = useQueryClient();
  return useMutation({
    mutationFn: async (body: Update) =>
      tagged(
        await api.PATCH('/api/backoffice/v1/organizations/{unitId}', {
          params: { path: { unitId: snapshot.data.id }, header: { 'If-Match': snapshot.etag } },
          body,
        }),
      ),
    onSuccess: async (saved) => {
      // Version de la réponse : une relecture en échec ne doit pas laisser l'ancien ETag.
      client.setQueryData(['unit', saved.data.id], saved);
      await invalidate();
      announce(messages.common.saved);
      onClose();
    },
    onError: report,
  });
}

export function EditUnitDialog({ snapshot, onClose, onReload }: UnitDialogProps) {
  const unit = snapshot.data;
  const root = !unit.parentId;
  const schema = z.object({
    name: requiredText(300),
    acronym: root ? requiredText(30) : optionalText(30),
    city: optionalText(100),
    website: websiteText,
    changeReason: optionalText(1000),
  });
  type Values = z.infer<typeof schema>;
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      name: unit.name,
      acronym: unit.acronym ?? '',
      city: unit.city ?? '',
      website: unit.website ?? '',
      changeReason: '',
    },
  });
  const { failure, report, refuse, clear } = useFailure(form, Object.keys(schema.shape));
  const update = useUpdateUnit(snapshot, onClose, report);
  const errors = form.formState.errors;

  return (
    <FormDialog
      title={texts.editTitle}
      submitLabel={messages.common.save}
      busy={update.isPending}
      failure={failure}
      onClose={onClose}
      onReload={onReload}
      onSubmit={form.handleSubmit((values) => {
        clear();
        // Seules les valeurs changées partent.
        const body: Update = {};
        if (values.name !== unit.name) body.name = values.name;
        if (values.acronym !== (unit.acronym ?? '')) body.acronym = values.acronym;
        if (root && values.city !== (unit.city ?? '')) body.city = values.city;
        if (root && values.website !== (unit.website ?? '')) body.website = values.website;
        if (Object.keys(body).length === 0) {
          refuse(messages.validation.nothingChanged);
          return;
        }
        const historised = body.name !== undefined || body.acronym !== undefined;
        if (historised && !values.changeReason) {
          form.setError(
            'changeReason',
            { message: messages.validation.required },
            { shouldFocus: true },
          );
          return;
        }
        if (values.changeReason) body.changeReason = values.changeReason;
        update.mutate(body);
      })}
    >
      <TextInput
        label={texts.name}
        required
        {...form.register('name')}
        error={errors.name?.message}
      />
      <TextInput
        label={texts.acronym}
        required={root}
        {...form.register('acronym')}
        error={errors.acronym?.message}
      />
      {root ? (
        <>
          <TextInput label={texts.city} {...form.register('city')} error={errors.city?.message} />
          <TextInput
            label={texts.website}
            type="url"
            {...form.register('website')}
            error={errors.website?.message}
          />
        </>
      ) : null}
      <Textarea
        label={texts.reason}
        {...form.register('changeReason')}
        error={errors.changeReason?.message}
      />
    </FormDialog>
  );
}

const reasonSchema = z.object({
  parentId: z.string(),
  validTo: z.string(),
  changeReason: requiredText(1000),
});
type ReasonValues = z.infer<typeof reasonSchema>;

/** Déplacement, désactivation et réactivation : toujours avec un motif. */
export function UnitActionDialog({
  snapshot,
  action,
  onClose,
  onReload,
}: UnitDialogProps & { action: 'move' | 'deactivate' | 'reactivate' }) {
  const unit = snapshot.data;
  const session = useSession();
  const units = useAllUnits(action === 'move');
  const form = useForm<ReasonValues>({
    resolver: zodResolver(reasonSchema),
    defaultValues: { parentId: '', validTo: '', changeReason: '' },
  });
  const { failure, report, clear } = useFailure(form, Object.keys(reasonSchema.shape));
  const update = useUpdateUnit(snapshot, onClose, report);
  const errors = form.formState.errors;

  // Parents possibles : actifs, compatibles et dans la portée de l'acteur (H5). Les types autorisés (RG-002)
  // excluent d'eux-mêmes l'unité et ses descendants.
  const parents = unitOptions(
    units.data ?? [],
    (other) =>
      other.active &&
      other.id !== unit.parentId &&
      (session.isNational || session.adminInstitutionIds.includes(other.institutionId ?? '')) &&
      childTypes(other).includes(unit.type),
  );
  const title = {
    move: texts.moveTitle,
    deactivate: texts.deactivateTitle,
    reactivate: texts.reactivateTitle,
  }[action];
  const submit = { move: texts.move, deactivate: texts.deactivate, reactivate: texts.reactivate };

  return (
    <FormDialog
      title={title}
      submitLabel={submit[action]}
      busy={update.isPending}
      failure={failure}
      danger={action === 'deactivate'}
      onClose={onClose}
      onReload={onReload}
      onSubmit={form.handleSubmit((values) => {
        clear();
        const changeReason = values.changeReason;
        if (action === 'move') {
          if (!values.parentId) {
            form.setError(
              'parentId',
              { message: messages.validation.required },
              { shouldFocus: true },
            );
            return;
          }
          update.mutate({ parentId: values.parentId, changeReason });
        } else if (action === 'deactivate') {
          update.mutate({ active: false, validTo: values.validTo || undefined, changeReason });
        } else {
          update.mutate({ active: true, changeReason });
        }
      })}
    >
      {action === 'deactivate' ? <Text>{texts.deactivateText}</Text> : null}
      {action === 'move' ? (
        <NativeSelect
          label={texts.parent}
          required
          {...form.register('parentId')}
          data={[{ value: '', label: messages.common.choose }, ...parents]}
          error={errors.parentId?.message}
        />
      ) : null}
      {action === 'deactivate' ? (
        <TextInput
          type="date"
          label={texts.deactivationDate}
          {...form.register('validTo')}
          error={errors.validTo?.message}
        />
      ) : null}
      <Textarea
        label={texts.reason}
        required
        {...form.register('changeReason')}
        error={errors.changeReason?.message}
      />
    </FormDialog>
  );
}

export function ChildDialog({ parent, onClose }: { parent: Unit; onClose: () => void }) {
  const api = useApi();
  const navigate = useNavigate();
  const announce = useAnnounce();
  const invalidate = useInvalidateUnits();
  const types = childTypes(parent);
  const schema = z.object({
    type: z.string(),
    name: requiredText(300),
    acronym: optionalText(30),
    validFrom: z.string(),
  });
  type Values = z.infer<typeof schema>;
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { type: types[0], name: '', acronym: '', validFrom: '' },
  });
  const { failure, report, clear } = useFailure(form, Object.keys(schema.shape));
  const errors = form.formState.errors;
  const create = useMutation({
    mutationFn: async (values: Values) =>
      unwrap(
        await api.POST('/api/backoffice/v1/organizations/{unitId}/children', {
          params: { path: { unitId: parent.id } },
          body: {
            type: values.type as UnitType,
            name: values.name,
            acronym: values.acronym || undefined,
            validFrom: values.validFrom || undefined,
          },
        }),
      ),
    onSuccess: async (unit) => {
      await invalidate();
      onClose();
      await navigate(`/referentiel/unites/${unit.id}`);
      announce(texts.created);
    },
    onError: report,
  });

  return (
    <FormDialog
      title={texts.addChild}
      submitLabel={messages.common.create}
      busy={create.isPending}
      failure={failure}
      onClose={onClose}
      onSubmit={form.handleSubmit((values) => {
        clear();
        create.mutate(values);
      })}
    >
      <NativeSelect
        label={texts.type}
        {...form.register('type')}
        data={types.map((value) => ({ value, label: messages.unitTypes[value] }))}
        error={errors.type?.message}
      />
      <TextInput
        label={texts.name}
        required
        {...form.register('name')}
        error={errors.name?.message}
      />
      <TextInput
        label={texts.acronym}
        {...form.register('acronym')}
        error={errors.acronym?.message}
      />
      <TextInput
        type="date"
        label={texts.validFrom}
        {...form.register('validFrom')}
        error={errors.validFrom?.message}
      />
    </FormDialog>
  );
}
