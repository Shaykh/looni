'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Button, NativeSelect, Stack, Textarea, TextInput } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { messages } from '../../messages/fr';
import { requestAffiliation } from './actions';
import { FormStatus } from './FormStatus';
import {
  affiliationSchema,
  affiliationStatuses,
  type ActionResult,
  type AffiliationValues,
} from './schemas';

const fields = ['institutionId', 'status', 'studentNumber', 'comment'] as const;
const empty: AffiliationValues = {
  institutionId: '',
  status: '' as AffiliationValues['status'],
  studentNumber: '',
  comment: '',
};

export function AffiliationForm({
  institutions,
}: {
  institutions: { id: string; name: string }[];
}) {
  const [result, setResult] = useState<ActionResult>();
  const {
    register,
    handleSubmit,
    setError,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<AffiliationValues>({
    resolver: zodResolver(affiliationSchema),
    defaultValues: empty,
  });

  const submit = handleSubmit(async (values) => {
    setResult(undefined);
    let outcome: ActionResult;
    try {
      outcome = await requestAffiliation(values);
    } catch {
      outcome = { ok: false, code: 'network' };
    }
    setResult(outcome);
    // La saisie n'est effacee qu'apres un succes.
    if (outcome.ok) {
      reset(empty);
      return;
    }
    fields
      .filter((field) => outcome.fields?.includes(field))
      .forEach((field, index) =>
        setError(
          field,
          {
            message:
              field === 'institutionId' ? messages.institutionRejected : messages.fieldRejected,
          },
          { shouldFocus: index === 0 },
        ),
      );
  });

  return (
    <form onSubmit={submit} noValidate aria-label={messages.requestAffiliationTitle}>
      <Stack>
        <NativeSelect
          label={messages.institution}
          required
          data={[
            { value: '', label: messages.choose },
            ...institutions.map(({ id, name }) => ({ value: id, label: name })),
          ]}
          {...register('institutionId')}
          error={errors.institutionId?.message}
        />
        <NativeSelect
          label={messages.status}
          required
          data={[
            { value: '', label: messages.choose },
            ...affiliationStatuses.map((value) => ({
              value,
              label: messages.affiliationStatus[value],
            })),
          ]}
          {...register('status')}
          error={errors.status?.message}
        />
        <TextInput
          label={messages.studentNumber}
          autoComplete="off"
          {...register('studentNumber')}
          error={errors.studentNumber?.message}
        />
        <Textarea
          label={messages.comment}
          autosize
          minRows={3}
          {...register('comment')}
          error={errors.comment?.message}
        />
        <FormStatus result={result} success={messages.affiliationRequested} />
        <Button type="submit" loading={isSubmitting} w="fit-content">
          {messages.sendRequest}
        </Button>
      </Stack>
    </form>
  );
}
