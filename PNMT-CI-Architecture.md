# PNMT-CI — Architecture générale

> Version 0.1 · 2026-12-24 · Statut : **à valider (Gate 1)**
> Sources : `cahier_besoins.txt` v0.1, décisions de cadrage consignées au §1.4.
> Ce document fait foi pour la vue d'ensemble ; le détail implémentable est dans `PNMT-CI-Architecture-Technique.md` (phase 2).

## Table des matières

1. [Contexte & objectifs](#1-contexte--objectifs)
2. [Vue d'ensemble](#2-vue-densemble)
3. [Applications clientes](#3-applications-clientes)
4. [Couche API](#4-couche-api)
5. [Modules](#5-modules)
6. [Messagerie et traitements asynchrones](#6-messagerie-et-traitements-asynchrones)
7. [Couche données](#7-couche-données)
8. [Modèle de données](#8-modèle-de-données)
9. [Stack technique](#9-stack-technique)
10. [Cloisonnement par établissement](#10-cloisonnement-par-établissement)
11. [Chaîne de numérisation et d'ingestion](#11-chaîne-de-numérisation-et-dingestion)
12. [Sécurité & conformité](#12-sécurité--conformité)
13. [Rôles & permissions](#13-rôles--permissions)
14. [Infrastructure & déploiement](#14-infrastructure--déploiement)
15. [Observabilité & niveaux de service](#15-observabilité--niveaux-de-service)
16. [Préparation de la V2 (similitudes, IA)](#16-préparation-de-la-v2-similitudes-ia)
17. [Questions ouvertes & recommandations](#17-questions-ouvertes--recommandations)

---

## 1. Contexte & objectifs

### 1.1 Problème

Les travaux académiques ivoiriens sont dispersés (papier, supports numériques hétérogènes, systèmes propres à chaque établissement) : accès difficile, risque de perte, absence de catalogue national, faible visibilité, plagiat difficile à détecter, pas de statistiques consolidées.

### 1.2 Objectifs (OBJ-01 à OBJ-08)

Bibliothèque numérique nationale, préservation durable, accès facilité, diffusion de la recherche, réduction du plagiat (V2), coopération inter-universités, indicateurs nationaux, visibilité internationale.

### 1.3 Paramètres clés (hypothèses de dimensionnement)

| Paramètre | Valeur retenue | Statut |
|---|---|---|
| Établissements (publics + privés) | ≈ 60 | Hypothèse |
| Stock d'archives à numériser | ≈ 150 000 documents, ≈ 15 M pages | Hypothèse |
| Volume des copies maîtresses | ≈ 30 To (+ ≈ 8 To de copies de diffusion) | Hypothèse |
| Flux de dépôts natifs | ≈ 20 000 / an | Hypothèse |
| Utilisateurs simultanés | 2 000 (pic) | Hypothèse |
| Comptes utilisateurs | ≈ 300 000 à 5 ans | Hypothèse |
| Temps de réponse recherche | p95 < 2 s | Cible |
| Disponibilité | 99,5 % mensuelle hors maintenance planifiée | Cible |
| Sauvegarde | RPO 24 h (métadonnées : 1 h), RTO 8 h | Hypothèse |

### 1.4 Décisions de cadrage (Gate 0)

| # | Décision |
|---|---|
| C1 | Plateforme nationale unique, administration nationale, délégation par établissement |
| C2 | Les 8 types documentaires dès la V1 (mémoires L/M, thèses, archives, rapports de stage, articles, ouvrages, actes) |
| C3 | Numérisation réalisée par des **prestataires externes** ; la plateforme réceptionne, contrôle, océrise, archive |
| C4 | Accès gratuit à 3 niveaux (public / authentifié / restreint établissement ou invités) + embargo ; aucun paiement en V1 |
| C5 | Détection de similitudes et IA en **V2** ; la V1 prépare le socle (texte extrait, index, file de traitements) |
| C6 | Hébergement souverain en Côte d'Ivoire, stack open source |
| C7 | Identité centralisée Keycloak, MFA pour les rôles sensibles |
| C8 | Documents en français, code en anglais, dépôt GitHub et CI GitHub Actions (décision du 2026-12-24, remplace GitLab) |

### 1.5 Hors périmètre V1

HPE-001 à HPE-006 (rédaction en ligne, inscriptions, notes, soutenances, vente, remplacement des SIGB), paiement, détection de similitudes, IA, application mobile native (le responsive web couvre QUA-001), notifications SMS.

---

## 2. Vue d'ensemble

### 2.1 Style d'architecture — décision

| Option | Pour | Contre |
|---|---|---|
| **A. Monolithe modulaire + workers asynchrones** (recommandé) | Un seul déploiement applicatif, transactions locales simples, coût d'exploitation compatible avec une équipe nationale réduite ; les traitements lourds (OCR, indexation, intégrité) sont isolés dans des workers qui montent en charge indépendamment | Discipline de modularité à faire respecter (tests d'architecture) ; montée en charge de l'API par réplication du bloc entier |
| B. Microservices (un service par domaine) | Déploiements et scalabilité indépendants par domaine | Cohérence distribuée, observabilité, CI/CD et exploitation nettement plus coûteux ; volumétrie transactionnelle modeste (≈ 20 000 dépôts/an) qui ne le justifie pas |
| C. Logiciel d'archive ouverte existant (DSpace, Dataverse…) personnalisé | Fonctions de dépôt institutionnel et OAI-PMH natives | Circuit de numérisation prestataire, cloisonnement national/établissement, tableaux de bord et règles d'accès spécifiques difficiles à intégrer ; dépendance à un cycle de version externe |

**Recommandation : A.** La charge réelle est concentrée sur le traitement de fichiers (15 M pages à océriser) et la recherche, pas sur les transactions : ce sont ces deux points qu'on découple et qu'on fait monter en charge horizontalement (QUA-005). Les modules du monolithe ont des frontières strictes (schéma de base par module, communication par interfaces ou événements internes) : un module pourra être extrait plus tard si nécessaire. L'option C reste une alternative crédible si le commanditaire privilégie un produit standard ; elle est à reconsidérer si le budget de développement est très contraint.

### 2.2 Diagramme

```mermaid
flowchart LR
  subgraph Clients
    P[Portail public<br/>Next.js SSR]
    BO[Back-office<br/>React SPA]
    PRE[Prestataires<br/>SFTP / back-office]
    PART[Partenaires<br/>API, OAI-PMH V1.x]
  end

  subgraph Entrée
    RP[Reverse proxy / WAF<br/>TLS, rate limiting]
    KC[Keycloak<br/>OIDC, MFA]
  end

  subgraph Application
    API[API PNMT-CI<br/>monolithe modulaire .NET]
    W1[Worker ingestion<br/>antivirus, empreintes, PDF/A]
    W2[Worker OCR<br/>OCRmyPDF / Tesseract]
    W3[Worker indexation]
    W4[Worker préservation<br/>intégrité, réplication]
    W5[Worker notifications]
  end

  subgraph Données
    PG[(PostgreSQL)]
    OS[(OpenSearch)]
    S3[(Stockage objet S3<br/>Ceph RGW, verrouillage WORM)]
    MQ[[RabbitMQ]]
    RD[(Redis cache)]
  end

  subgraph Site secondaire
    S3B[(Réplique S3)]
    PGB[(Sauvegardes PG)]
  end

  OBS[Observabilité<br/>OpenTelemetry, Prometheus, Grafana, Loki]

  P --> RP
  BO --> RP
  PART --> RP
  PRE -->|lots| RP
  RP --> API
  BO -. OIDC .-> KC
  P -. OIDC .-> KC
  API --> KC
  API --> PG
  API --> OS
  API --> S3
  API --> RD
  API --> MQ
  MQ --> W1 & W2 & W3 & W4 & W5
  W1 & W2 --> S3
  W3 --> OS
  W4 --> S3
  S3 -->|réplication| S3B
  PG -->|sauvegarde| PGB
  API & W1 & W2 & W3 & W4 -.-> OBS
```

---

## 3. Applications clientes

| Client | Public | Rôle | Stack cible |
|---|---|---|---|
| **Portail public** | Visiteurs, étudiants, chercheurs | Recherche, fiches, visionneuse, téléchargement selon droits, navigation par université et discipline, derniers travaux, permaliens, création de compte | Next.js (React) en **rendu serveur** pour le référencement (VALS-007), visionneuse PDF.js, responsive (QUA-001) |
| **Back-office** | Administrateurs, bibliothèques, validateurs, déposants, prestataires | Dépôt, catalogage, validation, numérisation, droits, référentiel, tableaux de bord, audit | React SPA (Vite, TypeScript), bibliothèque de composants accessible |
| **Accès partenaires** | Institutions, moissonneurs | API REST sécurisée (INT-001), export Dublin Core / CSV / XML (INT-002, INT-006) ; OAI-PMH (INT-003) en V1.x | Surface API dédiée, clés client OIDC |

**Pourquoi deux frontaux** : le portail public est exposé à un trafic anonyme important et doit être indexable par les moteurs de recherche (rendu serveur, cache) ; le back-office est une application métier authentifiée, riche en formulaires. Les séparer permet des règles de cache, de sécurité et de déploiement différentes. Le portail public constitue une frontière de confiance : s'il grossit (OAI-PMH, API partenaires, recherche sémantique V2), il fera l'objet d'une paire `PNMT-CI-Portail-Architecture.md` / guide dédiés.

Les déposants (étudiants, enseignants) utilisent le back-office avec un périmètre réduit à leurs propres dépôts : pas de troisième application.

---

## 4. Couche API

- **Point d'entrée** : reverse proxy (Nginx ou Traefik) avec WAF (ModSecurity / règles OWASP CRS), terminaison TLS 1.2+, limitation de débit par IP et par client, taille maximale d'upload par surface.
- **Surfaces** de l'API, avec politiques de sécurité distinctes :
  - `/api/public/v1` — lecture anonyme ou authentifiée (recherche, fiches, fichiers autorisés) ;
  - `/api/backoffice/v1` — opérations métier authentifiées ;
  - `/api/partners/v1` — accès machine-à-machine (client credentials) ;
  - `/oai` — OAI-PMH (V1.x).
- **Identité** : OpenID Connect (Keycloak) ; jetons d'accès courts (5 min) + refresh ; rôles et portée d'établissement portés en claims ; MFA obligatoire pour administrateurs, validateurs et responsables de bibliothèque.
- **Versioning** : par chemin (`/v1`), contrat OpenAPI de référence dans `docs/api-reference/openapi.yaml`, ruptures uniquement par nouvelle version majeure.
- **Format d'erreur** : `application/problem+json` avec codes d'erreur stables.
- **Fichiers** : jamais servis directement depuis le stockage public ; l'API contrôle les droits puis délivre une URL présignée de courte durée (ou un flux) avec filigrane optionnel pour les documents restreints.

---

## 5. Modules

Monolithe modulaire : chaque module possède son schéma PostgreSQL, expose une interface applicative et publie des événements. Aucun module ne lit les tables d'un autre.

### 5.1 Référentiel (`Organization`)
- **Responsabilités** : établissements publics/privés, hiérarchie (université → UFR/faculté/école/institut → département → filière), laboratoires, historique des changements organisationnels (ETB-008, Could), référentiel des disciplines et des diplômes.
- **Données** : `organization_unit` (arbre typé, dates de validité), `discipline` (référentiel hiérarchique), `degree`.
- **Événements** : `organization.unit-created.v1`, `organization.unit-updated.v1`.
- **Exigences** : ETB-001 à ETB-008, QUA-016.

### 5.2 Identités & habilitations (`Access`)
- **Responsabilités** : profils applicatifs liés aux comptes Keycloak, affectations de rôle **avec portée** (nationale, établissement, sous-unité), invitations nominatives pour l'accès restreint, comptes prestataires, historique des connexions et actions sensibles.
- **Données** : `user_profile`, `role_assignment(user, role, scope_unit)`, `guest_grant`, `provider_account`.
- **Événements** : `access.role-assigned.v1`, `access.role-revoked.v1`.
- **Exigences** : USR-001 à USR-010.

### 5.3 Catalogue documentaire (`Catalog`)
- **Responsabilités** : fiche documentaire (tronc commun Dublin Core + métadonnées propres au type), contributeurs (auteurs, directeurs, codirecteurs, jury), disciplines, mots-clés, identifiant unique, versions, annexes, détection de doublons (DOC-019), fiche descriptive, import en masse, historique des modifications.
- **Données** : `document`, `document_version`, `contributor`, `document_contributor`, `document_file`, `keyword`, `document_history`.
- **Événements** : `catalog.document-created.v1`, `catalog.document-updated.v1`, `catalog.version-added.v1`.
- **Exigences** : DOC-001 à DOC-020.

### 5.4 Circuit de validation (`Workflow`)
- **Responsabilités** : cycle de vie (§8.3), contrôle de complétude, soumission, validation à un ou plusieurs niveaux (paramétrable par établissement, VAL-011), rejet motivé, demande de correction, publication automatique, retrait, historique des décisions.
- **Données** : `workflow_instance`, `workflow_step`, `decision`.
- **Événements** : `workflow.document-submitted.v1`, `workflow.correction-requested.v1`, `workflow.document-validated.v1`, `workflow.document-rejected.v1`, `workflow.document-published.v1`, `workflow.document-withdrawn.v1`.
- **Exigences** : VAL-001 à VAL-012.

### 5.5 Numérisation (`Digitization`)
- **Responsabilités** : marchés / prestataires, lots à numériser, rattachement document physique ↔ fiche, réception des livrables, contrôle qualité automatique et par échantillonnage, signalement de pages manquantes ou illisibles, suivi de l'avancement et de l'activité (ADM-008).
- **Données** : `digitization_batch`, `batch_item`, `delivery`, `quality_check`, `quality_issue`.
- **Événements** : `digitization.batch-created.v1`, `digitization.delivery-received.v1`, `digitization.item-accepted.v1`, `digitization.item-rejected.v1`.
- **Exigences** : NUM-001 à NUM-015 (recentrées par C3, voir §11).

### 5.6 Fichiers & traitement (`Ingestion`)
- **Responsabilités** : réception de tout fichier (dépôt ou numérisation), quarantaine, antivirus, contrôle de format, empreinte SHA-256, conversion/validation PDF/A, OCR, extraction du texte, miniatures (NUM-014), stockage maître et diffusion.
- **Données** : `stored_file` (empreinte, format, taille, pages, emplacement), `processing_job`.
- **Événements** : `ingestion.file-received.v1`, `ingestion.file-rejected.v1`, `ingestion.ocr-completed.v1`, `ingestion.file-ready.v1`.
- **Exigences** : NUM-007/008/010/011/015, INT-005, INT-009, QUA-010.

### 5.7 Droits de diffusion (`Rights`)
- **Responsabilités** : distinction **conserver / consulter / télécharger**, niveau d'accès (public, authentifié, restreint établissement, restreint invités), embargo avec levée automatique, licences (CC BY, CC BY-NC-ND, tous droits réservés…), autorisations de diffusion signées (pièces justificatives), retrait temporaire ou définitif, décision d'accès unique utilisée par toutes les surfaces.
- **Données** : `access_policy`, `embargo`, `license`, `diffusion_authorization`.
- **Événements** : `rights.policy-changed.v1`, `rights.embargo-expired.v1`.
- **Exigences** : ACC-001 à ACC-010, QUA-014.

### 5.8 Recherche & consultation (`Discovery`)
- **Responsabilités** : index OpenSearch (métadonnées + texte intégral OCR), recherche multicritère et plein texte, facettes, tri, suggestions (SRC-011), documents similaires par proximité de métadonnées (SRC-012, Could), visionneuse, téléchargement contrôlé, permaliens, citations bibliographiques (VALS-006), plan de site pour les moteurs.
- **Données** : index OpenSearch (projection, reconstruisible) ; `access_log` des consultations sensibles (ACC-010).
- **Exigences** : SRC-001 à SRC-017, VALS-001 à VALS-008, INT-008.

### 5.9 Pilotage (`Reporting`)
- **Responsabilités** : tableaux de bord national et par établissement, indicateurs (documents par université, discipline, type, état ; numérisation), exports Excel/PDF, rapports périodiques (ADM-012), paramètres généraux.
- **Données** : vues matérialisées alimentées par les événements.
- **Exigences** : ADM-001 à ADM-012, ETB-007.

### 5.10 Préservation (`Preservation`)
- **Responsabilités** : copies maîtresses immuables, contrôle d'intégrité périodique (recalcul d'empreintes), détection de fichiers corrompus, réplication vers le site secondaire, métadonnées de préservation (PREMIS simplifié), journal des opérations d'archivage, veille sur les formats (ARC-008).
- **Données** : `preservation_event`, `fixity_check`.
- **Événements** : `preservation.integrity-failed.v1`, `preservation.replica-verified.v1`.
- **Exigences** : ARC-001 à ARC-010.

### 5.11 Notifications (`Notification`)
- **Responsabilités** : abonnements aux événements, gabarits, envoi email (V1), notifications dans la plateforme (Could), SMS (hors V1).
- **Exigences** : NOT-001 à NOT-006, VAL-009.

### 5.12 Audit (transverse)
Journal d'audit **append-only** des actions sensibles (connexion, changement de rôle, décision de validation, changement de droits, téléchargement restreint, retrait) : qui, quoi, quand, d'où, avant/après. Exigences USR-009, ADM-011, QUA-011.

---

## 6. Messagerie et traitements asynchrones

| Option | Pour | Contre |
|---|---|---|
| **RabbitMQ + Outbox transactionnel** (recommandé) | Files durables, accusés de réception, files de rejet (DLQ), priorités (dépôt natif prioritaire sur l'OCR de masse), scaling des workers par file | Un composant de plus à exploiter |
| File en base PostgreSQL | Pas de composant supplémentaire | Moins adapté à 15 M de traitements, pas de routage pub/sub, surcharge de la base principale |
| Kafka | Débit, rejeu | Surdimensionné, exploitation lourde |

**Principes**
- Toute écriture métier qui doit déclencher un traitement enregistre un message dans une table **Outbox** dans la même transaction ; un relais publie vers RabbitMQ (pas de perte, pas de publication fantôme).
- Consommateurs **idempotents** (clé `eventId`), reprise avec backoff, DLQ supervisée.
- Les traitements longs (OCR d'un document de 400 pages) sont découpés et suivis par `processing_job`.
- Le catalogue des événements (enveloppe commune, classification des données) sera défini dans `docs/events/catalogue-evenements.md`.

**Flux clé — publication d'un document**

```mermaid
sequenceDiagram
  participant V as Validateur
  participant API as API (Workflow)
  participant PG as PostgreSQL
  participant MQ as RabbitMQ
  participant IDX as Worker indexation
  participant OS as OpenSearch
  participant N as Worker notifications
  V->>API: valider(documentId)
  API->>PG: état = Validé, décision, Outbox(document-validated)
  API->>PG: si droits OK et pas d'embargo bloquant : état = Publié, Outbox(document-published)
  API-->>V: 200
  PG-->>MQ: relais Outbox
  MQ->>IDX: document-published
  IDX->>OS: indexer métadonnées + texte selon niveau d'accès
  MQ->>N: document-validated
  N-->>V: email au déposant
```

---

## 7. Couche données

| Composant | Usage | Remarques |
|---|---|---|
| **PostgreSQL 16+** | Données métier, workflow, droits, audit, Outbox | Un schéma par module ; réplication en streaming (primaire + secours) ; PITR (archivage WAL) |
| **OpenSearch 2.x** | Index de recherche (métadonnées + texte intégral), agrégations des facettes | Analyseur français (et anglais pour les résumés en anglais), 3 nœuds ; index **reconstruisible** depuis PostgreSQL + texte stocké ; plugin k-NN disponible pour la V2 |
| **Stockage objet S3 (Ceph RGW)** | Fichiers : quarantaine, maîtres, diffusion, annexes, justificatifs, texte OCR, miniatures | Buckets séparés ; maîtres en **verrouillage d'objet (WORM)** ; chiffrement côté serveur ; réplication vers le site secondaire (ARC-004, INT-010) |
| **Redis** | Cache (facettes, fiches publiques), limitation de débit, sessions du portail | Non persistant, perte acceptable |
| **RabbitMQ** | Files de traitements et événements | Cluster 3 nœuds, files quorum |

**Organisation du stockage**

| Bucket | Contenu | Rétention |
|---|---|---|
| `quarantine` | Fichiers reçus non contrôlés | Purge 30 j |
| `masters-staging` | Copies maîtresses avant validation | Jusqu'au scellement ou à la suppression du brouillon |
| `masters` | Copies maîtresses **scellées à la validation** (PDF/A-2b ; images TIFF 300 dpi des archives si livrées) | Permanente, WORM |
| `access` | PDF de diffusion optimisé et océrisé, miniatures | Régénérable |
| `supporting` | Autorisations de diffusion, justificatifs | Selon politique de conservation |
| `text` | Texte extrait (OCR ou natif) par version | Régénérable, sert à la V2 |

---

## 8. Modèle de données

### 8.1 Choix pour les 8 types documentaires

| Option | Pour | Contre |
|---|---|---|
| **Tronc commun relationnel + métadonnées spécifiques en JSONB validé par schéma JSON par type** (recommandé) | Un seul modèle pour la recherche, les droits, le workflow ; ajout d'un type sans migration lourde ; validation stricte par schéma versionné | Requêtes sur champs spécifiques moins naturelles (compensé par l'index de recherche) |
| Une table par type | Typage fort en base | 8 tables, duplication du workflow et des droits, chaque nouveau type = refonte |
| Tout en JSON | Flexibilité maximale | Perte d'intégrité sur les champs clés |

Tronc commun (aligné Dublin Core) : identifiant, type, titre, sous-titre, résumé(s) et langue, contributeurs avec rôle, établissement et unité, disciplines, mots-clés, date (année universitaire, date de soutenance ou de publication), langue, droits, licence.
Spécifique par type (exemples) : diplôme, spécialité, mention, note, jury (mémoires et thèses) ; revue, volume, numéro, pages, DOI (articles) ; éditeur, ISBN, édition (ouvrages) ; colloque, lieu, dates (actes) ; organisme d'accueil (rapports de stage) ; cote d'origine, état physique (archives).

### 8.2 Vue d'ensemble des entités

```mermaid
erDiagram
  ORGANIZATION_UNIT ||--o{ ORGANIZATION_UNIT : "parent de"
  ORGANIZATION_UNIT ||--o{ DOCUMENT : "rattache"
  DOCUMENT_TYPE ||--o{ DOCUMENT : "type"
  DOCUMENT ||--o{ DOCUMENT_VERSION : "versions"
  DOCUMENT_VERSION ||--o{ DOCUMENT_FILE : "fichiers"
  DOCUMENT_FILE }o--|| STORED_FILE : "référence"
  DOCUMENT ||--o{ DOCUMENT_CONTRIBUTOR : ""
  CONTRIBUTOR ||--o{ DOCUMENT_CONTRIBUTOR : "auteur, directeur, jury"
  DOCUMENT }o--o{ DISCIPLINE : "classé dans"
  DOCUMENT }o--o{ KEYWORD : "mots-clés"
  DOCUMENT ||--|| ACCESS_POLICY : "droits"
  ACCESS_POLICY ||--o| EMBARGO : ""
  ACCESS_POLICY }o--|| LICENSE : ""
  ACCESS_POLICY ||--o{ DIFFUSION_AUTHORIZATION : "justifiée par"
  ACCESS_POLICY ||--o{ GUEST_GRANT : "invités"
  DOCUMENT ||--o{ WORKFLOW_DECISION : "historique"
  DIGITIZATION_BATCH ||--o{ BATCH_ITEM : "contient"
  BATCH_ITEM }o--|| DOCUMENT : "numérise"
  BATCH_ITEM ||--o{ QUALITY_CHECK : ""
  STORED_FILE ||--o{ FIXITY_CHECK : "intégrité"
  USER_PROFILE ||--o{ ROLE_ASSIGNMENT : ""
  ROLE_ASSIGNMENT }o--o| ORGANIZATION_UNIT : "portée"
  USER_PROFILE ||--o{ AUDIT_ENTRY : "acteur"

  DOCUMENT {
    uuid id
    string pnmt_id "PNMT-AAAA-NNNNNN"
    string status
    string title
    text abstract
    jsonb specific_metadata
    int academic_year
    date defense_date
  }
  STORED_FILE {
    uuid id
    string sha256
    string format
    bigint size
    int page_count
    string bucket_key
  }
  ACCESS_POLICY {
    string view_level "public|authenticated|unit|guests|none"
    string download_level
    bool withdrawn
  }
```

Champs par type, doublons et données publiées : voir `PNMT-CI-Specifications-Fonctionnelles-Documents-Validation.md` (RG-051, RG-052, RG-055, RG-059, RG-060).

### 8.3 Cycle de vie d'un document

```mermaid
stateDiagram-v2
  [*] --> Brouillon
  Brouillon --> EnAttenteValidation : soumettre (complétude OK)
  EnAttenteValidation --> EnCorrection : demander correction
  EnCorrection --> EnAttenteValidation : resoumettre
  EnAttenteValidation --> Rejete : rejeter (motif)
  EnAttenteValidation --> EnAttenteValidation : niveau suivant (multi-niveaux)
  EnAttenteValidation --> Valide : valider (dernier niveau)
  Valide --> Publie : droits permettent (auto)
  Valide --> Valide : embargo en cours
  Publie --> Retire : retrait (motif)
  Retire --> Publie : remise en ligne
  Publie --> Archive : archivage / remplacement
  Rejete --> [*]
```

L'état **Rejeté** est ajouté aux 6 états du cahier (VAL-006 impose un rejet motivé distinct de la demande de correction). « Archivé / Retiré » est scindé : *Retiré* (dépublié, réversible) et *Archivé* (version remplacée ou conservation seule). Un document **validé sous embargo** reste conservé et décrit (fiche visible selon paramétrage) ; il passe à *Publié* à l'expiration de l'embargo.

---

## 9. Stack technique

| Couche | Choix | Alternatives écartées | Justification |
|---|---|---|---|
| Back-end | **.NET 10 (LTS), ASP.NET Core**, Clean Architecture par module | Java/Spring Boot ; Node.js/NestJS | Performance, typage, outillage mature, compétences ASI ; Java équivalent si l'équipe d'exploitation ivoirienne y est plus formée (à vérifier §17) |
| Accès données | EF Core + Npgsql, migrations versionnées | Dapper seul | Productivité, migrations ; Dapper pour les lectures lourdes si besoin |
| Messagerie | RabbitMQ + MassTransit (ou équivalent sous licence libre) | — | Voir §6 ; vérifier la licence de la version de MassTransit retenue (règle « dépendances sans licence contraignante ») |
| Portail public | **Next.js** (React, TypeScript), SSR | SPA pure | Référencement (VALS-007), premier affichage rapide sur réseaux mobiles |
| Back-office | **React + Vite + TypeScript**, TanStack Query, React Hook Form | Angular | Écosystème partagé avec le portail |
| Visionneuse | PDF.js | Visionneuse propriétaire | Libre, standard |
| Recherche | **OpenSearch** | Elasticsearch (licence), Solr, PostgreSQL FTS | Licence Apache 2.0, plein texte français, k-NN pour la V2 ; PostgreSQL FTS insuffisant à 15 M pages |
| OCR | **OCRmyPDF + Tesseract** (fra, eng) en V1 | ABBYY FineReader Engine ; modèle vision-langage auto-hébergé | Libre, produit du PDF/A avec couche texte positionnée, sur CPU. Moteur substituable par une approche **hybride OCR + IA** ou **entièrement IA** sans refonte (ADR-001, DAT §10.1) |
| Validation PDF/A | veraPDF | — | Référence libre |
| Antivirus | ClamAV | — | QUA-010 |
| Stockage objet | **Ceph RGW** (passerelle S3 de Ceph, déployée par Rook) ; poste de développement, tests d'intégration et recette transitoire D-1 : implémentation S3 légère avec Object Lock | MinIO (images introuvables et dépôts archivés, constat du 2026-12-24) ; système de fichiers partagé ; stockage S3 de l'hébergeur | Indépendance application/stockage (INT-010), Object Lock (WORM), réplication multisite, licence libre à confirmer à l'inventaire des licences (ADR-002, DAT §9.1) |
| Identité | **Keycloak** | Annuaire maison | OIDC, MFA, fédération SAML/OIDC ultérieure (USR-008) |
| Cache | Redis (ou Valkey) | — | Standard |
| Observabilité | OpenTelemetry, Prometheus, Grafana, Loki, Alertmanager | — | Stack libre standard |
| Conteneurs | Docker, Kubernetes (voir §14) | — | — |
| CI/CD | GitHub Actions, registre GitHub Container Registry (GHCR) | GitLab CI | Décision C8 |

**Communication** : synchrone HTTP/JSON entre clients et API ; asynchrone par RabbitMQ entre API et workers ; appels internes aux modules par interfaces en mémoire.

---

## 10. Cloisonnement par établissement

Ce n'est pas un multi-tenant au sens strict (catalogue et recherche sont nationaux), mais un **cloisonnement de gestion** :

- Chaque document, lot, compte d'administration est rattaché à une `organization_unit`.
- Une affectation de rôle porte une **portée** (nationale, établissement, unité) qui s'étend à ses descendants.
- Toute requête de gestion est filtrée par la portée de l'utilisateur ; la politique d'endpoint vérifie le rôle, le handler vérifie la portée sur la ressource chargée (détail dans `PNMT-CI-Securite.md`).
- Le paramétrage par établissement (niveaux de validation, métadonnées obligatoires supplémentaires, politique d'accès par défaut) permet d'intégrer un nouvel établissement **par configuration** (QUA-016).
- Les lectures publiques restent nationales et ne dépendent que des droits de diffusion.

---

## 11. Chaîne de numérisation et d'ingestion

La décision C3 transforme les exigences NUM : la plateforme ne pilote pas de scanners (NUM-003 devient « réceptionner les livrables issus des scanners du prestataire »), elle **organise, contrôle et intègre**.

```mermaid
flowchart TD
  A[Bibliothèque : crée le lot<br/>et les fiches minimales] --> B[Prestataire : enlève les documents,<br/>numérise selon cahier des charges]
  B --> C[Livraison : PDF ou TIFF + manifeste<br/>SHA-256 par fichier, via SFTP ou upload]
  C --> D[Quarantaine : antivirus, format,<br/>vérification du manifeste]
  D -->|KO| R[Rejet de la livraison / de l'item]
  D --> E[Contrôles automatiques : nombre de pages,<br/>résolution, pages blanches, lisibilité]
  E --> F[OCR OCRmyPDF → PDF/A + texte]
  F --> G[Contrôle qualité par échantillonnage<br/>par la bibliothèque]
  G -->|KO| R
  G --> H[Complétion des métadonnées<br/>→ circuit de validation]
  H --> I[Maître archivé WORM + réplication]
  I --> J[Publication selon droits]
  R --> B
```

**Capacité OCR** : à ≈ 3 s/page/cœur, 15 M pages ≈ 12 500 heures-cœur, soit ≈ 8 jours sur 64 cœurs dédiés en continu. Le rythme réel sera fixé par le débit des prestataires ; la file OCR de masse a une priorité inférieure aux dépôts natifs.

**Cahier des charges prestataires** (à produire, annexe contractuelle) : résolution (300 dpi min., 400 dpi pour documents dégradés), couleur/niveaux de gris, format des livrables, nommage, manifeste d'empreintes, taux d'erreur accepté, délais, confidentialité et retour des originaux.

---

## 12. Sécurité & conformité

| Domaine | Mesures |
|---|---|
| Transport | HTTPS partout (TLS 1.2+, HSTS), chiffrement des flux internes sensibles (QUA-009) |
| Identité | OIDC Keycloak, MFA pour rôles sensibles, politique de mot de passe, réinitialisation sécurisée (USR-010), verrouillage après échecs |
| Autorisation | RBAC avec portée + attributs de ressource (niveau d'accès, embargo, invités) ; décision d'accès centralisée dans le module `Rights` |
| Fichiers | Quarantaine, antivirus, contrôle de type réel, URLs présignées courtes, filigrane pour l'accès restreint |
| Données au repos | Chiffrement des volumes et du stockage objet ; secrets dans un coffre (Vault ou secrets Kubernetes chiffrés) |
| Intégrité | Empreintes SHA-256 à l'ingestion, contrôle périodique, WORM sur les maîtres (ARC-002, ARC-007) |
| Audit | Journal append-only, conservation 1 an en ligne + archivage (à valider) |
| Application | OWASP ASVS niveau 2, tests de sécurité en CI (SAST, analyse des dépendances), test d'intrusion avant mise en production |
| Protection des données | Loi ivoirienne n° 2013-450 : déclaration/autorisation auprès de l'ARTCI, information des auteurs, consentement à la diffusion nominative, droits d'accès et de rectification, minimisation (notes et mentions non publiées par défaut — à valider), hébergement national (C6). Une AIPD est recommandée |
| Propriété intellectuelle | Autorisation de diffusion de l'auteur enregistrée et justifiée avant toute publication ; licence explicite par document ; pour les archives historiques sans autorisation : diffusion restreinte par défaut (à arbitrer juridiquement) |

> Les références réglementaires sont à faire confirmer par un juriste ivoirien et par le commanditaire.

---

## 13. Rôles & permissions

Synthèse ; la matrice détaillée et les politiques `POL-xxx` seront dans `PNMT-CI-Securite.md`.

| Rôle | Portée | Principales permissions |
|---|---|---|
| Administrateur national | Nationale | Référentiel, paramètres, rôles de tout niveau, tableaux de bord nationaux, audit global |
| Administrateur d'établissement | Établissement | Unités de son établissement, comptes et rôles locaux, paramétrage local |
| Responsable de bibliothèque | Établissement | Catalogage, lots de numérisation, contrôle qualité, droits de diffusion, retraits |
| Responsable de validation | Établissement / unité | Valider, rejeter, demander correction |
| Prestataire de numérisation | Ses lots | Consulter ses lots, livrer, voir les rejets |
| Directeur de mémoire / thèse | Ses encadrements | Consulter les dépôts encadrés, émettre un avis (si niveau de validation activé) |
| Déposant (étudiant, enseignant-chercheur) | Ses dépôts | Déposer, compléter, corriger, suivre |
| Utilisateur authentifié (étudiant, chercheur) | — | Consulter et télécharger selon droits |
| Invité désigné | Documents ciblés | Accès restreint nominatif, temporaire |
| Visiteur anonyme | — | Recherche, fiches publiques, documents publics |

---

## 14. Infrastructure & déploiement

### 14.1 Cible

Hébergement souverain en Côte d'Ivoire (datacenter national ou opérateur local qualifié — **à désigner**), deux sites :

| Site | Rôle |
|---|---|
| Site principal | Production complète |
| Site secondaire (distant) | Réplique du stockage objet, sauvegardes PostgreSQL et OpenSearch (snapshots), capacité de redémarrage dégradé (ARC-004) |

Environnements : développement (local Docker Compose), intégration, recette, préproduction, production.

### 14.2 Orchestration — décision

| Option | Pour | Contre |
|---|---|---|
| **Kubernetes (RKE2 ou offre managée de l'hébergeur)** (recommandé si une équipe d'exploitation formée existe) | Scaling horizontal des workers OCR (QUA-005), déploiements sans interruption, auto-réparation | Compétences d'exploitation nécessaires |
| VMs + Docker Compose | Simple | Scaling et haute disponibilité manuels, 99,5 % difficile à tenir |

### 14.3 Dimensionnement indicatif (production, site principal)

| Bloc | Indicatif |
|---|---|
| API + portail | 3 à 6 réplicas, 2 vCPU / 4 Go chacun |
| Workers OCR | 8 à 16 nœuds × 8 vCPU pendant la campagne de numérisation, réduits ensuite |
| PostgreSQL | Primaire + réplique, 8 vCPU / 32 Go, 1 To SSD |
| OpenSearch | 3 nœuds, 8 vCPU / 32 Go, ≈ 2 To SSD au total |
| Stockage objet | ≈ 50 To utiles à 5 ans sur chaque site (maîtres + diffusion + texte + marge) |
| RabbitMQ, Redis, Keycloak | 3 nœuds chacun (petits gabarits) |

### 14.4 Livraison

GitHub Actions : build, tests (unitaires, architecture, intégration avec conteneurs, contrats), analyse de sécurité, images signées, déploiement par environnement (manifestes Helm ou Kustomize), migrations de base automatisées et réversibles, smoke tests post-déploiement. Sauvegarde/restauration **testée** à chaque trimestre (QUA-012, REC-012).

---

## 15. Observabilité & niveaux de service

- **Traces, métriques, logs** : OpenTelemetry → Prometheus / Grafana / Loki ; identifiant de corrélation de bout en bout (API → événements → workers).
- **Indicateurs techniques** : latence p95 de la recherche, taux d'erreur, profondeur des files, durée OCR par page, taux de rejet des livraisons, échecs d'intégrité, état de la réplication, âge de la dernière sauvegarde réussie.
- **Alertes** : indisponibilité, p95 recherche > 2 s, DLQ non vide, échec d'intégrité (critique), sauvegarde manquée, certificat proche de l'expiration.
- **SLA cible** : 99,5 % mensuel, maintenance planifiée annoncée 72 h à l'avance hors heures de forte consultation.

---

## 16. Préparation de la V2 (similitudes, IA)

Décision C5 : rien n'est développé en V1, mais rien ne devra être refait.

| Préparé en V1 | Servira à |
|---|---|
| Texte intégral extrait et stocké par version (`text`) | Empreintes de similitude, embeddings, résumés |
| File de traitements générique et workers | Ajout de traitements « similitude » et « IA » sans changer l'architecture |
| OpenSearch avec plugin k-NN disponible | Recherche sémantique |
| Métadonnées structurées et référentiel des disciplines | Entraînement / évaluation de la classification automatique |
| Journal d'audit et décisions humaines | Traçabilité exigée pour un système d'IA |

**Avant la conception de la V2** : évaluer le niveau de risque **AI Act** de chaque fonction (un outil de détection de fraude académique peut relever du haut risque — annexe III, point 3 ; l'assistant conversationnel relève des obligations de transparence), chiffrer les obligations associées, choisir entre modèles hébergés localement (souveraineté, GPU) et API externes (transfert de données à valider avec l'ARTCI), et garantir qu'un taux de similitude n'est jamais présenté comme une preuve (analyse humaine obligatoire).

---

## 17. Questions ouvertes & recommandations

### 17.1 Questions ouvertes

| # | Question | Impact | Hypothèse retenue en attendant |
|---|---|---|---|
| Q1 | Porteur institutionnel et modèle PPP | Hébergeur, propriété des données, exploitation | Porteur public (ministère de l'Enseignement supérieur), exploitation par une équipe nationale |
| Q2 | Datacenter cible et site secondaire | Dimensionnement, réseau, coûts | Deux sites distincts en Côte d'Ivoire |
| Q3 | Équipe d'exploitation et compétences (.NET ou Java, Kubernetes) | Choix de stack et d'orchestration | .NET + Kubernetes, avec transfert de compétences |
| Q4 | Données personnelles publiées (noms, notes, mentions, jury) | Modèle de diffusion, AIPD | Noms publiés avec consentement ; notes et mentions non publiées |
| Q5 | Statut juridique des archives historiques sans autorisation de l'auteur | Volume réellement diffusable | Conservation + fiche publique, texte en accès restreint |
| Q6 | Volumétrie réelle par établissement | Coûts stockage et OCR | Hypothèse moyenne §1.3 |
| Q7 | Annuaires existants dans les universités | Calendrier de la fédération SSO | Comptes locaux Keycloak en V1 |
| Q8 | Délai et budget | Découpage en itérations | À fixer au planning |

### 17.2 Recommandations prioritaires

1. **Lancer un pilote de numérisation** sur 2 ou 3 établissements et ≈ 500 documents représentatifs : il validera le cahier des charges prestataire, la qualité d'extraction (Tesseract, ABBYY, modèles OCR spécialisés, VLM ≈ 27B — critères de l'ADR-001) et la volumétrie réelle avant le marché national.
2. **Faire valider le cadre juridique** (ARTCI, droits d'auteur, archives historiques) en parallèle de la phase 2 : c'est le principal risque sur le volume diffusable.
3. **Produire le cahier des charges des prestataires** de numérisation tôt : il conditionne le format d'échange avec la plateforme.
4. **Commencer par le cœur dépôt → validation → recherche → consultation**, puis la chaîne de numérisation, puis le pilotage et la valorisation.
5. **Passer ACC-005 (embargo) en Must** et renommer les scénarios ACC-TEST en `REC-xxx`.
6. Évaluer l'option **produit standard** (DSpace) en contrepoint si le budget est très contraint.
