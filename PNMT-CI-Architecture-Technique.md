# PNMT-CI — Dossier d'Architecture Technique (DAT)

> Version 0.4 · 2026-12-25 · Statut : **validé (Gate 2), mis à jour en phase 3** (scellement à la validation, décisions Workflow/Catalog, ADR-001) **et en itérations 00** (CI GitHub Actions, ADR-002 stockage objet) **et 01** (types d'unités, domaines de courriel, chiffrement, résolution du sujet)
> Détaille `PNMT-CI-Architecture.md` jusqu'au niveau implémentable. Contrats : `docs/api-reference/openapi.yaml`, `docs/events/catalogue-evenements.md`. Sécurité : `PNMT-CI-Securite.md`. Conventions de code : `PNMT-CI-Guide-Conception-Technique.md`.

## Table des matières

1. [Principes architecturaux](#1-principes-architecturaux)
2. [Vue des composants déployés](#2-vue-des-composants-déployés)
3. [Flux principaux](#3-flux-principaux)
4. [Structure de la solution et d'un module](#4-structure-de-la-solution-et-dun-module)
5. [Communication entre modules](#5-communication-entre-modules)
6. [Messagerie, Outbox et Inbox](#6-messagerie-outbox-et-inbox)
7. [Persistance par module](#7-persistance-par-module)
8. [Modèle de données détaillé](#8-modèle-de-données-détaillé)
9. [Stockage des fichiers (ADR-002)](#9-stockage-des-fichiers)
10. [Chaîne d'ingestion et OCR (ADR-001)](#10-chaîne-dingestion-et-ocr)
11. [Recherche](#11-recherche)
12. [Résolution de la portée et décision d'accès](#12-résolution-de-la-portée-et-décision-daccès)
13. [Identifiants pérennes](#13-identifiants-pérennes)
14. [Défense en profondeur](#14-défense-en-profondeur)
15. [Infrastructure](#15-infrastructure)
16. [Pipeline CI/CD](#16-pipeline-cicd)
17. [Sauvegarde, restauration, PRA](#17-sauvegarde-restauration-pra)
18. [Niveaux de service, alertes, tableaux de bord](#18-niveaux-de-service-alertes-tableaux-de-bord)
19. [Packages clés](#19-packages-clés)
20. [Risques identifiés](#20-risques-identifiés)

---

## 1. Principes architecturaux

| # | Principe | Conséquence |
|---|---|---|
| P1 | **Contrat d'abord** | `openapi.yaml` et le catalogue d'événements précèdent le code ; tests de couverture contrat ↔ code |
| P2 | **Monolithe modulaire** | Un module = un schéma PostgreSQL, une API interne (`Contracts`), des événements ; aucune lecture croisée de tables ; règles vérifiées par tests d'architecture |
| P3 | **Traitements lourds hors requête** | Toute opération > 2 s (antivirus, OCR, indexation, exports, contrôles d'intégrité) passe par une commande asynchrone |
| P4 | **Fiabilité de la messagerie** | Outbox transactionnel à l'émission, Inbox idempotente à la réception |
| P5 | **Stockage indépendant de l'application** | Fichiers uniquement en stockage objet S3, référencés par clé ; aucun fichier sur disque local des pods (INT-010) |
| P6 | **Immutabilité des maîtres** | Copie maîtresse écrite une fois (WORM), jamais modifiée ; toute correction = nouvelle version |
| P7 | **Projections reconstruisibles** | L'index OpenSearch et les vues de pilotage se reconstruisent depuis PostgreSQL + stockage objet |
| P8 | **Sécurité par défaut** | Refus par défaut, double contrôle rôle/portée, audit append-only (`PNMT-CI-Securite.md`) |
| P9 | **Observabilité native** | OpenTelemetry dans l'API et les workers, `correlationId` propagé dans les événements |
| P10 | **Logiciel libre** | Dépendances sous licence libre non contraignante, sauf décision documentée |

## 2. Vue des composants déployés

| Composant | Image | Réplicas (prod) | Scaling |
|---|---|---|---|
| `pnmt-api` | `Pnmt.Api` (ASP.NET Core) | 3 → 6 | HPA sur CPU et latence |
| `pnmt-portal` | Next.js (Node 22) | 3 → 6 | HPA sur CPU |
| `pnmt-backoffice` | Fichiers statiques (Nginx) | 2 | Fixe |
| `pnmt-worker-ingestion` | `Pnmt.Workers` profil `ingestion` (ClamAV en sidecar, veraPDF) | 2 → 6 | KEDA sur profondeur de file |
| `pnmt-worker-ocr` | `Pnmt.Workers` profil `ocr` (OCRmyPDF, Tesseract fra/eng, Ghostscript) | 2 → 32 | KEDA sur profondeur de file |
| `pnmt-worker-indexing` | `Pnmt.Workers` profil `indexing` | 2 → 4 | KEDA |
| `pnmt-worker-ai-extraction` | `Pnmt.Workers` profil `ai-extraction` + serveur d'inférence vLLM sur pool `gpu` | 0 en V1 | **Optionnel** : activé seulement en stratégie `hybrid` ou `ai` (ADR-001) |
| `pnmt-worker-background` | `Pnmt.Workers` profil `background` (notifications, exports, préservation, planificateur) | 2 | Fixe |
| PostgreSQL | Opérateur CloudNativePG | 1 primaire + 2 répliques | Vertical |
| OpenSearch | Opérateur OpenSearch | 3 nœuds | Horizontal |
| RabbitMQ | Opérateur RabbitMQ Cluster | 3 nœuds | Fixe |
| Ceph RGW | Opérateur Rook (Ceph) | 3 nœuds `storage` minimum par site (moniteurs + OSD), passerelles RGW répliquées | Horizontal (OSD, passerelles) |
| Redis / Valkey | — | 1 + réplique (Sentinel) | Fixe |
| Keycloak | Keycloak 26+ | 2 | Fixe |
| SFTP | `atmoz/sftp` ou équivalent durci, monté sur un bucket `deliveries` | 1 | Fixe |

Un seul binaire `Pnmt.Workers` avec des **profils** (variable `WORKER_PROFILE`) : chaque profil n'active que ses consommateurs. Cela évite de multiplier les projets tout en isolant le scaling.

## 3. Flux principaux

### 3.1 Dépôt d'un document natif

```mermaid
sequenceDiagram
  actor D as Déposant
  participant BO as Back-office
  participant API as API (Catalog/Ingestion)
  participant S3 as Stockage S3
  participant PG as PostgreSQL
  participant MQ as RabbitMQ
  participant WI as Worker ingestion
  participant WO as Worker OCR

  D->>BO: créer le dépôt
  BO->>API: POST /documents (createDocument)
  API->>PG: document (draft), pnmt_id, version 1, access_policy par défaut
  API-->>BO: 201 + ETag
  D->>BO: téléverser le PDF
  BO->>API: POST /documents/{id}/files (multipart, sha256)
  API->>S3: PUT quarantine/{storedFileId}
  API->>PG: stored_file(received) + Outbox(ingestion.scan-file)
  API-->>BO: 202 (processingStatus=received)
  PG-->>MQ: relais Outbox
  MQ->>WI: ingestion.scan-file
  WI->>S3: GET quarantine
  WI->>WI: ClamAV, type réel, sha256 = déclaré ?, PDF lisible ?
  alt KO
    WI->>PG: stored_file(rejected) + Outbox(ingestion.file-rejected)
  else OK
    WI->>MQ: ingestion.process-pdf (needsOcr selon couche texte)
    MQ->>WO: ingestion.process-pdf
    WO->>WO: OCRmyPDF --output-type pdfa-2 (OCR si nécessaire), extraction texte, miniature
    WO->>WO: veraPDF
    WO->>S3: PUT masters-staging/, access/, text/, thumbs/
    WO->>PG: stored_file(ready, sha256 maître, pages) + Outbox(ingestion.file-ready)
  end
  BO->>API: GET /documents/{id} (polling 5 s ou notification)
```

### 3.2 Validation et publication

Voir `PNMT-CI-Architecture.md` §6. Détail : la transition `validated → published` se fait **dans la même transaction** que la validation si `AccessDecisionService.CanAutoPublish(document)` (pas d'embargo actif, `record_visibility` ou `view_level` ≠ `none`, autorisation de diffusion présente si exigée). Sinon le document reste `validated` et sera publié par `rights.embargo-expired.v1` ou par une action manuelle.

### 3.3 Consultation d'un contenu

```mermaid
sequenceDiagram
  actor U as Utilisateur
  participant P as Portail
  participant API as API (Discovery/Rights)
  participant PG as PostgreSQL
  participant S3 as Stockage S3
  U->>P: ouvrir la fiche PNMT-2027-000123
  P->>API: GET /public/v1/documents/{pnmtId} (jeton optionnel)
  API->>PG: fiche + access_policy (cache Redis 60 s)
  API-->>P: PublicDocument + contentAccess {canView, canDownload, reason}
  U->>P: lire
  P->>API: GET /public/v1/documents/{pnmtId}/content
  API->>API: AccessDecisionService.Decide(subject, doc, View)
  alt refusé
    API-->>P: 401/403/410 problem+json (code stable)
  else autorisé
    API->>PG: audit si niveau institution/guests (ACC-010)
    API->>S3: URL présignée access/{key} (60 s)
    API-->>P: FileAccess
    P->>S3: GET (via reverse proxy /files/*)
  end
```

Les URL présignées pointent vers le reverse proxy public (`/files/...`) qui relaie vers le stockage S3 (Ceph RGW) : le stockage n'est jamais exposé directement. Pour le niveau `institution` ou `guests` avec filigrane, l'API diffuse le flux elle-même (filigrane appliqué à la volée, mis en cache 24 h par utilisateur).

### 3.4 Livraison d'un prestataire

```mermaid
sequenceDiagram
  actor PR as Prestataire
  participant SFTP as SFTP
  participant API as API (Digitization)
  participant WI as Worker ingestion
  participant WO as Worker OCR
  actor BIB as Bibliothèque
  PR->>SFTP: dépôt /batch-{id}/delivery-{n}/ (fichiers + manifest.csv)
  PR->>API: POST /digitization/batches/{id}/deliveries (manifeste, sftpFolder)
  API->>API: contrôle du manifeste (items connus, doublons)
  API->>API: pour chaque fichier : stored_file(received) + ingestion.scan-file
  WI->>WI: antivirus, sha256 = manifeste, format
  WO->>WO: OCR → PDF/A, contrôles auto (pages blanches, résolution, nb pages vs estimé, confiance OCR)
  WO-->>API: ingestion.file-ready (autoQualityIssues)
  API->>API: batch_item → quality_check (ou auto_check_failed)
  BIB->>API: POST /digitization/items/{id}/quality-check (accepted)
  API->>API: digitization.item-accepted → document en circuit de validation
```

### 3.5 Contrôle d'intégrité

Planificateur quotidien (worker `background`) : sélectionne 1/90ᵉ du fonds par jour (cycle complet trimestriel) + tous les fichiers ingérés depuis 7 jours, publie des `preservation.check-fixity.v1` par paquets de 500. Le worker relit l'objet (site principal puis réplique), recalcule SHA-256, compare à `stored_file.sha256`. Écart → `integrity_alert` + `preservation.integrity-failed.v1` + alerte critique ; restauration depuis la réplique saine après décision humaine.

## 4. Structure de la solution et d'un module

### 4.1 Choix de découpage .NET

| Option | Pour | Contre |
|---|---|---|
| **Un projet par module (couches par dossiers) + un projet `Contracts` par module** (recommandé) | ≈ 25 projets, build rapide, règles de couches vérifiées par tests d'architecture | La séparation des couches repose sur les tests, pas sur le compilateur |
| Quatre projets par module (Domain, Application, Infrastructure, Api) | Séparation garantie par le compilateur | ≈ 50 projets, friction élevée pour un gain faible |

### 4.2 Arborescence `realisation/src/backend`

```
realisation/src/backend/
├── Pnmt.sln
├── Directory.Build.props            # TFM net10.0, nullable, analyzers, TreatWarningsAsErrors
├── Directory.Packages.props         # versions centralisées
├── src/
│   ├── Pnmt.Api/                    # hôte HTTP : composition, auth, endpoints mappés par module
│   ├── Pnmt.Workers/                # hôte worker : profils, consommateurs
│   ├── BuildingBlocks/
│   │   ├── Pnmt.SharedKernel/       # Entity, AggregateRoot, ValueObject, Result, erreurs (horloge : `TimeProvider` de .NET)
│   │   └── Pnmt.Infrastructure.Common/ # EF Core base, Outbox/Inbox (Wolverine), S3, OpenSearch, auth, OTel
│   └── Modules/
│       ├── Organization/
│       │   ├── Pnmt.Organization/            # Domain/ Application/ Infrastructure/ Endpoints/
│       │   └── Pnmt.Organization.Contracts/  # IOrganizationModule, DTO, événements d'intégration
│       ├── Access/ …
│       ├── Catalog/ …
│       ├── Workflow/ …
│       ├── Rights/ …
│       ├── Ingestion/ …
│       ├── Digitization/ …
│       ├── Discovery/ …
│       ├── Reporting/ …
│       ├── Preservation/ …
│       ├── Notification/ …
│       └── Audit/ …
└── tests/
    ├── Pnmt.ArchitectureTests/
    ├── Pnmt.<Module>.UnitTests/
    ├── Pnmt.IntegrationTests/       # Testcontainers : PostgreSQL, RabbitMQ, S3 (ADR-002), OpenSearch, Keycloak
    └── Pnmt.ContractTests/          # OpenAPI ↔ endpoints, événements ↔ catalogue, politiques
```

### 4.3 Structure type d'un module

```
Pnmt.Catalog/
├── CatalogModule.cs                 # AddCatalogModule(services, config) ; MapCatalogEndpoints(app)
├── Domain/
│   ├── Documents/Document.cs        # agrégat
│   ├── Documents/DocumentVersion.cs
│   ├── Documents/Contributor.cs
│   ├── Documents/PnmtId.cs          # value object
│   └── Documents/Events/…           # événements de domaine internes
├── Application/
│   ├── Documents/CreateDocument.cs  # commande + validateur + handler (un fichier par cas d'usage)
│   ├── Documents/UpdateDocument.cs
│   ├── Documents/GetManagedDocument.cs  # requête (lecture)
│   └── IntegrationEventHandlers/…   # consommation d'événements d'autres modules
├── Infrastructure/
│   ├── CatalogDbContext.cs          # schéma "catalog"
│   ├── Configurations/…             # IEntityTypeConfiguration
│   └── Migrations/…
├── Endpoints/
│   └── DocumentEndpoints.cs         # Minimal APIs, operationId = nom du contrat
└── Contracts (projet séparé)
    ├── ICatalogModule.cs            # requêtes synchrones exposées aux autres modules
    └── IntegrationEvents/DocumentCreatedV1.cs
```

**Règles de dépendance** (tests ArchUnitNET) :
- `Domain` ne dépend que de `SharedKernel` (et de la BCL) : liste blanche, `Pnmt.Infrastructure.Common` compris dans l'interdit.
- `Application` dépend de `Domain`, `SharedKernel`, des `Contracts` d'autres modules et des **abstractions transverses de `Pnmt.Infrastructure.Common`** (`ICurrentUser`, `IIntegrationEventPublisher`, `IObjectStorage`, `Policies`) ; jamais de l'`Infrastructure` ni des `Endpoints` de son module (précision de l'itération 00, REV-00-201).
- `Endpoints` appelle `Application` uniquement (via le bus de commandes Wolverine).
- Un module ne référence **jamais** le projet interne d'un autre module, seulement son projet `Contracts`.
- `Pnmt.Api` et `Pnmt.Workers` référencent les modules pour la composition seulement.

## 5. Communication entre modules

| Besoin | Mécanisme | Exemple |
|---|---|---|
| Lecture synchrone d'une donnée d'un autre module | Interface `I<Module>Module` du projet `Contracts`, implémentée par le module, appel en mémoire | Workflow demande à Catalog la complétude d'un document |
| Réaction à un fait | Événement d'intégration via Outbox → RabbitMQ → Inbox | Discovery indexe sur `workflow.document-published.v1` |
| Décision transverse | Service partagé exposé par `Contracts` | `IAccessDecisionService` (Rights) utilisé par Discovery, Catalog |

Une transaction n'englobe jamais deux modules. Lorsqu'une action touche deux modules de façon synchrone (validation + publication), c'est le module **Workflow** qui orchestre ; l'état du document (`status`) appartient à Workflow et est **projeté** dans Catalog (lecture) via événement. Pour éviter la latence d'affichage, la réponse HTTP de Workflow renvoie l'état à jour.

**Décision (Gate 2)** : Workflow et Catalog restent **séparés**. Workflow est propriétaire du champ `status` ; Catalog et Discovery en reçoivent une projection par événement (`workflow.*`). Tests d'intégration du cycle de vie complet obligatoires (risque R10).

## 6. Messagerie, Outbox et Inbox

**Outil** : **Wolverine** (licence MIT) — bus de commandes en mémoire (remplace MediatR, passé sous licence commerciale), transport RabbitMQ, Outbox/Inbox durables sur PostgreSQL intégrés à EF Core. Alternative si Wolverine était écarté : `RabbitMQ.Client` + Outbox maison (table + relais `BackgroundService`), ≈ 2 jours de développement. Licence à revérifier à l'itération 00.

**Configuration**
- Tables d'enveloppes Outbox/Inbox Wolverine dans un schéma commun `wolverine` de la base PNMT ; l'atomicité avec les écritures des modules est garantie par le partage de la connexion et de la transaction EF Core (décision D1 de l'itération 00, **prouvée** par `OutboxAtomicityTests` et `EnvelopeTests` (CI GitHub Actions, conteneurs PostgreSQL et RabbitMQ réels, 2026-12-24)).
- Relais : agent durable Wolverine, intervalle de scrutation 1 s, envoi par lots de 100.
- Sérialisation : System.Text.Json, enveloppe du catalogue (§3) construite par un `IIntegrationEventPublisher` commun qui renseigne `eventId`, `correlationId` (Activity courante), `producer`, `dataClassification`.
- Consommateurs : `MaxDegreeOfParallelism` par file selon le profil (OCR : 1 message par pod et par cœur alloué) ; `prefetch` = parallélisme.
- Reprises : 5 tentatives, backoff 1 s, 10 s, 1 min, 5 min, 5 min, puis DLQ `<file>.dlq`.
- Messages > 256 Ko interdits : on référence des objets S3.

## 7. Persistance par module

| Module | Schéma PG | Stockage principal | Particularités |
|---|---|---|---|
| Organization | `organization` | PostgreSQL | Table de fermeture `unit_closure` pour les requêtes de descendants |
| Access | `access` | PostgreSQL + Keycloak | Keycloak fait foi pour l'authentification, PG pour les portées |
| Catalog | `catalog` | PostgreSQL (JSONB pour `specific_metadata`) | Recherche de doublons par trigramme (`pg_trgm`) |
| Workflow | `workflow` | PostgreSQL | Historique append-only des décisions |
| Rights | `rights` | PostgreSQL | Cache Redis des politiques publiées (60 s) |
| Ingestion | `ingestion` | PostgreSQL + S3 | `stored_file` : registre de tous les objets |
| Digitization | `digitization` | PostgreSQL | — |
| Discovery | `discovery` | OpenSearch (+ PG pour `access_log`, `index_state`) | Projection reconstruisible |
| Reporting | `reporting` | PostgreSQL (vues matérialisées, tables d'agrégats) | Rafraîchies sur événement + chaque nuit |
| Preservation | `preservation` | PostgreSQL + S3 | `fixity_check` partitionnée par mois |
| Notification | `notification` | PostgreSQL | Historique d'envoi 6 mois |
| Audit | `audit` | PostgreSQL | `audit_entry` partitionnée par mois, `INSERT` seul pour le rôle applicatif |

**Migrations** : EF Core, un `DbContext` et un historique de migrations par module ; appliquées par un **Job Kubernetes** avant le déploiement de l'API (`Pnmt.Api --migrate`), jamais au démarrage des pods. Chaque migration est réversible ou accompagnée d'un script de retour arrière documenté ; les migrations destructives se font en deux livraisons (expand / contract).

**Conventions SQL** : noms en `snake_case`, clés primaires `uuid` (UUID v7 générés par l'application, ordonnés), `created_at` / `updated_at` en `timestamptz` UTC, colonne `xmin` utilisée comme jeton de concurrence (ETag).

## 8. Modèle de données détaillé

Champs spécifiques et obligatoires par type : RG-051, RG-052 (Spécifications Documents-Validation §1.2), traduits en schémas JSON versionnés dans `organization.document_type`. Doublons : RG-059 (empreinte du fichier principal, `ix_sf_sha256`) et RG-060 (trigrammes sur titre et nom normalisé des contributeurs).

### 8.1 `organization`

| Table | Colonnes principales | Index / contraintes |
|---|---|---|
| `unit` | `id`, `parent_id` (FK null), `institution_id`, `type`, `name`, `acronym`, `sector` (racine), `city`, `website`, `active`, `valid_from`, `valid_to`, `created_at`, `updated_at` | `ix_unit_parent`, `ix_unit_institution`, unicité parmi actifs, sans tenir compte de la casse : (`parent_id`, `lower(name)`) pour les unités, `lower(name)` et `lower(acronym)` pour les établissements |
| `unit_closure` | `ancestor_id`, `descendant_id`, `depth` | PK (`ancestor_id`, `descendant_id`), `ix_closure_descendant` |
| `unit_history` | `id`, `unit_id`, `changed_at`, `changed_by`, `change` (JSONB avant/après), `reason` | `ix_history_unit` |
| `institution_settings` | `institution_id` (PK), `validation_levels` (JSONB), `default_access_policy` (JSONB), `additional_required_fields` (text[]), `version` | — |
| `institution_email_domain` | `domain` (PK), `institution_id` | La clé primaire garantit l'unicité nationale du domaine (RG-007), y compris en saisie simultanée |
| `discipline` | `id`, `parent_id`, `code` (unique), `label`, `active` | — |
| `document_type` | `code` (PK), `label`, `schema_version`, `specific_metadata_schema` (JSONB) | — |

Types d'unités et parents autorisés (RG-002, fait foi) :

| Parent | Enfants autorisés |
|---|---|
| Établissement (racine : `university`, `school`, `institute`) | `faculty`, `ufr`, `school`, `institute`, `laboratory`, `research_team` |
| `faculty`, `ufr`, `school`, `institute` (non racine) | `department`, `laboratory`, `research_team` |
| `department` | `program`, `laboratory`, `research_team` |
| `laboratory` | `research_team` |
| `program`, `research_team` | aucun |

### 8.2 `access`

| Table | Colonnes principales | Index / contraintes |
|---|---|---|
| `user_profile` | `id`, `external_id` (sub Keycloak, unique), `email` (unique, citext), `display_name`, `status`, `provider_company`, `account_end_date`, `provider_ended_on` (date du retrait qui met fin à la qualité de prestataire, RG-023), `last_login_at`, `notification_prefs` (JSONB), `created_at` | — |
| `role_assignment` | `id`, `user_id`, `role`, `scope_unit_id` (null admis pour `national-admin`, `reader`, et pour `depositor` et `supervisor` non attribués par un `institution-admin` : Sécurité §3.1), `granted_by`, `granted_at`, `end_date`, `confirmed_at`, `revoked_at` | `ix_ra_user`, `ix_ra_scope`, unicité (`user_id`, `role`, `scope_unit_id`) parmi non révoqués |
| `affiliation` | `id`, `user_id`, `institution_id`, `status`, `source`, `start_date`, `end_date`, `revoked_at`, `expiry_published_for`, `expiry_notice_end_dates` (échéance et préavis déjà émis) | `ix_aff_user` |
| `affiliation_request` | `id`, `user_id`, `institution_id`, `affiliation_status`, `student_number` (personnel, chiffré), `comment`, `status`, `requested_at`, `decided_by`, `decided_at`, `end_date`, `reason` | `ix_afr_institution_status`, unicité (`user_id`, `institution_id`) parmi les demandes en attente |
| `account_expiry_mark` | `user_id`, `kind`, `end_date` : préavis ou recopie déjà faits pour une date de fin de compte | — |
| `batch_assignment` | `batch_id`, `user_id` | PK composite |

### 8.3 `catalog`

| Table | Colonnes principales | Index / contraintes |
|---|---|---|
| `document` | `id`, `pnmt_id` (unique), `document_type`, `owner_unit_id`, `institution_id`, `origin`, `status` (projection Workflow), `current_version_id`, `published_version_id`, `created_by`, `created_at`, `updated_at` | `ix_doc_owner_status`, `ix_doc_institution`, `ix_doc_created_by` |
| `document_version` | `id`, `document_id`, `number`, `status`, `title`, `subtitle`, `language`, `academic_year`, `defense_date`, `publication_date`, `specific_metadata` (JSONB), `specific_schema_version`, `references` (JSONB), `reason`, `created_at`, `created_by` | unicité (`document_id`, `number`), GIN trigramme sur `title` |
| `document_abstract` | `version_id`, `language`, `text` | PK (`version_id`, `language`) |
| `contributor` | `id`, `last_name`, `first_name`, `normalized_name`, `orcid`, `user_id`, `affiliation` | `ix_contrib_normalized` (trigramme), `ix_contrib_user` |
| `version_contributor` | `version_id`, `contributor_id`, `role`, `order` | PK (`version_id`, `contributor_id`, `role`) |
| `version_discipline` | `version_id`, `discipline_id` | PK |
| `keyword` / `version_keyword` | `id`, `label`, `normalized` (unique) / `version_id`, `keyword_id` | — |
| `document_file` | `id`, `version_id`, `stored_file_id`, `kind`, `label`, `order` | `ix_df_version` |
| `bulk_import` | `id`, `target_unit_id`, `format`, `status`, `report` (JSONB), `created_by`, `created_at` | — |
| `document_history` | `id`, `document_id`, `version_id`, `occurred_at`, `actor_id`, `action`, `changes` (JSONB) | `ix_dh_document` |

**Identifiant PNMT** : `PNMT-<AAAA>-<NNNNNN>` où `AAAA` = année de création de la fiche, séquence PostgreSQL par année (`catalog.pnmt_seq_<AAAA>` créée à la volée). Jamais réattribué, même après suppression d'un brouillon.

### 8.4 `workflow`

| Table | Colonnes principales |
|---|---|
| `workflow_instance` | `id`, `document_id`, `version_id`, `status`, `current_level`, `levels` (JSONB figé à la soumission depuis `institution_settings`), `submitted_by`, `submitted_at`, `closed_at` |
| `decision` | `id`, `instance_id`, `level`, `kind` (`submit`, `supervisor_opinion`, `validate`, `reject`, `request_correction`, `publish`, `withdraw`, `republish`), `actor_id`, `occurred_at`, `reason` (classification restreinte), `from_status`, `to_status` |

### 8.5 `rights`

| Table | Colonnes principales |
|---|---|
| `access_policy` | `document_id` (PK), `view_level`, `download_level`, `record_visibility`, `license_code`, `withdrawn`, `withdrawal_mode`, `updated_at`, `updated_by` ; contrainte `download_level >= view_level` (ordre §4 Sécurité) |
| `embargo` | `document_id` (PK), `end_date`, `reason`, `comment`, `lifted_at` ; `ix_embargo_end` (tâche quotidienne) |
| `license` | `code` (PK), `label`, `url`, `active` |
| `diffusion_authorization` | `id`, `document_id`, `granted_level`, `license_code`, `signed_by` (personnel), `signed_on`, `stored_file_id`, `recorded_by`, `recorded_at` |
| `guest_grant` | `id`, `document_id`, `email`, `user_id`, `can_download`, `end_date`, `status`, `created_by`, `created_at`, `revoked_at` ; `ix_guest_user_doc` |

### 8.6 `ingestion`

| Table | Colonnes principales |
|---|---|
| `stored_file` | `id`, `context_kind`, `context_id`, `original_name`, `declared_sha256`, `sha256` (maître), `media_type`, `size_bytes`, `page_count`, `pdfa_conformance`, `ocr_applied`, `active_extraction_id`, `status`, `rejection_reason`, `quarantine_key`, `master_key`, `access_key`, `thumb_key`, `received_at`, `ready_at` ; `ix_sf_sha256` (doublons de fichier), `ix_sf_status` |
| `processing_job` | `id`, `stored_file_id`, `step` (`scan`, `extract`, `text_layer`, `pdfa`, `thumbnail`, `enrich`), `status`, `attempts`, `started_at`, `ended_at`, `error` |
| `text_extraction` | `id`, `stored_file_id`, `role` (`primary`, `enrichment`, `candidate`), `strategy` (`ocr`, `hybrid`, `ai`), `engine`, `engine_version`, `model_digest`, `prompt_version`, `parameters` (JSONB), `pages` (int[] : pages traitées, null = toutes), `mean_confidence`, `capabilities` (text[]), `result_key` (JSON normalisé), `text_key`, `status`, `is_active`, `created_at` ; index unique partiel (`stored_file_id`) où `is_active` ; `ix_te_confidence` (ADR-001) |

### 8.7 `digitization`

| Table | Colonnes principales |
|---|---|
| `batch` | `id`, `label`, `owner_unit_id`, `contract_reference`, `status`, `due_date`, `specifications` (JSONB), `created_by`, `created_at` |
| `batch_item` | `id`, `batch_id`, `document_id`, `physical_reference` (unique par lot), `estimated_pages`, `status`, `stored_file_id`, `page_count` |
| `delivery` | `id`, `batch_id`, `provider_user_id`, `status`, `received_at`, `sftp_folder`, `manifest_key`, `file_count`, `total_bytes`, `errors` (JSONB) |
| `quality_check` | `id`, `batch_item_id`, `stage` (`automatic`, `human`), `outcome`, `issues` (JSONB), `checked_by`, `checked_at`, `comment` |

### 8.8 Autres

- `discovery.access_log` : `id`, `occurred_at`, `user_id`, `document_id`, `action` (`view`, `download`), `level` — partitionnée par mois, conservée 1 an (consultations sensibles uniquement, ACC-010) ; compteurs agrégés anonymes pour les « plus consultés ».
- `discovery.index_state` : `document_id`, `indexed_version_id`, `indexed_at`, `index_hash`.
- `preservation.fixity_check`, `preservation.integrity_alert`, `preservation.preservation_event` (PREMIS simplifié : `event_type` ∈ `ingestion`, `pdfa_conversion`, `format_validation`, `sealing`, `fixity_check`, `replication`, `format_migration`, `restore` (RG-265)).
- `audit.audit_entry` : voir `PNMT-CI-Securite.md` §10.
- `notification.notification` : `id`, `source_event_id`, `template_code`, `recipient_user_id`, `status` (`pending`, `sent`, `failed`, `skipped`), `created_at`, `sent_at` ; unicité (`source_event_id`, `template_code`, `recipient_user_id`). Ni adresse, ni objet, ni corps. Purgée après 6 mois (§7) par une tâche quotidienne.
- `<module>.scheduled_job` (modules `access`, `audit` et `notification` en itération 01) : `name` (PK), `last_run_on` ; dernière exécution complète de chaque tâche quotidienne.

**Chiffrement** : volumes chiffrés (LUKS ou chiffrement du stockage de l'hébergeur) ; pas de chiffrement applicatif de colonnes en V1, sauf `affiliation_request.student_number` (AES-GCM par l'application, clé en configuration secrète : elle n'apparaît ni dans les requêtes SQL ni dans leurs journaux) et `diffusion_authorization.signed_by` (mécanisme à fixer à l'itération 03, même principe proposé) — à confirmer avec l'AIPD.

## 9. Stockage des fichiers

| Bucket | Clé | Verrouillage | Réplication | Cycle de vie |
|---|---|---|---|---|
| `quarantine` | `{storedFileId}` | — | Non | Expiration 30 j |
| `deliveries` | `batch-{id}/delivery-{n}/…` (point de montage SFTP) | — | Non | Expiration 90 j après acceptation |
| `masters-staging` | `{storedFileId}.pdf` (et TIFF livrés) — copie maîtresse **avant validation** | — | Oui | Déplacée vers `masters` au scellement ; supprimée avec le brouillon ou 2 ans après un rejet (RG-085) |
| `masters` | `{aa}/{bb}/{storedFileId}.pdf` (`aa`, `bb` = 4 premiers hexas du sha256) — copie maîtresse **scellée** à la validation (RG-260) | **Object Lock mode compliance**, rétention 100 ans | Oui, site secondaire | Jamais supprimé |
| `masters-tiff` | `{storedFileId}/page-{n}.tif` (si livrés) | Object Lock | Oui | Jamais supprimé |
| `access` | `{storedFileId}.pdf` (linéarisé, compressé) | — | Oui | Régénérable |
| `text` | `{extractionId}.json` (résultat normalisé ADR-001) + `{extractionId}.txt` | — | Oui | Régénérable ; extractions non actives purgées après 1 an |
| `thumbs` | `{storedFileId}/p1-{taille}.webp` | — | Non | Régénérable |
| `supporting` | `{documentId}/{storedFileId}` | — | Oui | Selon conservation |
| `exports` | `{exportId}.{ext}` | — | Non | Expiration 7 j |

Accès : identifiants S3 distincts par composant (API : lecture `access`, `supporting`, écriture `quarantine` ; worker ingestion : `quarantine`, écriture `masters`/`access`/`text`/`thumbs` ; préservation : lecture `masters` sur les deux sites). Chiffrement côté serveur (SSE de Ceph RGW, clés dans un KMS : Vault ou OpenBao).

### 9.1 ADR-002 — Stockage objet S3

**Statut** : accepté le 2026-12-24 (remplace le choix initial de MinIO).

**Contexte** : la plateforme dépend d'un stockage objet compatible S3 pour tous ses fichiers, avec un **verrouillage d'objet en mode compliance** pour les copies maîtresses scellées (RG-260, rétention 100 ans), une réplication vers un site secondaire et un hébergement souverain sur une stack libre (C6). MinIO avait été retenu en phase 1. **Constat du 2026-12-24** (itération 00, Task 3) : les images `minio/minio` et `minio/mc` sont introuvables sur Docker Hub et sur Quay, et les dépôts GitHub `minio/minio` et `minio/mc` sont archivés ; l'édition communautaire ne reçoit donc plus de correctifs. Les annonces de l'éditeur à l'origine de cet arrêt ne sont pas reproduites ici.

**Options étudiées**

| Option | Pour | Contre |
|---|---|---|
| **Ceph RGW** (passerelle S3 de Ceph, opérateur Rook) | Object Lock (modes governance et compliance), versionnement, réplication multisite, chiffrement côté serveur ; licence libre (LGPL, à confirmer lors de l'inventaire des licences, Guide C4) ; projet communautaire de longue date, porté par une fondation, déployé par de nombreux hébergeurs (références à recueillir lors de la qualification) | Exploitation plus exigeante (cluster Ceph : moniteurs, OSD, disques dédiés) ; empreinte élevée pour un poste de développement |
| MinIO compilé depuis les sources | Aucun changement de code | Projet archivé, aucun correctif de sécurité, AGPL |
| SeaweedFS, RustFS, Garage | Légers | Maturité de l'Object Lock en mode compliance et de la réplication insuffisamment prouvée pour la copie maîtresse d'archives nationales (Garage : pas d'Object Lock) |
| Stockage S3 de l'hébergeur | Pas d'exploitation | Dépend d'une offre souveraine disponible en Côte d'Ivoire ; reste possible si elle offre l'Object Lock compliance |

**Décision**
- **Production et préproduction** (infrastructure cible, à partir de l'itération 09) : Ceph RGW déployé par **Rook** sur les nœuds du pool `storage` (DAT §15), un cluster par site, réplication multisite RGW vers le site secondaire pour les buckets répliqués (tableau ci-dessus).
- **Poste de développement, tests d'intégration et recette transitoire D-1** (VM Docker Compose, itérations 01 à 08, `planning/README.md`) : **RustFS 1.1.0** (`rustfs/rustfs:1.1.0`, Apache-2.0), retenu le 2026-12-24 à l'issue de l'essai ci-dessous ; **SeaweedFS 4.59** (Apache-2.0) est le repli documenté. La recette bascule sur Ceph RGW avec l'infrastructure cible (itération 09). Critères de l'essai : Object Lock compliance, compatibilité `AWSSDK.S3`, licence libre, image maintenue, moins de 1 Go de mémoire.
- **Code applicatif** : uniquement l'API S3 standard via `AWSSDK.S3` (Apache 2.0) derrière `IObjectStorage` ; aucune API propriétaire d'un fournisseur. Le comportement WORM des buckets `masters` et `masters-tiff` est vérifié par un test sur Ceph RGW en préproduction (itération 09) ; la réplication multisite RGW est mise en place et testée à l'itération 07 (sur une instance Ceph de test si l'infrastructure cible n'est pas encore disponible) puis sur l'infrastructure cible à l'itération 09.

**Résultat de l'essai** (workflow `s3-trial`, 2026-12-24)

| Candidat | 1 Bucket | 2 Objets | 3 Bucket verrouillé | 4 Configuration | 5 WORM | Mémoire | Démarrage |
|---|---|---|---|---|---|---|---|
| SeaweedFS 4.59 | PASS | PASS | PASS | PASS | PASS | 358,8 Mio | 10 739 ms |
| RustFS 1.1.0 | PASS | PASS | PASS | PASS | PASS | 84,7 Mio | 5 398 ms |
| Versity S3 Gateway v1.12.0 | injoignable | injoignable | injoignable | injoignable | injoignable | n/d | n/d |
| Zenko CloudServer 9.7.2 | PASS | FAIL | PASS | PASS | FAIL | 695,2 Mio | 10 120 ms |

Versity et CloudServer ne sont pas diagnostiqués plus avant (deux candidats conformes). L'essai ne couvre ni la réplication, ni le comportement après redémarrage, ni les objets de plus de 20 Mio. RustFS est un projet jeune : en cas de défaut bloquant, repli sur SeaweedFS ; le workflow `s3-trial` permet de rejouer l'essai à chaque montée de version.

**Conséquences** : pool `storage` dimensionné pour Ceph (disques dédiés, 3 nœuds minimum par site) ; compétence Ceph à prévoir dans l'équipe d'exploitation (R12) ; un écart de comportement entre l'implémentation de développement et Ceph RGW est possible, d'où le test WORM sur Ceph avant la mise en production.

## 10. Chaîne d'ingestion et OCR

| Étape | Outil | Paramètres | Sortie |
|---|---|---|---|
| Antivirus | ClamAV (`clamd` sidecar, signatures mises à jour toutes les heures) | Taille max 5 Go | OK / `virus_detected` |
| Type réel | `libmagic` (via `file`) | Types autorisés : PDF, TIFF (livraisons), images/ZIP (annexes) | OK / `unsupported_format` |
| Empreinte | SHA-256 en flux | Comparée à `declared_sha256` / manifeste | OK / `checksum_mismatch` |
| Analyse PDF | `qpdf --check`, `pdffonts`, détection couche texte | Couche texte présente sur ≥ 90 % des pages → pas d'OCR | `needsOcr` |
| OCR + PDF/A | **OCRmyPDF** (Tesseract 5, `-l fra+eng`, `--output-type pdfa-2`, `--rotate-pages`, `--deskew`, `--clean` seulement sur la copie de diffusion, `--skip-text` si couche texte partielle) | `--jobs` = cœurs alloués | PDF/A-2b + texte |
| Validation | **veraPDF** | Profil PDF/A-2b | Conformité ou avertissement (le maître est conservé même non conforme, avec un événement PREMIS) |
| Texte | `pdftotext -layout` | UTF-8 | `text/{id}.txt` |
| Contrôles auto (numérisation) | Script interne | Pages blanches (seuil de pixels), résolution < `minDpi`, nb pages vs estimé ± 10 %, confiance OCR moyenne < 70 % | `autoQualityIssues` |
| Miniature | `pdftoppm` → WebP | Page 1, 200 px et 600 px | `thumbs/` |
| Copie de diffusion | `qpdf --linearize` + compression d'images (Ghostscript `/ebook`) | — | `access/` |

**Scellement** (RG-260) : sur `workflow.document-validated.v1`, le module Preservation copie la copie maîtresse de `masters-staging` vers `masters` (WORM), vérifie l'empreinte, enregistre l'événement PREMIS `sealing`, puis supprime l'objet de transit.

**Maître** : pour un dépôt natif, le maître est le PDF/A produit (et l'original déposé est conservé dans `masters` s'il diffère et n'est pas PDF/A — à confirmer). Pour une numérisation, le maître est le TIFF livré si exigé, sinon le PDF/A.

**Débit** : ≈ 3 s/page/cœur avec Tesseract (hypothèse à mesurer au pilote) ; un pod OCR de 8 cœurs ≈ 9 600 pages/h.

### 10.1 ADR-001 — Moteur d'extraction du texte des documents numérisés

| | |
|---|---|
| **Statut** | Accepté (2026-12-24) |
| **Décision** | **OCRmyPDF / Tesseract en V1**, derrière une abstraction d'extraction qui permet de passer plus tard à une approche **hybride OCR + IA** ou **entièrement IA** (modèle vision-langage auto-hébergé) **sans refonte** de la chaîne, du modèle de données ni des contrats |
| **Exigences** | NUM-007, NUM-008, NUM-009, NUM-010, SRC-008, INT-009, ARC-002, OBJ-05 (similitudes V2) |

#### Contexte

15 M pages d'archives hétérogènes (imprimés, machine à écrire, photocopies, manuscrits, tableaux, formules) ; recherche plein texte et surlignage dans la visionneuse exigés ; hébergement souverain ; corpus texte destiné à la détection de similitudes (V2). Deux familles de moteurs sont crédibles : l'OCR classique et les modèles vision-langage (VLM, ex. famille Qwen-VL ≈ 27B, ou modèles OCR spécialisés plus petits : PaddleOCR-VL, dots.ocr, olmOCR, MinerU).

#### Options comparées

| Critère | A. OCRmyPDF / Tesseract | B. Hybride (Tesseract + VLM ciblé) | C. Entièrement IA (VLM) |
|---|---|---|---|
| Couche texte **positionnée** (surlignage, recherche dans le PDF, NUM-008) | ✅ native (hOCR → PDF/A) | ✅ via Tesseract | ⚠️ seulement si le modèle fournit des boîtes fiables (*grounding*), sinon dégradée |
| Qualité sur imprimé propre | Bonne | Bonne | Très bonne |
| Qualité sur documents dégradés, tableaux, multi-colonnes, manuscrit | Faible à moyenne | Bonne sur les pages reprises | Bonne |
| Fidélité au texte source | Erreurs visibles, **confiance par mot** | Idem + texte enrichi signalé comme tel | **Risque d'hallucination** (texte « corrigé », omis, répété ou inventé), pas de confiance fiable |
| Déterminisme / reproductibilité | Oui | Partielle | Faible (version du modèle, paramètres, prompt) |
| Extraction de métadonnées (page de titre) | Non | ✅ sur pages ciblées | ✅ |
| Matériel | CPU | CPU + 1 à 2 GPU | ≥ 8 GPU (classe H100) pour la campagne |
| Ordre de grandeur pour 15 M pages (à mesurer au pilote) | ≈ 12 500 heures-cœur (≈ 8 j sur 64 cœurs) | + ≈ 100–500 h-GPU selon le ciblage | ≈ 4 000–5 000 h-GPU (≈ 25 j sur 8 GPU) |
| Exploitation | Simple | Moyenne (vLLM, pilotes GPU) | Lourde |
| Impact sur les similitudes (V2) | Bruit d'OCR | Bruit réduit, provenance tracée | Risque de texte inventé dans le corpus de référence |
| AI Act | Non concerné | Tâche procédurale étroite, risque minimal probable (à confirmer) | Idem |

#### Décision et justification

Option **A en V1** : seule option qui satisfait nativement NUM-008 (couche texte positionnée) à coût CPU, déterministe et simple à exploiter ; la copie maîtresse étant l'image numérisée (WORM), les erreurs d'OCR n'altèrent pas la préservation et le texte peut être **régénéré à tout moment** par un meilleur moteur. Les options B et C restent ouvertes : l'architecture ci-dessous les rend activables par configuration et par ajout d'un adaptateur.

#### Conception imposée pour garder la substituabilité

1. **Deux responsabilités séparées** dans la chaîne :
   - *Couche texte du PDF de diffusion* (`ITextLayerBuilder`) : produit le PDF/A cherchable à partir de blocs **positionnés** ;
   - *Extraction de texte* (`ITextExtractionEngine`) : produit un **résultat normalisé** indépendant du moteur.
2. **Résultat normalisé** `TextExtractionResult` (JSON versionné, stocké dans `text/{extractionId}.json` + texte brut `.txt`) : par page → blocs (`type` : paragraphe, titre, tableau, formule, légende, manuscrit), texte, **boîte englobante optionnelle**, confiance optionnelle, langue ; en tête : moteur, version, empreinte du modèle, version du prompt, paramètres, durée. Tout moteur (Tesseract via hOCR, ABBYY, VLM) produit ce format.
3. **Capacités déclarées** par moteur : `ProducesPositions`, `ProducesConfidence`, `ProducesLayout`, `ProducesMetadata`, `RequiresGpu`. Le `ITextLayerBuilder` n'accepte qu'un résultat `ProducesPositions` ; à défaut (option C sans *grounding*), la couche texte reste produite par Tesseract ou le surlignage est déclaré dégradé — décision à prendre au moment du passage en C.
4. **Stratégie de routage configurable** (`Pnmt:Ingestion:Extraction`) :

   ```jsonc
   {
     "Strategy": "ocr",                    // ocr | hybrid | ai
     "PrimaryEngine": "ocrmypdf-tesseract",
     "EnrichmentEngine": null,             // ex. "vlm-qwen" en hybrid
     "Hybrid": {
       "PageConfidenceBelow": 0.70,
       "BlockTypes": ["table", "formula", "handwriting"],
       "TitlePages": 3,
       "MaxGpuPagesPerHour": 4000
     }
   }
   ```

   La stratégie est **figée dans chaque extraction** (traçabilité) ; la changer n'affecte que les nouveaux traitements et les retraitements demandés.
5. **Extractions multiples par fichier**, une seule **active** pour l'indexation (table `ingestion.text_extraction`, §8.6) : `primary` (moteur principal), `enrichment` (pages reprises par le VLM), `candidate` (essai d'un nouveau moteur, non indexé). L'index utilise le texte fusionné de l'extraction active : pages enrichies prioritaires, provenance conservée par page.
6. **Retraitement du fonds** : commande `ingestion.reextract-text.v1` (catalogue d'événements §6) sur une sélection (lot, établissement, confiance moyenne < seuil, période), exécutée à basse priorité ; résultat comparé à l'extraction active avant bascule (rapport CER estimé, longueur, taux de pages modifiées).
7. **Adaptateur VLM** (le moment venu) : worker de profil `ai-extraction` appelant un serveur d'inférence **auto-hébergé** compatible API OpenAI (vLLM) déployé sur un pool de nœuds `gpu` optionnel (§2, §15.2) ; prompt versionné dans le dépôt ; température 0 ; contrôle anti-hallucination automatique (comparaison avec le texte Tesseract quand il existe : un bloc VLM sans recouvrement lexical minimal est signalé pour revue).
8. **Métadonnées suggérées** (page de titre) : stockées comme **suggestions** sur la fiche, jamais appliquées sans validation humaine (relève des fonctions IA de la V2, décision C5).

#### Critères de passage à l'option B puis C

Mesurés sur le jeu de référence du pilote (≈ 200 pages transcrites manuellement, représentatives des archives) :

| Critère | Seuil pour activer B | Seuil pour envisager C |
|---|---|---|
| Gain de taux d'erreur caractère (CER) sur pages à faible confiance | ≥ 30 % relatif | Le VLM bat Tesseract sur **tous** les types de pages |
| Taux d'hallucination (texte absent de la source) | < 1 % des blocs, tous signalés par le contrôle automatique | < 0,1 % des blocs |
| Couche texte positionnée | Fournie par Tesseract | Boîtes du VLM exploitables pour le surlignage (écart < 1 ligne) |
| Coût | Budget GPU validé par le commanditaire | Coût par 1 000 pages comparable au coût total de B |
| Gouvernance | Évaluation AI Act faite, modèle et licence validés | Idem + procédure de montée de version du modèle |

#### Conséquences

- ✅ V1 simple, sur CPU ; le texte reste régénérable car les maîtres sont conservés.
- ✅ Changement de moteur = nouvel adaptateur + configuration + retraitement ciblé ; aucun changement des contrats OpenAPI ni du modèle documentaire.
- ⚠️ Le format normalisé et la table `text_extraction` sont à réaliser dès la V1 (léger surcoût, ≈ 2 à 3 jours).
- ⚠️ Un passage à C sans boîtes fiables dégraderait NUM-008 : à arbitrer explicitement.
- Risque associé : R11 (§20).

## 11. Recherche

**Index** `documents-v{N}` (alias `documents`) — un document OpenSearch par document publié (version publiée) ou validé sous embargo :

| Champ | Type | Analyse |
|---|---|---|
| `pnmtId` | keyword | — |
| `documentType`, `institutionId`, `unitPath` (ids ancêtres), `disciplineIds`, `disciplinePath`, `language`, `licenseCode` | keyword | Facettes |
| `year` | integer | Facette, tri |
| `title`, `subtitle` | text (`french` + sous-champ `exact` keyword normalisé + `suggest` completion) | Analyseur français : élision, minuscules, ASCII folding, stop words, stemmer léger |
| `abstracts.fr`, `abstracts.en` | text (`french` / `english`) | — |
| `authors`, `supervisors` | text (`name` : minuscules, ASCII folding) + keyword | — |
| `keywords` | text + keyword | — |
| `content` | text (`french`, texte de l'**extraction active**, ADR-001), `index_options: offsets`, non stocké dans `_source` (stocké dans un champ `content` à `store: true` pour les extraits) | Texte intégral |
| `viewLevel`, `recordVisibility`, `ownerInstitutionId`, `embargoEnd`, `withdrawn` | keyword / date / boolean | Filtres d'accès |
| `publishedAt` | date | Tri |
| `popularity` | integer | Mise en avant (VALS-003) |

**Requête** : `bool` avec `must` = `multi_match` (title^4, authors^3, keywords^3, abstracts^2, content^1) ou champs ciblés ; `filter` = facettes + filtre d'accès (`AccessFilterBuilder`). La recherche dans `content` et les extraits (`highlight`) ne s'appliquent qu'aux documents dont le contenu est consultable par le sujet : la requête est construite en deux clauses `should` — métadonnées sur tous les documents visibles, `content` uniquement sous filtre de consultation.

**Volumétrie** : 150 000 documents × ≈ 100 pages × ≈ 2 000 caractères ≈ 30 Go de texte → index ≈ 60–90 Go avec réplique. 3 nœuds × 32 Go RAM (heap 16 Go) suffisent. Deux shards primaires, une réplique.

**Réindexation** : nouvel index `documents-v{N+1}`, `discovery.reindex-all.v1`, bascule de l'alias, suppression de l'ancien (sans interruption).

**Préparation V2** : un index `chunks-v1` (passages de ≈ 500 mots avec vecteur `knn_vector`) sera ajouté en V2 ; aucune incidence sur `documents`.

## 12. Résolution de la portée et décision d'accès

Pipeline d'une requête back-office :

1. **Authentification** : validation du JWT (émetteur, audience `pnmt-api`, signature JWKS mise en cache, expiration).
2. **Profil** : `CurrentUser` résout `user_profile` par `sub` (création à la première connexion, avec `reader` et `depositor`, RG-020), charge affectations actives et affiliations. Cache à deux niveaux, 10 s en mémoire locale et 50 s dans Valkey, soit 60 s au plus (US-007), invalidé à chaque changement d'habilitation.
3. **Politique d'endpoint** : `RequireAuthorization("POL-0xx")` — vérifie qu'au moins un **rôle utilisable** est autorisé : affectation active en base **et** (rôle non sensible **ou** `acr=mfa`). Refus `auth.mfa-required` si la MFA est le seul obstacle, sinon `access.denied`.
4. **Handler** : charge la ressource, appelle `IScopeGuard.CheckAsync(resource.OwnerUnitId, ct)`, qui renvoie un `Result` (descendants via `unit_closure`), ou la condition spécifique (créateur, encadrant, prestataire affecté).
5. **Listes** : `IScopeFilter.Apply(query)` ajoute `owner_unit_id IN (SELECT descendant_id FROM organization.unit_closure WHERE ancestor_id = ANY(@scopes))` — exposé par le module Organization via une vue en lecture seule `organization.v_unit_descendants` (seule exception autorisée au principe P2, documentée et testée).
6. **Contenus** : `IAccessDecisionService.Decide(subject, documentAccessView, action)` — fonction pure, testée par table de vérité.

## 13. Identifiants pérennes

- **V1** : identifiant `PNMT-AAAA-NNNNNN` + permalien `https://<domaine>/d/PNMT-AAAA-NNNNNN`, garanti stable (redirection vers la fiche courante, `410` explicite si retrait définitif avec fiche masquée).
- **V1.x / V2** (INT-004, Could) : Handle (préfixe à obtenir auprès du Handle.Net Registry) ou DOI (via un membre DataCite) ; le permalien interne reste la cible du résolveur. Colonne `persistent_identifier` prévue dans `catalog.document`.

## 14. Défense en profondeur

| Couche | Mesures |
|---|---|
| Réseau | Pare-feu de l'hébergeur, seul le reverse proxy exposé (443, et 22 pour SFTP sur IP prestataires autorisées) ; NetworkPolicies Kubernetes (deny par défaut, flux explicites) ; administration via bastion + VPN |
| Entrée | WAF (OWASP CRS), rate limiting (portail 60 req/min/IP en anonyme, recherche 30/min), limites de taille, protection anti-robot sur l'inscription |
| Identité | Keycloak : MFA (TOTP / WebAuthn) pour rôles sensibles, brute-force detection, politique de mot de passe (12 caractères, liste de mots de passe compromis) |
| Application | Refus par défaut, POL + portée, validation des entrées (FluentValidation + schémas JSON par type), requêtes paramétrées (EF Core), en-têtes de sécurité (CSP, HSTS, X-Frame-Options), CSRF non applicable (Bearer), CORS restreint aux origines du portail et du back-office |
| Fichiers | Quarantaine, antivirus, type réel, traitement dans des pods sans droits (non-root, système de fichiers en lecture seule, `seccomp`), outils PDF exécutés avec limites CPU/mémoire/temps |
| Données | Chiffrement au repos, sauvegardes chiffrées, comptes de service distincts par module (rôle PG par schéma), audit append-only |
| Secrets | HashiCorp Vault (ou OpenBao) + External Secrets Operator ; rotation des secrets techniques ; aucun secret dans les images ni le dépôt |
| Chaîne logicielle | Images minimales (chiselled / distroless), scan Trivy, SBOM (CycloneDX), signature Cosign, dépendances vérifiées (`dotnet list package --vulnerable`, `pnpm audit`) |

## 15. Infrastructure

### 15.1 Environnements

| Environnement | Hébergement | Données | Usage |
|---|---|---|---|
| Local | Docker Compose (`realisation/infra/local-dev`) | Jeu de démonstration | Développement |
| Intégration | Cluster hors production | Synthétiques | CI, tests d'intégration bout en bout |
| Recette | Cluster hors production | Jeu de recette anonymisé ou fictif | Recette MOA |
| Préproduction | Site principal, isolé | Copie anonymisée de la production | Validation de mise en production, tests de charge |
| Production | Site principal + secondaire | Réelles | — |

### 15.2 Kubernetes

- Distribution : **RKE2** (ou offre managée de l'hébergeur) — 3 nœuds de contrôle, nœuds de travail par pool : `general` (API, portail, Keycloak), `data` (PG, OpenSearch, RabbitMQ, avec disques locaux NVMe), `ocr` (nœuds CPU dédiés, autoscaling), `storage` (Ceph, Rook), `gpu` (**optionnel**, non provisionné en V1 ; prévu pour l'extraction IA, ADR-001).
- Ingress : **Traefik** ou **ingress-nginx** + cert-manager (certificats ACME ou PKI de l'hébergeur), ModSecurity.
- Opérateurs : CloudNativePG, OpenSearch Operator, RabbitMQ Cluster Operator, Rook (Ceph), KEDA, External Secrets.
- Manifestes : **Helm** chart `pnmt` (un sous-chart par composant applicatif) + valeurs par environnement dans `realisation/deploy/helm/` ; dépendances (opérateurs) en IaC séparée dans `realisation/infra/`.
- IaC : Terraform/OpenTofu si l'hébergeur fournit une API ; sinon Ansible pour les VM et RKE2.

### 15.3 Local

`realisation/infra/local-dev/docker-compose.yml` : PostgreSQL, RabbitMQ (management), stockage S3 de développement (ADR-002, + init des buckets), OpenSearch (1 nœud) + Dashboards, Redis, Keycloak (import de `docs/keycloak/realm-pnmt-dev.json`), ClamAV, Mailpit (SMTP de test), SFTP. L'API et les workers tournent depuis l'IDE ou en conteneur.

## 16. Pipeline CI/CD

GitHub Actions — workflows dans `.github/workflows/` (emplacement imposé par GitHub) : `ci.yml` (pull requests et `main`), `images.yml` (`main` et tags), `codeql.yml`, `deploy.yml` (à partir de l'itération 09) ; mises à jour de dépendances par Dependabot (`.github/dependabot.yml`). Runners hébergés par GitHub (Docker disponible nativement pour Testcontainers) ; runners auto-hébergés dans l'infrastructure cible pour le déploiement. Étapes :

| Étape | Jobs | Bloquant |
|---|---|---|
| `lint` | `dotnet format --verify-no-changes`, ESLint, Prettier, lint OpenAPI (Redocly), lint Markdown des contrats | Oui |
| `build` | `dotnet build -c Release`, `pnpm build` (portail, back-office) | Oui |
| `test` | Tests unitaires + architecture (.NET), Vitest (web) ; couverture publiée | Oui |
| `integration` | Tests d'intégration Testcontainers (service Docker-in-Docker), tests de contrat (OpenAPI, événements, politiques) | Oui |
| `security` | SAST CodeQL (C#, TypeScript ; nécessite GitHub Advanced Security si le dépôt est privé), analyse de dépendances (Dependabot, `dotnet list package --vulnerable`, `pnpm audit`), détection de secrets (gitleaks, et *secret scanning* GitHub si disponible) | Oui sur criticité haute |
| `package` | Images Docker (API, workers, portail, back-office), SBOM, scan Trivy, signature Cosign, push vers GHCR (`ghcr.io/<organisation>/pnmt-*`) ; miroir possible vers un registre de l'infrastructure cible pour le déploiement | Oui |
| `deploy` | Environnements GitHub avec règles de protection : intégration (auto sur `main`), recette (manuel sur tag `vX.Y.Z-rc.N`), préproduction et production (manuel sur tag `vX.Y.Z`, approbateurs requis) ; Job de migration puis `helm upgrade --atomic` | — |
| `smoke` | Scripts `realisation/deploy/scripts/smoke-*.sh` : santé, connexion, recherche, consultation d'un document public de référence | Oui (rollback auto si échec) |
| `e2e` | Playwright sur l'environnement d'intégration (nocturne) | Non bloquant sur pull request |

Versionnement sémantique, tags Git, notes de version générées.

## 17. Sauvegarde, restauration, PRA

| Donnée | Méthode | Fréquence | Rétention | Cible RPO |
|---|---|---|---|---|
| PostgreSQL | CloudNativePG : sauvegarde de base + archivage WAL continu vers un bucket du **site secondaire** | Base quotidienne, WAL continu | 35 j + mensuelles 12 mois | 1 h (5 min réaliste) |
| Stockage objet (maîtres et diffusion) | Réplication multisite Ceph RGW (asynchrone) + versionnement | Continue | Permanente (maîtres) | 24 h (minutes réalistes) |
| OpenSearch | Snapshots vers S3 secondaire | Quotidienne | 14 j | Reconstruisible (P7) |
| Keycloak | Base PostgreSQL dédiée, même politique | — | — | 1 h |
| Configuration | Git (Helm, IaC) | — | — | 0 |

**Restauration testée** chaque trimestre en préproduction (QUA-012, REC-012) : restauration PG à un instant donné, restauration d'un échantillon de maîtres depuis le site secondaire, réindexation, smoke tests ; procès-verbal dans `realisation/docs/operations/`.

**PRA** : perte du site principal → redémarrage en mode dégradé sur le site secondaire (consultation seule, puis dépôts) à partir des répliques, RTO 8 h visé ; nécessite une capacité de calcul réservée sur le site secondaire (à chiffrer, question Q2).

## 18. Niveaux de service, alertes, tableaux de bord

**SLO**

| SLO | Cible | Mesure |
|---|---|---|
| Disponibilité du portail | 99,5 % / mois | Sonde synthétique toutes les minutes (accueil, recherche, fiche) |
| Latence de recherche | p95 < 2 s, p99 < 4 s | Histogramme `http_server_request_duration` sur `searchDocuments` |
| Latence API back-office | p95 < 1 s (hors upload) | Idem |
| Délai d'ingestion d'un dépôt natif | p95 < 10 min jusqu'à `ready` | Écart `received_at` → `ready_at` |
| Intégrité | 0 alerte ouverte > 24 h | `integrity_alert` |

**Alertes** (Alertmanager → courriel + messagerie de l'équipe d'exploitation)

| Alerte | Seuil | Gravité |
|---|---|---|
| Portail indisponible | 3 sondes consécutives KO | Critique |
| Latence recherche | p95 > 2 s pendant 10 min | Majeure |
| Taux d'erreur 5xx | > 2 % pendant 5 min | Majeure |
| DLQ non vide | > 0 message pendant 15 min | Majeure |
| File OCR (dépôts natifs) | âge du plus ancien message > 30 min | Majeure |
| Échec d'intégrité | tout `preservation.integrity-failed` | Critique |
| Sauvegarde PG | dernière réussie > 26 h ou WAL en retard > 15 min | Critique |
| Réplication S3 | retard > 1 h | Majeure |
| Disque / stockage objet | > 80 % | Majeure |
| Certificat | expiration < 14 j | Mineure |
| Compte break-glass | toute connexion | Critique |

**Tableaux de bord Grafana** : vue d'ensemble (SLO), API (latences par `operationId`), chaîne d'ingestion (débit pages/h, files, rejets par cause), OpenSearch, PostgreSQL, RabbitMQ, stockage, sécurité (connexions refusées, 401/403 par surface, connexions MFA).

## 19. Packages clés

| Usage | Package (.NET) | Licence |
|---|---|---|
| Web | ASP.NET Core Minimal APIs, `Microsoft.AspNetCore.OpenApi` | MIT |
| Authentification | `Microsoft.AspNetCore.Authentication.JwtBearer` | MIT |
| Persistance | `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Design` (outil `dotnet-ef`), `Npgsql.EntityFrameworkCore.PostgreSQL`, `EFCore.NamingConventions` | MIT / PostgreSQL |
| Bus, Outbox, RabbitMQ | `WolverineFx`, `WolverineFx.EntityFrameworkCore`, `WolverineFx.Postgresql`, `WolverineFx.RabbitMQ`, `WolverineFx.FluentValidation` | MIT |
| Validation | `FluentValidation`, `JsonSchema.Net` (schémas par type) | Apache 2.0 / MIT |
| Stockage objet | `AWSSDK.S3` (API S3 standard, ADR-002) | Apache 2.0 |
| Recherche | `OpenSearch.Client` | Apache 2.0 |
| Cache | `StackExchange.Redis`, `Microsoft.Extensions.Caching.Hybrid`, `Microsoft.Extensions.Caching.StackExchangeRedis` | MIT |
| Courriel | `MailKit` | MIT |
| Keycloak (admin) | Appels REST typés écrits à la main (`HttpClient`), sans paquet dédié | — |
| Observabilité | `OpenTelemetry.*`, `Serilog.AspNetCore` (sink OTLP) | Apache 2.0 |
| Exports | `ClosedXML` (Excel), `QuestPDF` (PDF — licence communautaire gratuite sous un seuil de chiffre d'affaires : **à vérifier** pour le commanditaire, sinon alternative `PdfSharpCore`) | MIT / Community |
| Résilience | `Microsoft.Extensions.Http.Resilience` (Polly) | MIT / BSD |
| Tests | `xunit.v3`, `Shouldly` (FluentAssertions ≥ 8 est commercial), `NSubstitute`, `Testcontainers`, `ArchUnitNET`, `Bogus`, `Verify` | Apache 2.0 / MIT / BSD |

Web : voir `PNMT-CI-Guide-Conception-Technique.md` partie Web.

## 20. Risques identifiés

| # | Risque | Probabilité | Impact | Mitigation |
|---|---|---|---|---|
| R1 | Qualité OCR insuffisante sur les archives dégradées (machine à écrire, manuscrit, photocopies) | Élevée | Recherche plein texte peu fiable | Pilote sur 500 documents ; seuil de confiance ; correction manuelle (NUM-009) ; option ABBYY via `IOcrEngine` |
| R2 | Statut juridique des archives et autorisations d'auteurs | Élevée | Volume diffusable réduit, contentieux | Diffusion restreinte par défaut, autorisations tracées, retrait rapide, avis juridique (Q5) |
| R3 | Compétences d'exploitation Kubernetes / opérateurs dans l'équipe nationale | Moyenne | Disponibilité, sécurité | Transfert de compétences, runbooks, option offre managée, simplification (VM + Compose) en repli |
| R4 | Débit des prestataires ou qualité des livraisons | Moyenne | Calendrier de numérisation | Cahier des charges, contrôles automatiques, pénalités contractuelles, tableau de bord prestataires |
| R5 | Capacité réseau du datacenter (upload de livraisons volumineuses, consultation nationale) | Moyenne | Lenteurs | SFTP avec reprise, copie de diffusion compressée, cache, CDN national si disponible |
| R6 | Licences de dépendances devenant commerciales (cas MediatR, MassTransit, FluentAssertions) | Moyenne | Coût, migration | Inventaire des licences en CI, abstractions minces, choix d'alternatives documentés |
| R7 | Fuite de contenu restreint via la recherche (extraits) | Faible | Atteinte aux droits d'auteur | Filtre de consultation sur `content` et `highlight`, tests de non-fuite |
| R8 | Croissance du stockage au-delà de l'hypothèse | Moyenne | Coût | Suivi trimestriel, Ceph extensible par ajout d'OSD, compression de la copie de diffusion |
| R9 | Complexité du modèle à 8 types documentaires dès la V1 | Moyenne | Délai | Tronc commun Dublin Core, schémas JSON par type, priorisation des types dans le planning |
| R10 | Couplage Workflow / Catalog (propriété du statut) | Moyenne | Bugs de cohérence | Décision en phase 3 (fusion possible), tests d'intégration du cycle de vie |
| R11 | Qualité d'extraction insuffisante en V1 ou hallucinations lors d'un passage à l'IA (ADR-001) | Moyenne | Recherche dégradée, corpus de similitudes pollué | Extractions versionnées et réversibles, contrôle anti-hallucination, critères de passage mesurés, maîtres conservés pour retraitement |
| R12 | Exploitation de Ceph (compétence rare, opérations disques) (ADR-002) ; maturité du S3 de développement et de recette transitoire (RustFS, projet jeune) | Moyenne | Incident de stockage, perte de disponibilité | Rook, procédures d'exploitation et de restauration testées (itération 09), formation de l'équipe d'exploitation, support communautaire ou commercial à prévoir ; repli SeaweedFS pour le développement et la recette transitoire, essai `s3-trial` rejoué à chaque montée de version |
