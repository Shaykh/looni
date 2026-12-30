# PNMT-CI — Conception technique de la solution « telle que réalisée »

> Version 0.2 · 2026-12-30 · Itération 01 (référentiel et identité). Rédigé avec l'aide de l'IA, à relire.
> Ce document **décrit** ce qui existe dans le dépôt ; il ne fait pas foi. Précédence : contrats (`docs/`), DAT, Guide de conception, Sécurité. Détail et preuves : `implementation-notes/iteration-00.md` et `iteration-01.md`. Poste de développement : `development/local-onboarding.md`. Recette : `deployment/recette.md`.

## 1. Vue de la solution

Monolithe modulaire .NET 10 et workers, portail public et back-office. Quatre modules sur douze sont réalisés : **Organization, Access, Audit, Notification**. Les huit autres (Catalog, Digitization, Discovery, Ingestion, Preservation, Reporting, Rights, Workflow) sont des coquilles vides.

```
realisation/
├── contract-coverage.json        # operationId → itération prévue
├── infra/local-dev/              # Docker Compose de développement
├── deploy/{docker,recette,scripts}
└── src/
    ├── backend/                  # Pnmt.sln
    │   ├── src/{Pnmt.Api,Pnmt.Workers}
    │   ├── src/BuildingBlocks/   # Pnmt.SharedKernel, Pnmt.Infrastructure.Common
    │   ├── src/Modules/          # 12 modules + 12 projets Contracts
    │   └── tests/                # 6 projets
    └── web/                      # apps/{portal,backoffice}, packages/{api-client,ui,config}
```

### 1.1 Hôtes et commandes

| Hôte | Rôle | Santé |
|---|---|---|
| `Pnmt.Api` | API HTTP | `/health/live` ; `/health/ready` (PostgreSQL, RabbitMQ, S3) ; `/openapi/v1.json` en `Development` et `Test` |
| `Pnmt.Workers` | Traitements ; `WORKER_PROFILE` obligatoire (`ingestion`, `ocr`, `indexing`, `background`, `ai-extraction`). Seul `background` a aujourd'hui une activité : courriels et tâches quotidiennes | `/health/live` |

| Commande de `Pnmt.Api` | Effet |
|---|---|
| `--migrate` | Applique les migrations de tous les modules |
| `--bootstrap-admin` | Crée le premier `national-admin` ; refusé s'il en existe un |
| `--seed-demo` | Sème le jeu fictif si `Pnmt:Seed:Enabled` vaut vrai ; rejouable |

### 1.2 Modules réalisés

| Module | Contenu | Schéma et tables |
|---|---|---|
| Organization | Établissements, unités (arbre, déplacement, désactivation, historique), disciplines, paramètres, domaines de courriel | `organization` : `unit`, `unit_closure`, `unit_history`, `discipline`, `institution_settings`, `institution_email_domain` |
| Access | Comptes, rôles avec portée, affiliations et demandes, profil, sujet et droits effectifs, recopie vers Keycloak | `access` : `user_profile`, `role_assignment`, `affiliation`, `affiliation_request`, `pending_activation`, `account_expiry_mark`, `scheduled_job` |
| Audit | Écriture du journal, sans consultation (itération 06) | `audit` : `audit_entry` (partitions mensuelles), `scheduled_job` |
| Notification | Courriels d'affiliation, de rôle et de préavis, historique d'envoi | `notification` : `notification`, `scheduled_job` |

Tâches quotidiennes (01:00 UTC, rattrapage au démarrage, une seule instance par verrou PostgreSQL) : comptes échus, échéances d'affiliation, effacement des numéros d'étudiant, partitions d'audit, purge de l'historique des notifications.

## 2. Mécanismes transverses

