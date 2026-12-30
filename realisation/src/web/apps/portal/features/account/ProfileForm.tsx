'use client';

import { zodResolver } from '@hookform/resolvers/zod';
import { Button, Checkbox, Stack, TextInput } from '@mantine/core';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { messages } from '../../messages/fr';
import { updateProfile } from './actions';
import { FormStatus } from './FormStatus';
import { profileSchema, type ActionResult, type ProfileValues } from './schemas';

export function ProfileForm({ defaultValues }: { defaultValues: ProfileValues }) {
  const [result, setResult] = useState<ActionResult>();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ProfileValues>({ resolver: zodResolver(profileSchema), defaultValues });

  const submit = handleSubmit(async (values) => {
    setResult(undefined);
    let outcome: ActionResult;
    try {
      outcome = await updateProfile(values);
    } catch {
      outcome = { ok: false, code: 'network' };
    }
    setResult(outcome);
    if (outcome.fields?.includes('displayName')) {
      setError('displayName', { message: messages.fieldRejected }, { shouldFocus: true });
    }
  });

  return (
    <form onSubmit={submit} noValidate aria-label={messages.profileTitle}>
      <Stack>
        <TextInput
          label={messages.displayName}
          autoComplete="name"
          required
          {...register('displayName')}
          error={errors.displayName?.message}
        />
        <Checkbox
          label={messages.optionalEmails}
          description={messages.mandatoryNotifications}
          {...register('email')}
        />
        <FormStatus result={result} success={messages.profileSaved} />
        <Button type="submit" loading={isSubmitting} w="fit-content">
          {messages.save}
        </Button>
      </Stack>
    </form>
  );
}
