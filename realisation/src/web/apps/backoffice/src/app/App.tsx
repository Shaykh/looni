import { useMemo } from 'react';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { AuthGate, type AuthGateProps } from '../features/auth/AuthGate';
import { routes } from './routes';

// Créé après la connexion : l'adresse demandée est alors restaurée.
function Router() {
  const router = useMemo(() => createBrowserRouter(routes), []);
  return <RouterProvider router={router} />;
}

export function App(props: Omit<AuthGateProps, 'children'>) {
  return (
    <AuthGate {...props}>
      <Router />
    </AuthGate>
  );
}
