# PNMT-CI — Catalogue des événements

> Version 0.5 · 2026-12-30 · Statut : **à valider (Gate 3)** — aligné sur les spécifications fonctionnelles v0.1, corrigé en itération 01
> Contrat asynchrone de référence : aucun événement n'est publié sans entrée dans ce catalogue (règle de réalisation n° 2). Les tests de contrat vérifient les payloads.

## 1. Portée

Événements d'intégration échangés entre les modules du monolithe et les workers via RabbitMQ, publiés exclusivement par l'**Outbox transactionnel** (`PNMT-CI-Architecture-Technique.md` §6). Les événements de domaine internes à un module (non publiés) ne figurent pas ici. Les **commandes de traitement** adressées aux workers (OCR, antivirus…) sont listées au §6 : elles suivent la même enveloppe.

## 2. Topologie

- Exchange `pnmt.events` (type `topic`, durable) : tous les événements d'intégration ; clé de routage = `eventName` (ex. `workflow.document-published.v1`).
- Exchange `pnmt.commands` (type `direct`, durable) : commandes de traitement ; clé de routage = nom de la file.
- Chaque consommateur a sa propre file quorum `pnmt.<consommateur>.<sujet>` liée aux clés qui l'intéressent, avec une DLQ `…​.dlq`.
- Limite de relivraison explicite sur chaque file quorum (`x-delivery-limit` = 20) : un message rendu 20 fois au courtier sans acquittement (arrêts répétés du consommateur) va dans la DLQ au lieu d'être détruit. Ce transfert par le courtier est « au plus une fois » (défaut de RabbitMQ).
- Priorité : les commandes issues des dépôts natifs ont la priorité 5, celles des lots de numérisation de masse 1.

