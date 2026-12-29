import { zodResolver } from '@hookform/resolvers/zod';
import { NativeSelect, Textarea, TextInput } from '@mantine/core';
import { useMutation } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { useNavigate } from 'react-router';
import { z } from 'zod';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { FormDialog } from '../../shared/Dialog';
import { useFailure } from '../../shared/forms';
import { optionalText, requiredText, websiteText } from '../../shared/schemas';
import { useInvalidateUnits } from './api';
import { lines } from './lines';

const texts = messages.organizations;

const schema = z.object({
  name: requiredText(300),
  acronym: requiredText(30),
  type: z.enum(['university', 'school', 'institute']),
  sector: z.enum(['public', 'private']),
  city: optionalText(100),
  website: websiteText,
  emailDomains: z.string(),
});

type Values = z.infer<typeof schema>;

export function InstitutionDialog({ onClose }: { onClose: () => void }) {
  const api = useApi();
  const navigate = useNavigate();
  const announce = useAnnounce();
  const invalidate = useInvalidateUnits();
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: {
      name: '',
      acronym: '',
      type: 'university',
      sector: 'public',
      city: '',
      website: '',
      emailDomains: '',
    },
  });
  const { failure, report, clear } = useFailure(form, Object.keys(schema.shape));
  const errors = form.formState.errors;

  const create = useMutation({
    mutationFn: async (values: Values) =>
      unwrap(
        await api.POST('/api/backoffice/v1/organizations', {
          body: {
            name: values.name,
            acronym: values.acronym,
            type: values.type,
            sector: values.sector,
            city: values.city || undefined,
            website: values.website || undefined,
            emailDomains: lines(values.emailDomains),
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
      title={texts.newInstitution}
      submitLabel={messages.common.create}
      busy={create.isPending}
      failure={failure}
      onClose={onClose}
      onSubmit={form.handleSubmit((values) => {
        clear();
        create.mutate(values);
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
        required
        {...form.register('acronym')}
        error={errors.acronym?.message}
      />
      <NativeSelect
        label={texts.type}
        {...form.register('type')}
        data={(['university', 'school', 'institute'] as const).map((value) => ({
          value,
          label: messages.unitTypes[value],
        }))}
        error={errors.type?.message}
      />
      <NativeSelect
        label={texts.sector}
        {...form.register('sector')}
        data={(['public', 'private'] as const).map((value) => ({
          value,
          label: messages.sectors[value],
        }))}
        error={errors.sector?.message}
      />
      <TextInput label={texts.city} {...form.register('city')} error={errors.city?.message} />
      <TextInput
        label={texts.website}
        type="url"
        {...form.register('website')}
        error={errors.website?.message}
      />
      <Textarea
        label={texts.emailDomains}
        description={texts.emailDomainsHelp}
        autosize
        minRows={2}
        {...form.register('emailDomains')}
        error={errors.emailDomains?.message}
      />
    </FormDialog>
  );
}
