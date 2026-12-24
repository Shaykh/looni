# Contexte : racine du depot (docker build -f realisation/deploy/docker/portal.Dockerfile .).
FROM node:24.24.0-slim AS build
ENV NEXT_TELEMETRY_DISABLED=1 COREPACK_ENABLE_DOWNLOAD_PROMPT=0
WORKDIR /app
COPY realisation/src/web/ ./
# corepack lit la version de pnpm dans packageManager (package.json).
RUN corepack enable && pnpm install --frozen-lockfile
RUN pnpm --filter @pnmt/portal build

FROM node:24.24.0-slim
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 HOSTNAME=0.0.0.0 PORT=3000
WORKDIR /app
COPY --from=build --chown=node:node /app/apps/portal/.next/standalone ./
COPY --from=build --chown=node:node /app/apps/portal/.next/static ./apps/portal/.next/static
USER node
EXPOSE 3000
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
  CMD ["node", "-e", "fetch('http://127.0.0.1:3000/api/health').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"]
CMD ["node", "apps/portal/server.js"]