| Sujet | Réalisé |
|---|---|
| Commandes | Endpoint → bus Wolverine → handler ; validation FluentValidation à messages français ; `Result` ; un échec n'enregistre rien |
| Erreurs | problem+json à codes stables (Guide A7), 401, 403 et requêtes illisibles compris |
| Concurrence | `ETag` / `If-Match` (412) ; verrous et contraintes PostgreSQL pour les invariants |
| Événements | Outbox/Inbox PostgreSQL (schéma `wolverine`), échanges `pnmt.events` et `pnmt.commands`, files quorum par consommateur avec DLQ |
| Reprises | 1 s, 10 s, 1 min, 5 min, 5 min, puis `<file>.dlq` |
| Audit | `[Audited]` sur les commandes et endpoints, refus compris ; entrée écrite par message durable |
| Cache | Droits d'un sujet : 10 s en mémoire, 50 s dans Valkey |
| Stockage | `IObjectStorage` sur l'API S3 ; aucun usage métier avant l'itération 02 |
| Observabilité | Serilog JSON, OpenTelemetry (OTLP si `OTEL_EXPORTER_OTLP_ENDPOINT`) |

## 3. Conventions effectives

- `TreatWarningsAsErrors`, analyseurs, versions NuGet centralisées avec épinglage transitif ; exceptions justifiées dans `.editorconfig`.
- Tests d'architecture : un module n'accède à un autre que par `Contracts` ; `Domain` sans dépendance technique ; `Application` ne dépend pas d'`Infrastructure`.
- Migrations EF par module, jamais réécrites une fois commitées.
- Secrets hors du dépôt : user-secrets, variables d'environnement, `.env` non suivi.
- Web : TypeScript strict, textes dans `messages/fr.ts`, client et types générés depuis le contrat.

## 4. Contrats et tests de contrat

Contrat OpenAPI v0.3 : 91 opérations, dont les **25 de l'itération 01 sont implémentées** (`currentIteration` = 1). `Pnmt.ContractTests` vérifie que tout endpoint exposé est au contrat (méthode, chemin, politique), que toute opération due est implémentée, que les événements déclarés suivent le catalogue et que les codes d'erreur suivent le Guide A7. `schema.d.ts` est régénéré et comparé en CI.

Événements publiés : `organization.unit-created`, `unit-updated` ; `access.role-assigned`, `role-revoked`, `affiliation-requested`, `affiliation-request-decided`, `affiliation-changed`, `affiliation-expiring`, `provider-account-expiring` (tous `.v1`). Commande : `pnmt.notification.send`.

## 5. Données sensibles

- Numéro d'étudiant chiffré en base (clé de 32 octets fournie à l'API, versionnée), effacé par la tâche quotidienne à l'échéance prévue.
- Journal d'audit en ajout seul : `UPDATE`, `DELETE` et `TRUNCATE` refusés par déclencheurs. Limite : l'application se connecte en propriétaire de la base.
- Ni événement ni journal applicatif ne porte de donnée personnelle.
- Historique des notifications purgé à 6 mois.

## 6. Sécurité

