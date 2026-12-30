# realisation/ — PNMT-CI

## Objectif

`realisation/` est l'**arborescence exécutable canonique** de la Plateforme Nationale des Mémoires et Thèses de Côte d'Ivoire : code source, tests, infrastructure locale, déploiement et documentation de réalisation. Les documents de la racine du dépôt font foi, `docs/` porte les contrats, `planning/` pilote le travail.

## Structure cible

```
realisation/
├── README.md                        # ce fichier
├── contract-coverage.json           # operationId → itération prévue (Task 7, D3)
├── src/
│   ├── backend/                     # solution .NET (DAT §4.2)
│   │   ├── Pnmt.sln
│   │   ├── Directory.Build.props
│   │   ├── Directory.Packages.props
│   │   ├── src/
│   │   │   ├── Pnmt.Api/  Pnmt.Workers/
│   │   │   ├── BuildingBlocks/      # Pnmt.SharedKernel, Pnmt.Infrastructure.Common
│   │   │   └── Modules/<Module>/    # Pnmt.<Module>, Pnmt.<Module>.Contracts (12 modules)
│   │   └── tests/                   # ArchitectureTests, <Module>.UnitTests, IntegrationTests, ContractTests
│   └── web/                         # monorepo pnpm
│       ├── apps/portal/             # Next.js (portail public)
│       ├── apps/backoffice/         # React + Vite (back-office)
│       └── packages/{api-client,ui,config}/
├── infra/
│   └── local-dev/                   # Docker Compose des dépendances locales + .env.example
├── deploy/
│   ├── docker/                      # Dockerfiles api, workers, portal, backoffice
│   ├── recette/                     # composition de recette (Caddy, Keycloak, Mailpit), prepare.sh
│   └── scripts/                     # smoke-recette.sh
└── docs/
    ├── implementation-notes/        # iteration-NN.md, corrections-transverses.md
    ├── recette/                     # cahiers de recette, matrice de traçabilité
    ├── revues/                      # iteration-NN-gG-revue-R.md
    ├── development/                 # local-onboarding.md
    ├── deployment/                  # recette.md
    ├── operations/
    ├── observability/
    └── conception-technique-solution.md   # « tel que réalisé »
```

La CI GitHub Actions est à la racine du dépôt, dans `.github/` (emplacement imposé par GitHub).

## Références obligatoires

Documents qui font foi (racine) :
- `PNMT-CI-Architecture.md` — architecture générale ;
- `PNMT-CI-Architecture-Technique.md` — DAT ;
- `PNMT-CI-Guide-Conception-Technique.md` — conventions de code (A : backend, B : web, C : transverse) ;
- `PNMT-CI-Securite.md` — rôles, matrice des droits, politiques `POL-xxx` ;
- `PNMT-CI-Specifications-Fonctionnelles.md` et `PNMT-CI-Specifications-Fonctionnelles-<Domaine>.md` — `RG-xxx`, `US-xxx`.

Contrats (`docs/`) :
- `docs/api-reference/openapi.yaml` — contrat REST (`operationId`, `x-policy`, `x-abac`) ;
- `docs/events/catalogue-evenements.md` — événements et commandes ;
- `docs/keycloak/realm-pnmt-dev.json` — realm Keycloak de développement.

Précédence : **contrat > guide > code existant**. En cas de divergence, on corrige d'abord le contrat.

## Règles de réalisation

1. Aucune route exposée sans `operationId` au contrat OpenAPI (mise à jour préalable du contrat).
2. Aucun événement publié sans entrée au catalogue.
3. Toute migration reproductible, versionnée, testable en local.
4. Aucun secret commité (variables d'environnement, `.env` non suivi, coffre de secrets).
5. Rôles et claims alignés avec Keycloak et `PNMT-CI-Securite.md`.
6. Tests de contrat pour chaque endpoint et événement critique.
7. Suivre les conventions existantes avant d'introduire une nouvelle abstraction.
8. Dépendances sans licence payante ou contraignante, sauf décision documentée.

## Iteration 00 - Socle technique

Plan : `planning/iteration-00-socle-technique.md` · Note : `docs/implementation-notes/iteration-00.md`.

Contrats auxquels l'implémentation reste alignée :
- `docs/api-reference/openapi.yaml` v0.2 (90 opérations, aucune implémentée en 00 ; couverture progressive D3) ;
- `docs/events/catalogue-evenements.md` v0.2 (enveloppe commune ; 29 événements, 9 commandes) ;
- `docs/keycloak/realm-pnmt-dev.json` (import dans l'infra locale) ;
- DAT §2 (composants), §4 (structure de la solution et d'un module), §6 (messagerie, Outbox, Inbox), §9 et §9.1 (buckets, ADR-002 stockage objet), §15.3 (infrastructure locale), §16 (CI/CD) ;
- Guide de conception A1 à A14 (backend) et B1 à B7 (web).

## Iteration 01 - Referentiel et identite

Plan : `planning/iteration-01-referentiel-identite.md` · Note : `docs/implementation-notes/iteration-01.md` · Recette : `docs/recette/iteration-01.md`.

Contrats auxquels l'implémentation reste alignée :
- `docs/api-reference/openapi.yaml` v0.3 (91 opérations, dont 25 dues en 01) ;
- `docs/events/catalogue-evenements.md` v0.5 (32 événements) ;
- `docs/keycloak/realm-pnmt-dev.json` (MFA par élévation) ;
- `PNMT-CI-Securite.md` §2, §3, §5 à §11, §13 ;
- `PNMT-CI-Specifications-Fonctionnelles-Referentiel-Habilitations.md` (RG-001 à RG-039, US-001 à US-016) et `-Pilotage-Preservation.md` (RG-250 à RG-252) ;
- DAT §5 à §8.2, §12, §14 à §16 ; Guide A1 à A14 et B1 à B7.

## Statut

| Itération | Sujet | État |
|---|---|---|
| 00 | Socle technique | Close avec réserves (2026-12-24) : CI verte ; validations Docker locales différées (D8) |
| 01 | Référentiel et identité | Close avec réserves (2026-12-30) : CI verte ; 14 cas de recette manuels reportés, machine de recette à désigner |
