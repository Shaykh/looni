# CLAUDE.md — PNMT-CI

Plateforme Nationale des Mémoires et Thèses de Côte d'Ivoire. Méthode : skill « projet de A à Z » (cadrage → architecture → doc technique → specs → planning → réalisation tracée).

## Organisation du dépôt

- **Font foi** (racine) : `PNMT-CI-Architecture.md`, `PNMT-CI-Architecture-Technique.md` (DAT), `PNMT-CI-Guide-Conception-Technique.md`, `PNMT-CI-Securite.md` (rôles, `POL-xxx`), `PNMT-CI-Specifications-Fonctionnelles.md` (chapeau : personas, cycles de vie, recette, traçabilité) + `PNMT-CI-Specifications-Fonctionnelles-<Domaine>.md` (`RG-xxx`, `US-xxx`). Entrée : `cahier_besoins.txt`.
- **Contrats** (`docs/`) : `api-reference/openapi.yaml` (operationId, `x-policy`, `x-abac`), `events/catalogue-evenements.md`, `keycloak/realm-pnmt-dev.json`.
- **Pilotage** : `planning/` (README = découpage + statut, `iteration-NN-*.md`).
- **Réalisation** : `realisation/` (src, tests, infra, deploy, docs : notes de réalisation, revues, recette).
- Précédence : contrat > guide > code existant. Divergence → corriger d'abord le contrat.

## Stack

.NET 10 (monolithe modulaire, Minimal APIs, EF Core/PostgreSQL, Wolverine + RabbitMQ, Outbox), Next.js (portail) + React/Vite (back-office) en monorepo pnpm, OpenSearch, stockage objet S3 (Ceph RGW en production, ADR-002 du DAT), Keycloak, OCRmyPDF/Tesseract (substituable hybride ou IA, ADR-001 du DAT), Kubernetes, dépôt GitHub et CI GitHub Actions.

## Conventions essentielles

- Documents en français (accents) ; code et identifiants en anglais sans accent ; contrats : identifiants anglais, descriptions sans accent.
- Un module = un schéma PG + projet `Contracts` ; jamais de référence au code interne d'un autre module.
- Endpoint = `operationId` du contrat + `RequireAuthorization("POL-xxx")` + contrôle de portée dans le handler.
- Événement = entrée au catalogue + publication via Outbox (`IIntegrationEventPublisher`), payload sans donnée personnelle.
- Erreurs `problem+json` avec codes stables (catalogue : Guide A7).
- Aucune donnée personnelle dans les logs ; aucun secret commité (`.env.example` seulement).

## Commandes (vérifiées à l'itération 01)

```
# dépendances locales (Docker ; sur ce poste, dans WSL2)
docker compose -f realisation/infra/local-dev/docker-compose.yml up -d
# backend
dotnet build  realisation/src/backend/Pnmt.sln -c Release          # 0 avertissement exigé
dotnet format realisation/src/backend/Pnmt.sln --verify-no-changes
dotnet test   realisation/src/backend/Pnmt.sln --filter "Category!=Integration"
dotnet test   realisation/src/backend/Pnmt.sln --filter "Category=Integration"   # Docker requis ; campagne complète en CI, tests ciblés dans WSL ; aucune variable requise
# commandes d'installation de l'API (éprouvées en conteneur, pas par `dotnet run` ; ASPNETCORE_ENVIRONMENT=Development requis ; variables : local-onboarding.md)
dotnet run --project realisation/src/backend/src/Pnmt.Api -- --migrate           # migrations de tous les modules
dotnet run --project realisation/src/backend/src/Pnmt.Api -- --bootstrap-admin   # premier national-admin, avant --seed-demo
dotnet run --project realisation/src/backend/src/Pnmt.Api -- --seed-demo         # jeu fictif, si Pnmt:Seed:Enabled=true
# migration EF (depuis realisation/src/backend ; repasser les fichiers en LF sans BOM ; jamais réécrire une migration commitée)
dotnet ef migrations add <Nom> -p src/Modules/<M>/Pnmt.<M> -s src/Pnmt.Api -c <M>DbContext -o Infrastructure/Migrations
# recette (dans WSL, depuis realisation/deploy/recette ; procédure : realisation/docs/deployment/recette.md)
bash prepare.sh && docker compose up -d --wait && bash ../scripts/smoke-recette.sh https://pnmt.test
# web (pnpm 10 requis : `npm i -g pnpm@10` ; via corepack, pnpm -C depuis la racine prend une autre version)
pnpm -C realisation/src/web install --frozen-lockfile
pnpm -C realisation/src/web gen:api        # schema.d.ts versionné, doit rester identique
pnpm -C realisation/src/web lint && pnpm -C realisation/src/web format:check && pnpm -C realisation/src/web typecheck
pnpm -C realisation/src/web test && pnpm -C realisation/src/web build
# contrat
npx @redocly/cli lint docs/api-reference/openapi.yaml
# licences (listes blanches dans .github/licenses/, Guide C4)
(cd realisation/src/backend && dotnet tool restore && dotnet nuget-license -i Pnmt.sln -t -a ../../../.github/licenses/nuget-allowed-licenses.json -o Table)
(cd realisation/src/web && pnpm licenses list --json | node ../../../.github/licenses/check-npm-licenses.mjs)
```

## Environnement

Poste Windows (PowerShell + Git Bash). Fins de ligne LF (voir `.gitattributes`) ; conserver encodage UTF-8 et fins de ligne des fichiers modifiés par script.

## Façon de travailler

- Aucun commit sans relecture explicite de l'utilisateur ; un accord pour un lot ne vaut pas pour le suivant.
- Message de commit : `Iteration NN : <sujet> (taches x a y)`.
- S'arrêter aux points d'arrêt des plans d'itération.
- Toute décision ou tout écart au plan est consigné dans `realisation/docs/implementation-notes/iteration-NN.md`, dans la même tâche.
- Réalisation : Opus orchestre et arbitre, sous-agent `implementeur` (Sonnet) exécute, sous-agent `relecteur` (Opus, contexte vierge) revoit ; deux tours de revue au maximum. À partir de l'itération 02, revue unique en fin d'itération, avant la recette (itération 01 : par groupe de tâches).
- Toute hypothèse est écrite et signalée ; ne rien inventer silencieusement.
- Contenus produits avec l'aide de l'IA : le signaler au client selon les modalités convenues (charte IA ASI).
