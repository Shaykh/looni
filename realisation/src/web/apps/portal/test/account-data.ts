import type { MyProfile } from '../features/account/api';

export const profile: MyProfile = {
  id: '0198a000-0000-7000-8000-00000000000a',
  email: 'awa@univ.example',
  displayName: 'Awa Test',
  roles: [
    { id: 'r1', role: 'reader', scopeUnitId: null },
    { id: 'r2', role: 'validator', scopeUnitId: 'u1', scopeUnitName: 'UFR Sciences' },
  ],
  affiliations: [
    {
      institutionId: 'i1',
      institutionName: 'Université A',
      status: 'student',
      source: 'email_domain',
      endDate: '2027-10-31',
    },
  ],
  affiliationRequests: [
    {
      id: 'q1',
      userId: 'u',
      institutionId: 'i2',
      institutionName: 'Université B',
      affiliationStatus: 'researcher',
      status: 'rejected',
      requestedAt: '2026-12-01T23:30:00Z',
      reason: 'Justificatif manquant',
    },
  ],
  notificationPreferences: { email: true, inApp: true },
};
