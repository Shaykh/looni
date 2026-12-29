import { NativeSelect, TextInput } from '@mantine/core';
import type { UseFormRegisterReturn } from 'react-hook-form';
import { messages } from '../../messages/fr';
import type { Unit } from '../../shared/units';
import type { RoleCode } from '../auth/roles';
import { useSession } from '../auth/session';
import { assignableRoles, scopeRequired } from './rules';
import { scopeOptions } from './scope';

const texts = messages.users;

export function RoleFields({
  role,
  units,
  roleInput,
  scopeInput,
  endDateInput,
  errors,
}: {
  role: RoleCode;
  units: Unit[];
  roleInput: UseFormRegisterReturn;
  scopeInput: UseFormRegisterReturn;
  endDateInput: UseFormRegisterReturn;
  errors: { role?: string; scopeUnitId?: string; endDate?: string };
}) {
  const session = useSession();
  const required = scopeRequired(session.isNational, role);
  return (
    <>
      <NativeSelect
        label={texts.role}
        {...roleInput}
        data={assignableRoles(session.isNational).map((value) => ({
          value,
          label: messages.roles[value],
        }))}
        error={errors.role}
      />
      {role === 'national-admin' ? null : (
        <NativeSelect
          label={texts.scope}
          required={required}
          {...scopeInput}
          data={[
            { value: '', label: required ? texts.scopeRequiredChoose : texts.scopeNone },
            ...scopeOptions(units, session, role),
          ]}
          error={errors.scopeUnitId}
        />
      )}
      <TextInput
        type="date"
        label={texts.endDateOptional}
        {...endDateInput}
        error={errors.endDate}
      />
    </>
  );
}