- JWT du realm `pnmt`, audience `pnmt-api`. **La base décide des droits** : les rôles du jeton ne suffisent pas ; statut du compte, affectations et portées sont relus (60 s au plus d'écart).
- Politiques définies : POL-001 à 008 et POL-034. Les autres refusent tout jusqu'à leur itération.
- Portée contrôlée dans le handler (`IScopeGuard`), listes filtrées (`IScopeFilter`).
- Second facteur (TOTP) par élévation `acr_values=mfa`, exigé par l'API pour les cinq rôles sensibles (`auth.mfa-required`).
- Le compte de service `pnmt-api-admin` gère les utilisateurs, ni les clients ni les rôles du realm. Son secret est fourni à l'API et à tous les workers.
- Création de compte compensée si la base échoue ; recopie vers Keycloak par message durable.

## 7. Clients web

| Élément | Réalisé |
|---|---|
| Portail (Next.js, `next-auth` 4) | Accueil, à propos, mentions légales, connexion, « Mon compte » (profil, demande d'affiliation, préférences). Session serveur : 8 h au plus, 30 min sans activité ; aucun jeton dans le HTML ni dans une URL |
| Back-office (React, Vite, `oidc-client-ts`) | Référentiel (arbre, unité, paramètres, historique), disciplines, utilisateurs (liste, création, rôles, affiliations), demandes d'affiliation. Jetons en mémoire ; configuration lue dans `/config.json` |
| `packages/api-client`, `ui`, `config` | Client typé généré, thème et composants Mantine, outillage |

Tests Vitest, axe compris. Pas de test Playwright.

## 8. Environnements

| Environnement | Composition |
|---|---|
| Local | `infra/local-dev` : PostgreSQL 17.12, RabbitMQ 4.4.2, RustFS 1.1.0, OpenSearch 2.19.9, Valkey 8.1.13, Keycloak 26.8.4 (`start-dev`), ClamAV 1.5.5, Mailpit 1.35.1, SFTP |
| Recette provisoire | `deploy/recette` : les quatre images, PostgreSQL, RabbitMQ, RustFS, Valkey, Keycloak en mode production configuré par `keycloak-config-cli` depuis le realm du dépôt, Mailpit en STARTTLS ; seul Caddy est exposé, en HTTPS, avec une autorité privée. Environ 1,6 Go de mémoire |
| Production | Kubernetes et Ceph RGW (ADR-002) : itération 09 |

## 9. Intégration continue

| Fichier | Contenu |
|---|---|
| `ci.yml` | Pull requests, `main` et `develop` : `contracts-lint`, `backend`, `backend-integration`, `web`, `security` (gitleaks, vulnérabilités, licences), agrégés par `ci` |
| `images.yml` | `main`, tags `v*`, manuel : images `pnmt-{api,workers,portal,backoffice}` ; publication sur GHCR depuis `main` et les tags seulement |
| `codeql.yml` | C# et JavaScript/TypeScript |

Restent pour l'itération 09 : SBOM, Trivy, signature des images, couverture publiée.

## 10. Décisions

Décisions de l'itération 00 (D1 à D8) et de l'itération 01 : dans leurs plans et notes. Les principales en vigueur : schéma commun `wolverine` (D1), CI GitHub Actions et GHCR (D2), couverture progressive du contrat (D3), bibliothèques libres (D6), stockage objet (ADR-002). Les réserves Docker de l'itération 00 (D8) sont levées, sauf `dotnet run` contre le Compose local (note de l'itération 01, Task 17, Step 4).

### Versions et écarts arbitrés

| Écart | Raison |
|---|---|
| WolverineFx 6.68.4 et non 7.x | La 7.x impose Npgsql 11, incompatible avec le fournisseur EF Core 10 |
| `WolverineFx.RuntimeCompilation` ajouté | Nécessaire au démarrage des hôtes depuis Wolverine 6 |
| `xunit.v3.mtp-off` | `dotnet test --filter` sur le SDK 10 |
| `Microsoft.OpenApi` 2.13.1 + `YamlReader` au lieu de `Microsoft.OpenApi.Readers` | 1.x incompatible avec ASP.NET Core 10 |
| Pas d'`OpenTelemetry.Instrumentation.EntityFrameworkCore` | Aucune version stable ; traces par la source `Npgsql` |
| `System.Text.Json` et `Microsoft.Bcl.Cryptography` épinglés | Versions par défaut vulnérables |
| TypeScript 5.9.3 (et non 7), ESLint 9 (et non 10) | Compatibilité des outils et plugins |
| `sharp` non installé | Binaires LGPL ; pas d'optimisation d'images Next.js |
| Licences transitives BlueOak-1.0.0, Python-2.0, CC0-1.0, CC-BY-4.0 | Admises pour l'outillage (Guide C4), validées au point d'arrêt du groupe 3 |

## 11. Limites connues

- Recette non installée : machine à désigner. Composition éprouvée par des essais dans WSL seulement, sans navigateur réel ; images GHCR non encore publiées.
- Rôle PostgreSQL limité à l'ajout pour l'audit : non créé.
- Un compte orphelin reste possible dans Keycloak si la compensation échoue, ou après un arrêt brutal entre Keycloak et la base (procédure dans la note, Task 10).
- Un courriel peut partir deux fois si le worker s'arrête juste après l'acceptation par le serveur SMTP.
- `/health/ready` ne couvre ni OpenSearch (non utilisé) ni Keycloak.
- Outils OCR/PDF absents de l'image worker (itération 02).
- Consultation du journal d'audit et revue périodique des habilitations : itération 06.
