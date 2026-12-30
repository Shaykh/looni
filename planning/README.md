# PNMT-CI — Planning par itérations

> Version 0.3 · 2026-12-30 · Statut : **découpage validé ; itérations 00 et 01 closes avec réserves ; itération 02 à planifier**

## 1. Rôle du dossier

- `planning/` **pilote** le travail : découpage, plans d'itération, statut.
- `realisation/` **contient** le travail : code, tests, infrastructure, déploiement, notes de réalisation, revues, cahiers de recette.
- Les documents de la racine et les contrats de `docs/` **font foi** ; un plan d'itération les cite, il ne les remplace pas.

Un plan `iteration-NN-<sujet>.md` est rédigé **juste avant** la réalisation de l'itération, pour bénéficier des leçons de la précédente.

## 2. Canevas d'une itération

```markdown
# Iteration NN - <Sujet>

**Goal:** <une phrase>
**Architecture:** <insertion dans l'architecture>
**Tech Stack:** <technos mobilisées>
**Reference executable:** `realisation/` ; contrats : <fichiers de docs/ et de la racine concernés>

## Analyse de l'iteration <NN-1>
## Objectif
## Perimetre            (inclus / exclus ; ### Choix de cadrage : D1..Dn)
## Livrables            | Livrable | Chemin cible | Resultat attendu |
## Taches principales   (### Task 1: Initialiser la trace de realisation de l'iteration NN ; Task 2: Rediger le cahier de recette ; ... ; derniere : Jouer la campagne de recette)
## Dependances
## Criteres d'acceptation
## Tests et validations (commandes exactes + validation documentaire)
## Risques              | Risque | Impact | Mitigation |
## Decision de sortie
## Execution proposee   (points d'arret apres les groupes de taches)
```

Chaque tâche liste ses fichiers (Create / Modify / Test), ses étapes cochables et une étape « Vérifier » avec la commande et le résultat attendus.

## 3. Règles de planification

