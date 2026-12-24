import type { MetadataRoute } from 'next';

// Evalue a chaque requete : la variable est lue a l'execution et non figee au build.
export const dynamic = 'force-dynamic';

export default function robots(): MetadataRoute.Robots {
  const indexingEnabled = process.env.PNMT_INDEXING_ENABLED === 'true';
  return {
    rules: indexingEnabled ? { userAgent: '*', allow: '/' } : { userAgent: '*', disallow: '/' },
  };
}
