import { AppShellLayout } from '@pnmt/ui';
import { Outlet, type RouteObject } from 'react-router';
import { HomePage } from '../features/home/HomePage';
import { NotFoundPage } from '../features/not-found/NotFoundPage';
import { messages } from '../messages/fr';

function RootLayout() {
  return (
    <AppShellLayout header={messages.title}>
      <Outlet />
    </AppShellLayout>
  );
}

export const routes: RouteObject[] = [
  {
    element: <RootLayout />,
    children: [
      { path: '/', element: <HomePage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
];
