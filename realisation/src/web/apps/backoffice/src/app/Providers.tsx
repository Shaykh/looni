import { MantineProvider } from '@mantine/core';
import { cssVariablesResolver, EnvironmentBannerProvider, theme } from '@pnmt/ui';
import type { ReactNode } from 'react';

export function Providers({
  children,
  env,
  banner,
}: {
  children: ReactNode;
  env?: 'test';
  banner?: string;
}) {
  return (
    <MantineProvider theme={theme} env={env} cssVariablesResolver={cssVariablesResolver}>
      <EnvironmentBannerProvider text={banner}>{children}</EnvironmentBannerProvider>
    </MantineProvider>
  );
}