| Événement | Producteur | Consommateurs |
|---|---|---|
| `organization.unit-created.v1` | Organization | Discovery (facettes), Reporting |
| `organization.unit-updated.v1` | Organization | Discovery (réindexation des documents de l'unité), Reporting, Access (cache des portées) |
| `access.role-assigned.v1` | Access | Notification |
| `access.role-revoked.v1` | Access | Notification |
| `access.affiliation-requested.v1` | Access | Notification |
| `access.affiliation-request-decided.v1` | Access | Notification |
| `access.affiliation-changed.v1` | Access | Notification (aucun gabarit en V1 : événement non consommé) |
| `access.affiliation-expiring.v1` | Access | Notification |
| `access.provider-account-expiring.v1` | Access | Notification |
| `catalog.document-created.v1` | Catalog | Reporting |
| `catalog.document-updated.v1` | Catalog | Discovery (si publié), Reporting |
| `catalog.version-added.v1` | Catalog | Reporting |
| `ingestion.file-received.v1` | Ingestion | Reporting |
| `ingestion.file-ready.v1` | Ingestion | Catalog (état du fichier), Digitization (item), Discovery (si publié), Preservation |
| `ingestion.file-rejected.v1` | Ingestion | Catalog, Digitization, Notification |
| `ingestion.text-extraction-activated.v1` | Ingestion | Discovery (réindexation du contenu), Reporting |
| `workflow.document-submitted.v1` | Workflow | Notification, Reporting |
| `workflow.level-advanced.v1` | Workflow | Notification, Reporting |
| `workflow.correction-requested.v1` | Workflow | Notification, Reporting |
| `workflow.document-rejected.v1` | Workflow | Notification, Reporting |
| `workflow.document-validated.v1` | Workflow | Notification, Preservation (scellement du maître), Reporting |
| `workflow.document-published.v1` | Workflow | Discovery (indexation), Notification, Reporting |
| `workflow.document-withdrawn.v1` | Workflow | Discovery (désindexation / masquage), Notification, Reporting |
| `rights.policy-changed.v1` | Rights | Discovery (mise à jour des filtres d'accès) |
| `rights.embargo-expired.v1` | Rights | Workflow (publication), Notification |
| `rights.guest-granted.v1` | Rights | Notification |
| `digitization.batch-created.v1` | Digitization | Reporting |
| `digitization.delivery-received.v1` | Digitization | Notification, Reporting |
| `digitization.item-accepted.v1` | Digitization | Workflow (passage au circuit), Reporting |
| `digitization.item-rejected.v1` | Digitization | Notification, Reporting |
| `preservation.integrity-failed.v1` | Preservation | Notification (alerte), Reporting |
| `preservation.replica-verified.v1` | Preservation | Reporting |

Le journal d'audit ne consomme aucun événement : il est alimenté par le middleware `[Audited]`, dans la transaction de la commande (`PNMT-CI-Securite.md` §10).

## 3. Enveloppe commune

Tout message (événement ou commande) est un JSON UTF-8 :

| Champ | Type | Obligatoire | Description |
|---|---|---|---|
| `eventId` | UUID | oui | Identifiant unique (clé d'idempotence des consommateurs) |
| `eventType` | string | oui | `event` ou `command` |
| `eventName` | string | oui | `<domaine>.<evenement>.v<N>` |
| `eventVersion` | int | oui | Version du schéma du payload |
| `topic` | string | oui | Exchange de publication (`pnmt.events`, `pnmt.commands`) |
| `producer` | string | oui | Module producteur (`catalog`, `workflow`…) et version applicative (`catalog@1.4.0`) |
| `occurredAt` | date-time UTC | oui | Instant du fait métier |
| `correlationId` | string | oui | Identifiant de corrélation de la requête d'origine (trace OpenTelemetry) |
| `causationId` | UUID | non | `eventId` du message qui a causé celui-ci |
| `actorUserId` | UUID | non | Utilisateur à l'origine (absent pour les traitements système) |
| `scopeUnitId` | UUID | non | Unité organisationnelle concernée (cloisonnement, audit) |
| `dataClassification` | string | oui | Classification la plus élevée du payload : `public`, `internal`, `personal`, `restricted` |
| `payload` | object | oui | Données propres à l'événement |

Exemple :

```json
{
  "eventId": "6f1c2b0e-8a4d-4b8a-9a77-1f0d3c2e9b10",
  "eventType": "event",
  "eventName": "workflow.document-published.v1",
  "eventVersion": 1,
  "topic": "pnmt.events",
  "producer": "workflow@0.1.0",
  "occurredAt": "2027-03-14T10:22:31Z",
  "correlationId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "actorUserId": "0b7e…",
  "scopeUnitId": "a12c…",
  "dataClassification": "internal",
  "payload": {
    "documentId": "c3d1…",
    "pnmtId": "PNMT-2027-000123",
    "versionId": "e9f0…",
    "versionNumber": 1,
    "ownerUnitId": "a12c…",
    "institutionId": "77ab…",
    "publishedAt": "2027-03-14T10:22:31Z"
  }
}
```

**Classification**
- `public` : données diffusables sur le portail (titre, identifiant PNMT).
- `internal` : identifiants techniques, états.
- `personal` : données personnelles (noms, courriels) — à éviter dans les payloads ; préférer les identifiants.
- `restricted` : motifs de rejet, contenus de pièces justificatives — interdits dans les payloads (référencer l'identifiant, le consommateur relit via l'API interne du module).

**Règles de compatibilité** : ajout de champ optionnel = même version ; suppression, renommage ou changement de type = nouvelle version (`.v2`) publiée en parallèle de la précédente pendant la migration des consommateurs.

## 4. Événements

Notation : *champ* (type, classification). Tous les UUID sont des identifiants internes.

### 4.1 Organization

**`organization.unit-created.v1`** — une unité est créée.
- `unitId` (uuid, internal), `parentId` (uuid|null, internal), `institutionId` (uuid, internal), `type` (string, internal), `name` (string, public)

**`organization.unit-updated.v1`** — renommage, déplacement, activation/désactivation.
- `unitId` (uuid, internal), `changes` (string[], internal : `name`, `parent`, `active`), `previousParentId` (uuid|null, internal), `newParentId` (uuid|null, internal)

### 4.2 Access

**`access.role-assigned.v1`**
- `assignmentId` (uuid, internal), `userId` (uuid, internal), `role` (string, internal), `scopeUnitId` (uuid|null, internal), `endDate` (date|null, internal)

**`access.role-revoked.v1`**
- `assignmentId` (uuid, internal), `userId` (uuid, internal), `role` (string, internal), `reason` (string, internal : `manual`, `expired`, `periodic_review`, `account_disabled`), `endDate` (date, internal, facultatif : dernier jour de l'affectation si `reason` = `expired`, sinon `null` ou absent)

**`access.affiliation-requested.v1`** — demande d'affiliation déposée (US-011).
- `requestId` (uuid, internal), `userId` (uuid, internal), `institutionId` (uuid, internal), `affiliationStatus` (string, internal)

**`access.affiliation-request-decided.v1`** — demande approuvée ou refusée (US-012) ; le motif se lit via `IAccessModule` (classification `restricted`).
- `requestId` (uuid, internal), `userId` (uuid, internal), `institutionId` (uuid, internal), `decision` (string, internal : `approved`, `rejected`)

**`access.affiliation-changed.v1`**
- `userId` (uuid, internal), `institutionId` (uuid, internal), `change` (string, internal : `granted`, `updated`, `revoked`, `expired` ; `granted` = créée ou renouvelée automatiquement (RG-035), ou demande approuvée ; `updated` = statut ou date de fin modifiés par `updateAffiliation`), `source` (string, internal)

**`access.affiliation-expiring.v1`** — préavis d'échéance, émis une seule fois par affiliation et par date de fin par la tâche planifiée quotidienne (RG-038).
- `affiliationId` (uuid, internal), `userId` (uuid, internal), `institutionId` (uuid, internal), `endDate` (date, internal)

**`access.provider-account-expiring.v1`** — préavis de fin d'un compte prestataire, émis une seule fois par compte et par date de fin par la tâche planifiée quotidienne (RG-023).
- `userId` (uuid, internal), `endDate` (date, internal : premier jour où le compte n'ouvre plus de droits)

### 4.3 Catalog

**`catalog.document-created.v1`**
- `documentId` (uuid, internal), `pnmtId` (string, public), `documentType` (string, public), `ownerUnitId` (uuid, internal), `origin` (string, internal : `deposit`, `digitization`, `import`)

**`catalog.document-updated.v1`** — métadonnées modifiées.
- `documentId` (uuid, internal), `versionId` (uuid, internal), `changedFields` (string[], internal), `status` (string, internal)

**`catalog.version-added.v1`**
- `documentId` (uuid, internal), `versionId` (uuid, internal), `versionNumber` (int, internal), `previousVersionId` (uuid, internal)

### 4.4 Ingestion

**`ingestion.file-received.v1`**
- `storedFileId` (uuid, internal), `context` (object, internal : `{kind: "document"|"delivery", documentId?, deliveryId?, batchItemId?}`), `sizeBytes` (long, internal), `declaredSha256` (string|null, internal)

**`ingestion.file-ready.v1`** — tous les contrôles et traitements ont réussi.
- `storedFileId` (uuid, internal), `context` (object, internal), `sha256` (string, internal), `mediaType` (string, internal), `pageCount` (int, internal), `pdfaConformance` (string|null, internal), `ocrApplied` (bool, internal), `extractionId` (uuid|null, internal), `extractionEngine` (string|null, internal : ex. `ocrmypdf-tesseract`), `extractionStrategy` (string|null, internal : `ocr`, `hybrid`, `ai`), `meanConfidence` (number|null, internal), `textObjectKey` (string|null, internal), `masterObjectKey` (string, internal), `accessObjectKey` (string, internal), `autoQualityIssues` (object[], internal : codes `QualityIssue` de l'OpenAPI)

**`ingestion.file-rejected.v1`**
- `storedFileId` (uuid, internal), `context` (object, internal), `reason` (string, internal : `virus_detected`, `unsupported_format`, `checksum_mismatch`, `corrupted`, `too_large`, `processing_failed`), `detail` (string, internal — sans contenu du fichier)

**`ingestion.text-extraction-activated.v1`** — une nouvelle extraction devient active pour un fichier (retraitement, enrichissement hybride, changement de moteur ; ADR-001).
- `storedFileId` (uuid, internal), `extractionId` (uuid, internal), `previousExtractionId` (uuid|null, internal), `role` (string, internal : `primary`, `enrichment`), `engine` (string, internal), `strategy` (string, internal), `pagesChanged` (int, internal), `textObjectKey` (string, internal)

### 4.5 Workflow

**`workflow.document-submitted.v1`**
- `documentId` (uuid, internal), `pnmtId` (string, public), `versionId` (uuid, internal), `ownerUnitId` (uuid, internal), `validationLevel` (int, internal), `levelKind` (string, internal : `supervisor_opinion`, `validator`), `resubmission` (bool, internal)

**`workflow.level-advanced.v1`** — un niveau intermédiaire est franchi (avis favorable ou validation non finale, US-030, US-035).
- `documentId` (uuid, internal), `versionId` (uuid, internal), `ownerUnitId` (uuid, internal), `fromLevel` (int, internal), `toLevel` (int, internal), `levelKind` (string, internal : `supervisor_opinion`, `validator`), `levelUnitId` (uuid|null, internal)

**`workflow.correction-requested.v1`**
- `documentId` (uuid, internal), `versionId` (uuid, internal), `decisionId` (uuid, internal — le motif se lit via l'API du module, classification `restricted`), `depositorUserId` (uuid, internal)

**`workflow.document-rejected.v1`**
- `documentId` (uuid, internal), `versionId` (uuid, internal), `decisionId` (uuid, internal), `depositorUserId` (uuid, internal)

**`workflow.document-validated.v1`** — dernier niveau validé.
- `documentId` (uuid, internal), `pnmtId` (string, public), `versionId` (uuid, internal), `mainStoredFileId` (uuid, internal), `ownerUnitId` (uuid, internal), `depositorUserId` (uuid, internal), `willPublish` (bool, internal), `embargoEndDate` (date|null, internal)

**`workflow.document-published.v1`**
- `documentId` (uuid, internal), `pnmtId` (string, public), `versionId` (uuid, internal), `versionNumber` (int, internal), `ownerUnitId` (uuid, internal), `institutionId` (uuid, internal), `publishedAt` (date-time, public), `trigger` (string, internal : `validation`, `embargo_expired`, `republish`)

**`workflow.document-withdrawn.v1`**
- `documentId` (uuid, internal), `pnmtId` (string, public), `mode` (string, internal : `temporary`, `permanent`), `hideRecord` (bool, internal), `decisionId` (uuid, internal)

### 4.6 Rights

**`rights.policy-changed.v1`**
- `documentId` (uuid, internal), `viewLevel` (string, internal), `downloadLevel` (string, internal), `recordVisibility` (string, internal), `embargoEndDate` (date|null, internal), `licenseCode` (string|null, public), `previous` (object, internal : mêmes champs)

**`rights.embargo-expired.v1`** — émis par la tâche planifiée quotidienne.
- `documentId` (uuid, internal), `pnmtId` (string, public), `embargoEndDate` (date, internal)

**`rights.guest-granted.v1`** — invitation créée (US-050) ; le courriel de l'invité se lit via l'API interne du module (classification `personal`).
- `grantId` (uuid, internal), `documentId` (uuid, internal), `pnmtId` (string, public), `endDate` (date, internal), `canDownload` (bool, internal)

### 4.7 Digitization

**`digitization.batch-created.v1`**
- `batchId` (uuid, internal), `ownerUnitId` (uuid, internal), `itemCount` (int, internal)

**`digitization.delivery-received.v1`**
- `deliveryId` (uuid, internal), `batchId` (uuid, internal), `fileCount` (int, internal), `totalBytes` (long, internal), `providerUserId` (uuid, internal)

**`digitization.item-accepted.v1`** — contrôle qualité humain positif.
- `batchItemId` (uuid, internal), `batchId` (uuid, internal), `documentId` (uuid, internal), `storedFileId` (uuid, internal), `pageCount` (int, internal)

**`digitization.item-rejected.v1`**
- `batchItemId` (uuid, internal), `batchId` (uuid, internal), `documentId` (uuid, internal), `stage` (string, internal : `automatic`, `quality_check`), `issueCodes` (string[], internal)

### 4.8 Preservation

**`preservation.integrity-failed.v1`** — criticité haute, déclenche une alerte.
- `alertId` (uuid, internal), `storedFileId` (uuid, internal), `objectKey` (string, internal), `kind` (string, internal : `checksum_mismatch`, `missing_object`, `replica_mismatch`), `expectedSha256` (string, internal), `actualSha256` (string|null, internal), `site` (string, internal : `primary`, `secondary`)

**`preservation.replica-verified.v1`**
- `runId` (uuid, internal), `checkedObjects` (long, internal), `mismatches` (int, internal), `completedAt` (date-time, internal)

## 5. Idempotence et erreurs

- Les consommateurs enregistrent `eventId` dans une table `inbox` (par module) dans la transaction de traitement ; un message déjà vu est acquitté sans effet.
- Échec transitoire : 5 tentatives avec backoff exponentiel (1 s → 5 min) ; ensuite DLQ et alerte.
- Ordre : non garanti entre événements ; les consommateurs comparent les versions (`versionNumber`, `occurredAt`) et ignorent un événement plus ancien que l'état connu.

## 6. Commandes de traitement (`pnmt.commands`)

| Commande | File | Producteur | Consommateur | Payload |
|---|---|---|---|---|
| `ingestion.scan-file.v1` | `pnmt.ingestion.scan` | Ingestion (API) | Worker ingestion | `storedFileId`, `quarantineObjectKey`, `declaredSha256` |
| `ingestion.process-pdf.v1` | `pnmt.ingestion.process` | Worker ingestion | Worker OCR | `storedFileId`, `sourceObjectKey`, `needsOcr`, `languages` (`["fra","eng"]`), `priority` |
| `ingestion.enrich-text.v1` | `pnmt.ingestion.enrich` | Worker OCR (stratégie `hybrid`) | Worker `ai-extraction` (optionnel) | `storedFileId`, `primaryExtractionId`, `pages[]`, `reasons[]` (`low_confidence`, `table`, `formula`, `handwriting`, `title_page`), `priority` |
| `ingestion.reextract-text.v1` | `pnmt.ingestion.reextract` | Administration (préservation) | Worker OCR ou `ai-extraction` selon le moteur | `runId`, `storedFileIds[]`, `engine`, `role` (`primary` ou `candidate`), `autoActivate` (bool) |
| `discovery.index-document.v1` | `pnmt.discovery.index` | Discovery | Worker indexation | `documentId`, `versionId`, `reason` |
| `discovery.reindex-all.v1` | `pnmt.discovery.reindex` | Administration | Worker indexation | `fromDocumentId?`, `batchSize` |
| `preservation.check-fixity.v1` | `pnmt.preservation.fixity` | Preservation (planificateur, API) | Worker préservation | `runId`, `storedFileIds[]` |
| `notification.send.v1` | `pnmt.notification.send` | Notification | Worker notifications | `templateCode`, `recipientUserId` ou `recipientEmail` (classification `personal`), `variables` (identifiants, codes et dates seulement : adresse, noms et motif se lisent à l'envoi, via l'interface du module) |
| `reporting.export.v1` | `pnmt.reporting.export` | Reporting | Worker exports | `exportId`, `format`, `filters`, `requestedBy` |

Gabarits de notification et destinataires : matrice RG-250 (`PNMT-CI-Specifications-Fonctionnelles-Pilotage-Preservation.md` §1.4).
