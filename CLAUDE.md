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

## Commandes (disponibles à partir de l'itération 00)

```
# dépendances locales
docker compose -f realisation/infra/local-dev/docker-compose.yml up -d
# backend
dotnet build realisation/src/backend/Pnmt.sln
dotnet test  realisation/src/backend/Pnmt.sln
# web (pnpm 10 requis : `npm i -g pnpm@10` ; via corepack, pnpm -C depuis la racine prend une autre version)
pnpm -C realisation/src/web install
pnpm -C realisation/src/web gen:api
pnpm -C realisation/src/web test
# contrat
npx @redocly/cli lint docs/api-reference/openapi.yaml
```

## Environnement

Poste Windows (PowerShell + Git Bash). Fins de ligne LF (voir `.gitattributes`) ; conserver encodage UTF-8 et fins de ligne des fichiers modifiés par script.

## Façon de travailler

- Aucun commit sans relecture explicite de l'utilisateur ; un accord pour un lot ne vaut pas pour le suivant.
- Message de commit : `Iteration NN : <sujet> (taches x a y)`.
- S'arrêter aux points d'arrêt des plans d'itération.
- Toute décision ou tout écart au plan est consigné dans `realisation/docs/implementation-notes/iteration-NN.md`, dans la même tâche.
- Réalisation : Opus orchestre et arbitre, sous-agent `implementeur` (Sonnet) exécute, sous-agent `relecteur` (Opus, contexte vierge) revoit ; deux tours de revue au maximum.
- Toute hypothèse est écrite et signalée ; ne rien inventer silencieusement.
- Contenus produits avec l'aide de l'IA : le signaler au client selon les modalités convenues (charte IA ASI).
