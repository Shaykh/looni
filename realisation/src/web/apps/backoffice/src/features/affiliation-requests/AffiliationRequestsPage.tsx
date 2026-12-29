import { zodResolver } from '@hookform/resolvers/zod';
import {
  Button,
  Card,
  Group,
  NativeSelect,
  Stack,
  Text,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core';
import type { components } from '@pnmt/api-client/schema';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { unwrap, useApi } from '../../api/api';
import { messages } from '../../messages/fr';
import { useAnnounce } from '../../shared/Announcer';
import { addYears, formatDateTime, formatDay, today } from '../../shared/dates';
import { FormDialog } from '../../shared/Dialog';
import { Loaded, Loading } from '../../shared/Feedback';
import { useFailure } from '../../shared/forms';
import { Pager, useClampPage } from '../../shared/Pager';
import { PageTitle } from '../../shared/PageTitle';
import { optionalText, requiredText } from '../../shared/schemas';
import { useSession } from '../auth/session';

const texts = messages.requests;
const pageSize = 20;

type AffiliationRequest = components['schemas']['AffiliationRequest'];
type Status = AffiliationRequest['status'];
type Decision = 'approve' | 'reject';

function DecisionDialog({
  request,
  decision,
  onClose,
}: {
  request: AffiliationRequest;
  decision: Decision;
  onClose: () => void;
}) {
  const api = useApi();
  const client = useQueryClient();
  const announce = useAnnounce();
  const approve = decision === 'approve';
  const schema = z.object({
    endDate: approve
      ? z
          .string()
          .refine(
            (day) => day > today() && day <= addYears(today(), 5),
            messages.validation.withinFiveYears,
          )
      : z.string(),
    reason: approve ? optionalText(1000) : requiredText(1000),
  });
  type Values = z.infer<typeof schema>;
  const form = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { endDate: '', reason: '' },
  });
  const { failure, report, clear } = useFailure(form, approve ? ['endDate'] : ['reason']);
  const errors = form.formState.errors;
  const decide = useMutation({
    mutationFn: async (values: Values) =>
      unwrap(
        await api.POST('/api/backoffice/v1/affiliation-requests/{requestId}/decision', {
          params: { path: { requestId: request.id } },
          body: approve
            ? { decision, endDate: values.endDate }
            : { decision, reason: values.reason },
        }),
      ),
    onSuccess: async () => {
      await Promise.all(
        ['affiliation-requests', 'users', 'user'].map((key) =>
          client.invalidateQueries({ queryKey: [key] }),
        ),
      );
      announce(approve ? texts.approved : texts.rejected);
      onClose();
    },
    onError: async (error) => {
      report(error);
      // Déjà traitée par ailleurs : la liste est rafraîchie.
      await client.invalidateQueries({ queryKey: ['affiliation-requests'] });
    },
  });

  return (
    <FormDialog
      title={approve ? texts.approveTitle : texts.rejectTitle}
      submitLabel={approve ? texts.approve : texts.reject}
      busy={decide.isPending}
      failure={failure}
      danger={!approve}
      onClose={onClose}
      onSubmit={form.handleSubmit((values) => {
        clear();
        decide.mutate(values);
      })}
    >
      {approve ? (
        <TextInput
          type="date"
          label={texts.endDate}
          required
          {...form.register('endDate')}
          error={errors.endDate?.message}
        />
      ) : (
        <Textarea
          label={texts.reason}
          required
          {...form.register('reason')}
          error={errors.reason?.message}
        />
      )}
    </FormDialog>
  );
}

export function AffiliationRequestsPage() {
  const api = useApi();
  const { me } = useSession();
  const [filter, setFilter] = useState<{ status: Status; page: number }>({
    status: 'pending',
    page: 1,
  });
  const [dialog, setDialog] = useState<{
    request: AffiliationRequest;
    decision: Decision;
  } | null>(null);
  const requests = useQuery({
    queryKey: ['affiliation-requests', filter],
    placeholderData: keepPreviousData,
    queryFn: async () =>
      unwrap(
        await api.GET('/api/backoffice/v1/affiliation-requests', {
          params: { query: { ...filter, pageSize } },
        }),
      ),
  });

  useClampPage(requests.data, filter.page, (page) => setFilter({ ...filter, page }));

  return (
    <Stack>
      <PageTitle>{texts.title}</PageTitle>
      <NativeSelect
        label={texts.status}
        value={filter.status}
        onChange={(event) => setFilter({ status: event.currentTarget.value as Status, page: 1 })}
        data={Object.entries(texts.statuses).map(([value, label]) => ({ value, label }))}
      />
      <Loaded query={requests}>
        {(data) =>
          data.totalItems === 0 ? (
            <Text role="status">{texts.empty}</Text>
          ) : data.items.length === 0 ? (
            <Loading />
          ) : (
            <Stack>
              {data.items.map((request) => {
                const name = request.userDisplayName ?? request.userId;
                const rows = [
                  [messages.affiliations.institution, request.institutionName],
                  [
                    texts.requestedStatus,
                    request.affiliationStatus &&
                      messages.affiliations.statuses[request.affiliationStatus],
                  ],
                  [texts.studentNumber, request.studentNumber],
                  [texts.comment, request.comment],
                  [texts.requestedAt, formatDateTime(request.requestedAt)],
                  [texts.decidedAt, formatDateTime(request.decidedAt)],
                  [texts.endDate, formatDay(request.endDate)],
                  [texts.reason, request.reason],
                ].filter(([, value]) => value);
                return (
                  <Card key={request.id} withBorder component="article">
                    <Stack gap="xs">
                      <Title order={2} size="h4">
                        {name}
                      </Title>
                      {rows.map(([label, value]) => (
                        <Text size="sm" key={label} style={{ overflowWrap: 'anywhere' }}>
                          {label} : {value}
                        </Text>
                      ))}
                      {request.status !== 'pending' ? null : request.userId === me.id ? (
                        <Text size="sm">{texts.ownRequest}</Text>
                      ) : (
                        <Group>
                          <Button
                            aria-label={texts.approveLabel(name)}
                            onClick={() => setDialog({ request, decision: 'approve' })}
                          >
                            {texts.approve}
                          </Button>
                          <Button
                            variant="default"
                            aria-label={texts.rejectLabel(name)}
                            onClick={() => setDialog({ request, decision: 'reject' })}
                          >
                            {texts.reject}
                          </Button>
                        </Group>
                      )}
                    </Stack>
                  </Card>
                );
              })}
              <Pager
                page={data.page}
                pageSize={data.pageSize}
                totalItems={data.totalItems}
                onChange={(page) => setFilter({ ...filter, page })}
              />
            </Stack>
          )
        }
      </Loaded>
      {dialog ? <DecisionDialog {...dialog} onClose={() => setDialog(null)} /> : null}
    </Stack>
  );
}
