import '@mantine/core/styles.css';

import { Text } from '@mantine/core';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './app/App';
import { Providers } from './app/Providers';
import { loadConfig } from './config';
import { createAuthService, createUserManager } from './features/auth/authService';
import { messages } from './messages/fr';

const root = createRoot(document.getElementById('root')!);

loadConfig().then(
  (config) => {
    const auth = createAuthService(createUserManager(config));
    root.render(
      <StrictMode>
        <Providers banner={config.environmentBanner}>
          <App auth={auth} apiBaseUrl={config.apiBaseUrl} />
        </Providers>
      </StrictMode>,
    );
  },
  () => {
    root.render(
      <Providers>
        <Text component="main" role="alert" p="md">
          {messages.auth.config}
        </Text>
      </Providers>,
    );
  },
);
