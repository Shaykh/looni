import type { NextConfig } from 'next';

const nextConfig: NextConfig = {
  output: 'standalone',
  poweredByHeader: false,
  reactStrictMode: true,
  transpilePackages: ['@pnmt/api-client', '@pnmt/ui'],
  // En developpement, Next journaliserait les arguments des Server Actions (saisies des formulaires).
  logging: { serverFunctions: false },
};

export default nextConfig;
