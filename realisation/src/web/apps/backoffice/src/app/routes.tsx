import type { RouteObject } from 'react-router';
import { AffiliationRequestsPage } from '../features/affiliation-requests/AffiliationRequestsPage';
import { DisciplinesPage } from '../features/disciplines/DisciplinesPage';
import { HomePage } from '../features/home/HomePage';
import { NotFoundPage } from '../features/not-found/NotFoundPage';
import { TreePage } from '../features/organizations/TreePage';
import { UnitPage } from '../features/organizations/UnitPage';
import { CreateUserPage } from '../features/users/CreateUserPage';
import { UserPage } from '../features/users/UserPage';
import { UsersPage } from '../features/users/UsersPage';
import { AdminOnly, RootLayout } from './RootLayout';

export const routes: RouteObject[] = [
  {
    element: <RootLayout />,
    children: [
      { path: '/', element: <HomePage /> },
      { path: '/referentiel', element: <TreePage /> },
      { path: '/referentiel/unites/:unitId', element: <UnitPage /> },
      { path: '/referentiel/disciplines', element: <DisciplinesPage /> },
      {
        element: <AdminOnly />,
        children: [
          { path: '/utilisateurs', element: <UsersPage /> },
          { path: '/utilisateurs/nouveau', element: <CreateUserPage /> },
          { path: '/utilisateurs/:userId', element: <UserPage /> },
          { path: '/demandes-affiliation', element: <AffiliationRequestsPage /> },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
];
