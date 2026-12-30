# Contexte : racine du depot (docker build -f realisation/deploy/docker/backoffice.Dockerfile .).
FROM node:24.24.0-slim AS build
ENV COREPACK_ENABLE_DOWNLOAD_PROMPT=0
WORKDIR /app
COPY realisation/src/web/ ./
# corepack lit la version de pnpm dans packageManager (package.json).
RUN corepack enable && pnpm install --frozen-lockfile
RUN pnpm --filter @pnmt/backoffice build

FROM nginxinc/nginx-unprivileged:1.30.6-alpine
# Gabarit rendu dans /etc/nginx/conf.d au demarrage : meme image pour tous les environnements.
ENV NGINX_ENVSUBST_FILTER="^PNMT_" PNMT_CSP_CONNECT_SRC=""
COPY realisation/deploy/docker/backoffice.nginx.conf /etc/nginx/templates/default.conf.template
# Chaque environnement monte son /usr/share/nginx/html/config.json (adresses API et Keycloak).
COPY --from=build /app/apps/backoffice/dist /usr/share/nginx/html
USER 101
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=5s --retries=3 \
  CMD ["wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/"]
