import { Alert, Card, Stack, Text, Title } from '@mantine/core';
import { messages } from '../../messages/fr';
import { AffiliationForm } from './AffiliationForm';
import type { MyProfile } from './api';
import { formatCivilDate, formatDay } from './format';
import { MfaLink } from './MfaLink';
import { ProfileForm } from './ProfileForm';

export interface AccountViewProps {
  profile: MyProfile;
  /** `null` si la liste des etablissements n'a pas pu etre chargee. */
  institutions: { id: string; name: string }[] | null;
}

export function AccountView({ profile, institutions }: AccountViewProps) {
  const affiliations = profile.affiliations ?? [];
  const requests = profile.affiliationRequests ?? [];
  return (
    <Stack gap="xl">
      <Section title={messages.profileTitle}>
        <Text>
          {messages.emailAddress} :{' '}
          <span style={{ overflowWrap: 'anywhere' }}>{profile.email}</span>
        </Text>
        <ProfileForm
          defaultValues={{
            displayName: profile.displayName,
            email: profile.notificationPreferences?.email ?? true,
          }}
        />
      </Section>

      <Section title={messages.rolesTitle}>
        <List>
          {profile.roles.map((assignment) => (
            <Item key={assignment.id} title={messages.role[assignment.role]}>
              <Text size="sm">
                {messages.scope} :{' '}
                {assignment.scopeUnitName ??
                  (assignment.scopeUnitId ? messages.unnamedScope : messages.platformScope)}
              </Text>
              {assignment.endDate ? (
                <Text size="sm">{messages.until(formatCivilDate(assignment.endDate))}</Text>
              ) : null}
            </Item>
          ))}
        </List>
      </Section>

      <Section title={messages.affiliationsTitle}>
        {affiliations.length === 0 ? (
          <Alert>{messages.noAffiliation}</Alert>
        ) : (
          <List>
            {affiliations.map((affiliation) => (
              <Item
                key={affiliation.id ?? `${affiliation.institutionId}-${affiliation.source}`}
                title={affiliation.institutionName ?? messages.unnamedInstitution}
              >
                <Text size="sm">{messages.affiliationStatus[affiliation.status]}</Text>
                <Text size="sm">{messages.affiliationSource[affiliation.source]}</Text>
                <Text size="sm">
                  {affiliation.endDate
                    ? messages.until(formatCivilDate(affiliation.endDate))
                    : messages.noEndDate}
                </Text>
              </Item>
            ))}
          </List>
        )}
      </Section>

      <Section title={messages.requestsTitle}>
        {requests.length === 0 ? (
          <Text>{messages.noRequest}</Text>
        ) : (
          <List>
            {requests.map((request) => (
              <Item key={request.id} title={request.institutionName ?? messages.unnamedInstitution}>
                {request.affiliationStatus ? (
                  <Text size="sm">{messages.affiliationStatus[request.affiliationStatus]}</Text>
                ) : null}
                <Text size="sm">{messages.requestStatus[request.status]}</Text>
                <Text size="sm">{messages.requestedOn(formatDay(request.requestedAt))}</Text>
                {request.endDate ? (
                  <Text size="sm">{messages.until(formatCivilDate(request.endDate))}</Text>
                ) : null}
                {request.reason ? (
                  <Text size="sm">
                    {messages.reason} : {request.reason}
                  </Text>
                ) : null}
              </Item>
            ))}
          </List>
        )}
      </Section>

      <Section title={messages.requestAffiliationTitle}>
        {institutions ? (
          <AffiliationForm institutions={institutions} />
        ) : (
          <Alert color="red" role="alert">
            {messages.institutionsUnavailable}
          </Alert>
        )}
      </Section>

      <Section title={messages.securityTitle}>
        <Text>{messages.mfaIntro}</Text>
        <MfaLink />
      </Section>
    </Stack>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section>
      <Stack gap="sm">
        <Title order={2} size="h3">
          {title}
        </Title>
        {children}
      </Stack>
    </section>
  );
}

function List({ children }: { children: React.ReactNode }) {
  return (
    <Stack component="ul" gap="sm" p={0} m={0} style={{ listStyle: 'none' }}>
      {children}
    </Stack>
  );
}

function Item({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <Card component="li" withBorder style={{ overflowWrap: 'anywhere' }}>
      <Text fw={700}>{title}</Text>
      {children}
    </Card>
  );
}
