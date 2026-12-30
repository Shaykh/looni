import type { NextRequest } from 'next/server';
import NextAuth from 'next-auth';
import { buildAuthOptions, readAuthConfig } from '../../../../auth';

// Options construites a chaque requete : les variables sont lues a l'execution, pas au build.
function handler(request: NextRequest, context: { params: Promise<{ nextauth: string[] }> }) {
  return NextAuth(request, context, buildAuthOptions(readAuthConfig()));
}

export { handler as GET, handler as POST };
