# PNMT-CI — Plateforme Nationale des Mémoires et Thèses de Côte d'Ivoire

> Statut : **spécifications fonctionnelles (phase 3)** · Source : `cahier_besoins.txt` (v0.1) · Dernière mise à jour : 2026-12-24

## Présentation

PNMT-CI est la plateforme nationale qui collecte, numérise, indexe, archive, diffuse et valorise les travaux académiques des établissements d'enseignement supérieur publics et privés de Côte d'Ivoire. Elle constitue progressivement un patrimoine documentaire universitaire national.

## Objectifs

| Réf. | Objectif |
|---|---|
| OBJ-01 | Constituer une bibliothèque numérique nationale des mémoires et thèses |
| OBJ-02 | Préserver durablement le patrimoine scientifique universitaire ivoirien |
| OBJ-03 | Faciliter l'accès aux travaux académiques |
| OBJ-04 | Favoriser la diffusion des connaissances et de la recherche |
| OBJ-05 | Réduire les risques de plagiat et de duplication des travaux |
| OBJ-06 | Faciliter la coopération documentaire entre universités |
| OBJ-07 | Fournir des indicateurs sur la production scientifique nationale |
| OBJ-08 | Améliorer la visibilité internationale de la recherche ivoirienne |

## Périmètre V1

**Gouvernance** : plateforme nationale unique et centralisée, administrée au niveau national, avec une délégation à chaque établissement.

**Types de documents (tous dès la V1)** : mémoires de Licence et de Master, thèses de Doctorat, archives historiques, rapports de stage et travaux de fin d'études, articles et publications, ouvrages universitaires, actes de colloque et communications. Le modèle de métadonnées est générique : un tronc commun Dublin Core, complété par des métadonnées propres à chaque type.

**Modules**
- Référentiel des établissements (universités, UFR, départements, filières, laboratoires)
- Utilisateurs et habilitations (rôles, droits par établissement et par fonctionnalité)
- Gestion documentaire : dépôt, catalogage, circuit de validation, versions
- Numérisation **confiée à des prestataires externes** : réception des lots, contrôle qualité, OCR, suivi de l'avancement
- Recherche multicritère et plein texte, consultation et téléchargement selon les droits
- Droits de diffusion : public, authentifié, restreint à un établissement ou à des invités, embargo
- Portail public de valorisation : navigation par université et par discipline, référencement
- Pilotage : tableaux de bord national et par établissement, journaux d'audit
- Archivage et préservation : empreintes, sauvegarde sur un second site, principes OAIS

**Accès** : gratuit en V1, sur trois niveaux. Les fiches sont publiques. La consultation demande un compte gratuit. Le téléchargement dépend des droits du document, et l'accès peut être restreint à l'établissement ou à des invités désignés. Pas de paiement en V1.

**Reporté en V2** (socle préparé en V1) : moteur de détection des similitudes sur le corpus national, fonctions d'IA (résumés, extraction de métadonnées, classification, recherche sémantique, assistant conversationnel). Une évaluation du niveau de risque AI Act est prévue avant leur conception.

**Hors périmètre** : rédaction en ligne, inscriptions, notes et résultats, gestion des soutenances, vente des documents, remplacement des SIGB existants (HPE-001 à HPE-006).

## Familles d'utilisateurs

| Famille | Profils |
|---|---|
| Administration | Administrateur national, administrateur d'établissement |
| Documentation | Responsable de bibliothèque, responsable de validation documentaire |
| Numérisation | Prestataire de numérisation (compte externe) |
| Académique | Enseignant-chercheur, directeur de mémoire ou de thèse, étudiant, chercheur |
| Public | Visiteur anonyme (portail public) |

## Hypothèses de dimensionnement

Environ 60 établissements, 150 000 documents d'archives à numériser (environ 15 M pages, environ 30 To de copies maîtresses), 20 000 dépôts par an, 2 000 utilisateurs simultanés, recherche p95 < 2 s, disponibilité de 99,5 % hors maintenance.

## Orientations techniques (validées en phase 1, détaillées dans le DAT)

- Hébergement **souverain en Côte d'Ivoire**, sauvegarde sur un second site distinct
- Stack open source : .NET (back-end), React (web), PostgreSQL, OpenSearch, stockage objet compatible S3, OCRmyPDF/Tesseract
- Identité : Keycloak central, MFA pour les rôles d'administration et de validation, fédération SSO avec les universités ultérieurement
- Conventions : documents en français, code en anglais sans accent, dépôt GitHub et CI GitHub Actions, commits `Iteration NN : <sujet> (taches x a y)`

## Documents du projet

| Document | Phase | Statut |
|---|---|---|
| `cahier_besoins.txt` | Entrée | v0.1 |
| `PNMT-CI-Architecture.md` | 1 | v0.1 — validé (Gate 1) |
| `PNMT-CI-Architecture-Technique.md`, `PNMT-CI-Guide-Conception-Technique.md`, `PNMT-CI-Securite.md`, `docs/`, `CLAUDE.md` | 2 | v0.2 — validé (Gate 2), mis à jour en phase 3 |
| `PNMT-CI-Specifications-Fonctionnelles.md` (chapeau) + 5 fichiers par domaine | 3 | v0.1 — à valider |
| `planning/` | 4 | Découpage v0.1 — à valider |
| `realisation/` | 5 | À produire |
