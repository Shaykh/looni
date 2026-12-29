import { MantineProvider } from '@mantine/core';
import { cssVariablesResolver, theme } from '@pnmt/ui';
import type { ReactNode } from 'react';

export function Providers({ children, env }: { children: ReactNode; env?: 'test' }) {
  return (
    <MantineProvider theme={theme} env={env} cssVariablesResolver={cssVariablesResolver}>
      {children}
    </MantineProvider>
  );
}