1. Une itération produit un **incrément vérifiable** (démontrable, testé, déployable sur l'environnement de recette).
2. Les **contrats de référence** (OpenAPI, catalogue d'événements, sécurité, spécifications) sont mis à jour **avant** l'implémentation si une divergence apparaît.
3. Les **dépendances bloquantes** sont explicites et levées avant le démarrage.
4. Les **critères d'acceptation** sont testables et reliés aux US (`US-xxx`) et aux scénarios de recette (`REC-xxx`).
5. **Sécurité, observabilité, CI/CD et qualité** sont intégrées progressivement : chaque itération ajoute ses politiques, ses tests de droits, ses métriques et ses étapes de pipeline.
6. Une itération n'est **terminée** que si ses validations sont exécutées (CI verte, recette jouée) ou ses écarts documentés et acceptés.
7. Toute itération livrant des US comporte un **cahier de recette** rédigé avant l'implémentation et une **campagne** jouée en fin d'itération.
8. Réalisation : Opus orchestre, sous-agent `implementeur` (Sonnet) exécute, sous-agent `relecteur` (Opus, contexte vierge) revoit (deux tours au maximum) : par groupe de tâches en itération 01, en fin d'itération et avant la recette à partir de l'itération 02 (décision du 2026-12-28).

## 4. Découpage

Taille indicative : S ≈ 2 semaines, M ≈ 3 semaines, L ≈ 4 semaines pour une équipe de 3 à 4 développeurs (hypothèse à recaler après l'itération 01).

| NN | Sujet | Objectif | US / exigences | Dépendances | Taille | Statut |
|---|---|---|---|---|---|---|
| 00 | **Socle technique** | Arborescence `realisation/`, solution .NET compilable avec les 12 modules vides et les building blocks (SharedKernel, Outbox Wolverine, OpenTelemetry, problem+json), monorepo web (portail + back-office + client généré), infra locale Docker Compose, harnais de tests (architecture, intégration Testcontainers, couverture du contrat), CI GitHub Actions minimale, sous-agents, onboarding | — (socle) | Phase 3 validée ; dépôt GitHub créé | M | **Close avec réserves** (2026-12-24, validation de l'utilisateur) : validations Docker locales D8 reportées |
| 01 | **Référentiel et identité** | Arbre organisationnel, disciplines, Keycloak (realm, MFA conditionnelle), comptes, rôles avec portée, inscription, affiliations, registre des politiques et garde de portée, journal d'audit (écriture), écrans back-office correspondants ; environnement de recette | US-001 à US-014, US-016 ; US-015 (confirmation manuelle) ; POL-001 à 008, POL-034 ; REC-001 | 00 ; environnement de recette (D-1) | L | **Close avec réserves** (2026-12-30, décision de l'utilisateur) : 14 cas de recette manuels reportés (`iteration-01-referentiel-identite.md`) |
| 02 | **Dépôt, catalogage et ingestion** | Assistant de dépôt (8 types, schémas JSON), fichiers et annexes, chaîne d'ingestion (quarantaine, ClamAV, empreintes, OCRmyPDF/Tesseract, PDF/A, veraPDF, miniatures) avec format d'extraction normalisé (ADR-001), complétude, doublons, historique, politique de diffusion par défaut | US-020 à US-027, US-036, US-040, US-041 ; REC-002 | 01 | L | À planifier |
| 03 | **Circuit de validation et droits de diffusion** | Workflow (soumission, avis encadrant, multi-niveaux, correction, rejet), décision d'accès, politiques de diffusion, autorisations, licences, embargo et levée automatique, invitations, scellement des maîtres, notifications courriel du circuit | US-028 à US-035, US-037, US-045 à US-050, US-101, US-102 ; REC-007 | 02 | L | À planifier |
| 04 | **Recherche et portail public** | Indexation OpenSearch (métadonnées + texte, filtres d'accès), recherche, facettes, fiche, visionneuse, téléchargement (filigrane), indications d'accès, navigation, citation, partage, référencement, derniers travaux, statistiques publiques, retrait et remise en ligne ; option « rester connecté » du portail (30 jours, sans effet sur le back-office ; reportée de l'itération 01) | US-051, US-052, US-075 à US-084, US-086 à US-088, US-090, US-092, US-093 ; REC-004 à REC-006, REC-008, REC-009 | 03 | L | À planifier |
| 05 | **Numérisation** | Lots, items, comptes prestataires, livraisons SFTP / upload avec manifeste, contrôles automatiques, contrôle qualité, complétion et circuit, suivi d'avancement, correction OCR, clôture | US-060 à US-069 ; REC-003 | 02, 03 (04 pour la vérification de bout en bout) | M | À planifier |
| 06 | **Pilotage, audit et administration** | Tableaux de bord national et établissement, exports Excel/PDF, export des métadonnées, consultation du journal d'audit, paramètres généraux, matrice complète des notifications, revue périodique des habilitations | US-015 (finalisation), US-095 à US-100 ; REC-011 | 03, 05 (indicateurs de numérisation) | M | À planifier |
| 07 | **Préservation et continuité** | Contrôles d'intégrité planifiés et à la demande, alertes, réplication vers le site secondaire (réplication multisite Ceph RGW, ADR-002 ; instance Ceph de test si l'infrastructure cible n'est pas prête), sauvegardes, procédure et test de restauration, état de préservation, retraitement du texte, rapport des formats | US-105 à US-109 ; REC-010, REC-012 | 03 ; site secondaire disponible (D-2) | M | À planifier |
| 08 | **Interopérabilité et compléments** | Nouvelles versions, import en masse, API partenaires, fonctions Could (suggestions, similaires, plus consultés, centre de notifications, rapports périodiques, SSO universités selon annuaires) | US-038, US-039, US-091, US-078, US-085, US-089, US-103, US-104, US-017 | 04, 06 | M | À planifier |
| 09 | **Durcissement et déploiement cible** | Déploiement Kubernetes (Helm) en préproduction sur l'infrastructure cible, Ceph RGW (Rook) et test WORM des buckets `masters`/`masters-tiff`, procédures d'exploitation et de restauration Ceph testées (ADR-002, risque R12), tests de charge (QUA-003/004), test d'intrusion, audit d'accessibilité RGAA, alertes et tableaux de bord d'exploitation, runbooks, AIPD et formalités ARTCI finalisées | QUA-001 à QUA-016 ; NFR | 01 à 08 ; infrastructure cible (D-2) | M | À planifier |
| 10 | **Pilote et mise en production V1** | Mise en production, intégration de 2 à 3 établissements pilotes (référentiel, comptes, imports, premiers lots), recette globale V1 (REC-001 à REC-012), formation, support renforcé | Critères globaux (spécifications chapeau §8.3) | 09 ; établissements pilotes engagés | M | À planifier |

**Hors V1** : détection de similitudes et fonctions d'IA (V2, décision C5) ; extraction hybride OCR + IA activable après le pilote si les critères de l'ADR-001 sont atteints ; OAI-PMH et DOI/Handle (V1.x).

```mermaid
flowchart LR
  I00[00 Socle] --> I01[01 Référentiel & identité]
  I01 --> I02[02 Dépôt & ingestion]
  I02 --> I03[03 Validation & droits]
  I03 --> I04[04 Recherche & portail]
  I02 --> I05[05 Numérisation]
  I03 --> I05
  I03 --> I06[06 Pilotage & audit]
  I05 --> I06
  I03 --> I07[07 Préservation]
  I04 --> I08[08 Interop & compléments]
  I06 --> I08
  I04 & I05 & I06 & I07 & I08 --> I09[09 Durcissement]
  I09 --> I10[10 Pilote & MEP]
```

Les itérations 04 et 05 peuvent être menées en parallèle par deux binômes après l'itération 03.

## 5. Dépendances externes et décisions de planning

| # | Dépendance / décision | Nécessaire pour | Proposition |
|---|---|---|---|
| D-1 | Environnement de **recette** avant l'infrastructure cible — **ouvert** : machine à désigner (2026-12-30) | 01 à 08 | Une VM (Docker Compose) hébergée par ASI ou le commanditaire, **données fictives uniquement**, stockage S3 léger de développement (ADR-002) ; bascule vers Kubernetes et Ceph RGW à l'itération 09 |
| D-2 | **Infrastructure cible** (datacenter national, site secondaire) — question Q2 | 07, 09, 10 | Désignation de l'hébergeur avant la fin de l'itération 04 |
| D-3 | **Pilote de numérisation** (≈ 500 documents, référentiel de qualité OCR, ADR-001) | Calibrage de 05, décision hybride | Lancé en parallèle dès la fin de l'itération 02 (chaîne d'ingestion disponible) |
| D-4 | **Validation MOA** des hypothèses des spécifications (champs par type, autorisation de diffusion, affiliation, seuils qualité) | 02, 03, 05 | Atelier avec les bibliothèques pilotes avant le démarrage de l'itération 02 |
| D-5 | **Cadre juridique** (ARTCI, droits d'auteur, archives historiques) | 03 (RG-097), 10 | Avis juridique avant la fin de l'itération 03 |
| D-6 | Cahier des charges des **prestataires** de numérisation | 05 | Rédigé pendant les itérations 02-03, aligné sur RG-160 à RG-176 |
| D-7 | **Accord du client** sur l'usage de l'IA dans la réalisation (charte IA ASI) | 00 | **Levé (2026-12-25)** : accord acquis, déclaré par l'utilisateur |

## 6. Références de cadrage

- `cahier_besoins.txt` (v0.1)
- `PNMT-CI-Architecture.md` — architecture générale (décisions C1 à C8)
- `PNMT-CI-Architecture-Technique.md` — DAT (ADR-001 extraction de texte)
- `PNMT-CI-Guide-Conception-Technique.md` — conventions
- `PNMT-CI-Securite.md` — rôles, POL-001 à POL-071
- `PNMT-CI-Specifications-Fonctionnelles.md` + 5 fichiers par domaine — RG, US, stratégie de recette
- `docs/api-reference/openapi.yaml` (v0.3), `docs/events/catalogue-evenements.md` (v0.5), `docs/keycloak/realm-pnmt-dev.json`

## 7. Statut

| Date | Événement |
|---|---|
| 2026-12-24 | Phases 0 à 3 validées (cadrage, architecture, documentation technique, spécifications fonctionnelles) |
| 2026-12-24 | Découpage en itérations validé (Gate 4) ; commit `f1df48a` |
| 2026-12-24 | Plan de l'itération 00 rédigé et validé ; réalisation en 4 groupes (commits `f61312c`, `ab152c0`, `4e18e27`, groupe 4 à commiter) |
| 2026-12-24 | Décisions en cours d'itération : CI GitHub Actions (remplace GitLab), ADR-002 stockage objet Ceph RGW, D8 validations Docker différées (WSL occupé) |
| 2026-12-24 | Itération 00 **terminée avec réserves** : validations Docker à rejouer (voir `realisation/docs/implementation-notes/iteration-00.md`) |
| 2026-12-24 | CI verte sur la PR (tests d'intégration sur RustFS, ADR-002 tranché) ; itération 00 **close avec réserves** par l'utilisateur : validations locales D8 reportées (WSL occupé), D-7 ouvert |
| 2026-12-24 | Plan de l'itération 01 rédigé (`iteration-01-referentiel-identite.md`), **à valider** ; US-017 (fédération SSO) reste en 08, comme déjà prévu au découpage |
| 2026-12-25 | Itération 01 **démarrée** à la demande de l'utilisateur (plan validé) |
| 2026-12-25 | Décisions : `main` branche par défaut ; recette provisoire D-1 sur le poste actuel ; **D-7 levé** (accord du client sur l'usage de l'IA acquis, déclaré par l'utilisateur) |
| 2026-12-30 | Itération 01 : groupes 1 à 5 commités, CI verte ; environnement de recette et jeu de démonstration réalisés ; Mailpit remplace MailHog (décision de l'utilisateur) ; campagne de recette à jouer |
| 2026-12-30 | Itération 01 **close avec réserves** par l'utilisateur : CI verte (`d5f9aaf`), 64 cas automatiques OK, 14 cas manuels non joués ; la recette ne se fera pas sur le poste actuel (machine à désigner, D-1) ; retours de recette traités dans une branche spécifique ; l'itération 02 peut démarrer |
