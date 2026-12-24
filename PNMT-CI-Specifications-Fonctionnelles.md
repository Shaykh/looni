# PNMT-CI — Spécifications fonctionnelles (document chapeau)

> Version 0.1 · 2026-12-24 · Statut : **à valider (Gate 3)**
> Décrit **ce que fait** le système, de façon testable. Sources : `cahier_besoins.txt` v0.1, décisions de cadrage (`PNMT-CI-Architecture.md` §1.4), `PNMT-CI-Securite.md` (rôles, `POL-xxx`), contrats `docs/`.

## Table des matières

1. [Organisation des spécifications](#1-organisation-des-spécifications)
2. [Personas et rôles](#2-personas-et-rôles)
3. [Périmètre par module](#3-périmètre-par-module)
4. [Parcours principaux](#4-parcours-principaux)
5. [Cycles de vie](#5-cycles-de-vie)
6. [Exigences non fonctionnelles](#6-exigences-non-fonctionnelles)
7. [Écrans](#7-écrans)
8. [Stratégie de recette](#8-stratégie-de-recette)
9. [Traçabilité cahier des besoins → user stories](#9-traçabilité-cahier-des-besoins--user-stories)
10. [Glossaire métier](#10-glossaire-métier)

---

## 1. Organisation des spécifications

| Fichier | Domaine | Règles | User stories |
|---|---|---|---|
| `PNMT-CI-Specifications-Fonctionnelles-Referentiel-Habilitations.md` | Établissements, comptes, rôles, affiliations | RG-001 à RG-049 | US-001 à US-019 |
| `PNMT-CI-Specifications-Fonctionnelles-Documents-Validation.md` | Dépôt, catalogage, circuit de validation, droits de diffusion | RG-050 à RG-149 | US-020 à US-059 |
| `PNMT-CI-Specifications-Fonctionnelles-Numerisation.md` | Lots, livraisons prestataires, contrôle qualité, texte OCR | RG-150 à RG-189 | US-060 à US-074 |
| `PNMT-CI-Specifications-Fonctionnelles-Consultation-Valorisation.md` | Recherche, consultation, portail public, partenaires | RG-190 à RG-239 | US-075 à US-094 |
| `PNMT-CI-Specifications-Fonctionnelles-Pilotage-Preservation.md` | Tableaux de bord, exports, audit, notifications, préservation | RG-240 à RG-289 | US-095 à US-119 |

**Format d'une user story** : identifiant, priorité MoSCoW (reprise du cahier, ajustée au cadrage), exigences du cahier couvertes, règles `RG`, politique `POL`, contrats (`operationId`, événements), critères d'acceptation « Étant donné / Quand / Alors ».

**Ajustements de priorité par rapport au cahier** (décisions de cadrage) :

| Exigence | Cahier | Retenu | Raison |
|---|---|---|---|
| ACC-005 Embargo | Should | **Must** | Protection des thèses (brevet, publication en cours) — recommandation validée au Gate 0 |
| NUM-003 Numériser à partir de scanners | Must | **Must, reformulée** | Numérisation par prestataires (C3) : la plateforme reçoit les livraisons, elle ne pilote pas de scanners |
| PLA-001 à PLA-008 Similitudes | Should/Could | **V2** | Décision C5 (socle préparé : texte extrait, ADR-001) |
| Fonctions d'IA (cadrage) | — | **V2** | Décision C5 |
| NOT-007 SMS | Could | **Won't (V1)** | Hors périmètre V1 |
| USR-008 SSO universités | Could | **Could** (Keycloak prêt) | Annuaires à recenser (Q7) |
| ACC-TEST-001 à 012 | — | Renommés **REC-001 à REC-012** | Éviter la collision avec le préfixe ACC |

## 2. Personas et rôles

En cohérence avec `PNMT-CI-Securite.md` §2.

| Persona | Rôles | Objectifs | Contexte d'usage |
|---|---|---|---|
| **Awa**, administratrice nationale (ministère / agence) | `national-admin` | Piloter la plateforme, intégrer les établissements, suivre les indicateurs nationaux | Poste fixe, MFA |
| **Koffi**, administrateur d'établissement | `institution-admin` | Structurer son université, gérer comptes et affiliations, suivre ses indicateurs | Poste fixe, MFA |
| **Mariam**, responsable de bibliothèque universitaire | `library-manager` | Cataloguer, organiser la numérisation, contrôler la qualité, définir la diffusion | Poste fixe, gros volumes, MFA |
| **Yao**, responsable de validation documentaire | `validator` | Traiter rapidement la file de validation | Poste fixe ou tablette, MFA |
| **Société NumériScan**, prestataire | `digitization-provider` | Livrer les lots, corriger les rejets | Connexion SFTP + back-office, MFA |
| **Pr Bamba**, directeur de thèse | `supervisor` (+ `reader`, `depositor`) | Donner son avis sur les dépôts de ses doctorants | Mobile ou poste |
| **Fatou**, étudiante en Master | `reader`, `depositor` | Déposer son mémoire, consulter des travaux | **Smartphone**, connexion mobile variable |
| **Dr Kouamé**, chercheur | `reader` | Trouver et télécharger des travaux de sa discipline | Poste ou mobile |
| **Visiteur** (grand public, chercheur étranger, moteur de recherche) | aucun | Découvrir les travaux publics | Anonyme |

## 3. Périmètre par module

| Module | Inclus V1 | Exclus V1 |
|---|---|---|
| Référentiel | Établissements publics/privés, UFR/facultés/écoles/instituts, départements, filières, laboratoires, équipes, historique, paramétrage par établissement, disciplines | Synchronisation avec les SI universitaires (INT-007) |
| Habilitations | Comptes, rôles avec portée, MFA, inscription libre, affiliations, invitations, revue périodique | SSO universités (Could, si annuaires disponibles) |
| Documents | 8 types, tronc commun + métadonnées spécifiques, contributeurs, fichiers, annexes, versions, doublons, historique, import en masse | Rédaction en ligne (HPE-001) |
| Validation | Circuit paramétrable (avis encadrant optionnel + 1 à n niveaux), correction, rejet, publication automatique, retrait | Gestion des soutenances (HPE-004) |
| Droits | Conserver / consulter / télécharger, 5 niveaux, embargo, licences, autorisations, invitations, filigrane | Paiement, premium (C4) |
| Numérisation | Lots, items, affectation prestataires, livraisons (SFTP / upload), contrôles automatiques, contrôle qualité, correction OCR, suivi | Pilotage de scanners, logistique physique des documents |
| Consultation | Recherche multicritère et plein texte, facettes, suggestions, fiche, visionneuse, téléchargement, citation, similaires (métadonnées) | Recherche sémantique (V2) |
| Valorisation | Portail public, navigation, derniers et plus consultés, référencement, permaliens, API partenaires | OAI-PMH (V1.x), DOI/Handle (V1.x), interface anglaise (Could) |
| Pilotage | Tableaux de bord national et établissement, exports, rapports périodiques, paramètres, audit | Tableaux de bord personnalisables |
| Notifications | Courriel, in-app (Could) | SMS |
| Préservation | WORM, empreintes, contrôles périodiques, réplication, sauvegardes, journal, veille formats | Certification OAIS formelle |
| Similitudes, IA | — | V2 (C5) |

## 4. Parcours principaux

### 4.1 Dépôt d'un mémoire par une étudiante

```mermaid
flowchart LR
  A[Fatou s'inscrit<br/>courriel institutionnel] --> B[Affiliation automatique<br/>RG-035]
  B --> C[Crée le dépôt<br/>US-020]
  C --> D[Métadonnées communes et<br/>spécifiques US-021/022]
  D --> E[PDF + autorisation signée<br/>US-023, US-046]
  E --> F[Propose la diffusion<br/>US-045]
  F --> G{Complet ?<br/>US-026}
  G -- non --> D
  G -- oui --> H[Soumet US-028]
  H --> I[Avis du directeur<br/>US-030 si activé]
  I --> J[Validation US-031]
  J -- correction --> K[Corrige et resoumet US-033] --> J
  J -- validé --> L[Publication automatique<br/>RG-088]
```

### 4.2 Numérisation d'une archive

```mermaid
flowchart LR
  A[Mariam crée un lot<br/>US-060] --> B[Ajoute les documents<br/>physiques US-061]
  B --> C[Affecte au prestataire<br/>US-062]
  C --> D[Prestataire livre<br/>US-063]
  D --> E[Contrôles automatiques<br/>RG-170]
  E --> F[Contrôle qualité<br/>US-065]
  F -- rejet --> D
  F -- accepté --> G[Mariam complète la fiche<br/>US-066]
  G --> H[Circuit de validation]
  H --> I[Maître scellé RG-260<br/>publication selon droits]
```

### 4.3 Consultation

```mermaid
sequenceDiagram
  actor V as Visiteur / utilisateur
  participant P as Portail
  V->>P: recherche "agriculture Korhogo" (US-075/076)
  P-->>V: résultats + facettes + indication d'accès (US-082)
  V->>P: ouvre la fiche (US-079)
  alt contenu public
    V->>P: lire / télécharger (US-080/081)
  else réservé aux comptes
    P-->>V: invitation à se connecter
  else réservé à l'établissement / invités / embargo
    P-->>V: raison + date de fin d'embargo éventuelle
  end
```

## 5. Cycles de vie

### 5.1 Document

Les états sont gérés par le module Workflow (décision Gate 2 : Workflow et Catalog séparés ; Catalog et Discovery reçoivent une projection).

```mermaid
stateDiagram-v2
  [*] --> Brouillon : créer (US-020) / item numérisé / import
  Brouillon --> EnAttenteValidation : soumettre (complet, RG-081)
  Brouillon --> [*] : supprimer (jamais soumis, US-040)
  EnAttenteValidation --> EnAttenteValidation : avis favorable / niveau validé (non final)
  EnAttenteValidation --> EnCorrection : demande de correction / avis défavorable (RG-083)
  EnCorrection --> EnAttenteValidation : resoumettre (RG-086)
  EnAttenteValidation --> Rejete : rejeter (motif)
  EnAttenteValidation --> Valide : valider le dernier niveau
  Valide --> Publie : publication automatique (RG-088) ou fin d'embargo (RG-100)
  Publie --> Retire : retrait (RG-089)
  Retire --> Publie : remise en ligne (temporaire uniquement)
  Publie --> Archive : remplacé par une nouvelle version publiée (RG-067)
  Rejete --> [*]
```

| État (code) | Libellé | Visible portail | Modifiable par le déposant |
|---|---|---|---|
| `draft` | Brouillon | Non | Oui |
| `pending_validation` | En attente de validation | Non | Non |
| `in_correction` | En correction | Non | Oui |
| `rejected` | Rejeté | Non | Non |
| `validated` | Validé (sous embargo ou en attente de droits) | Fiche si `record_visibility = public` | Non |
| `published` | Publié | Oui (selon droits) | Non |
| `withdrawn` | Retiré | Fiche avec mention, ou 410 si fiche masquée | Non |
| `archived` | Archivé (version remplacée) | Non (accessible en gestion) | Non |

### 5.2 Item de numérisation

```mermaid
stateDiagram-v2
  [*] --> pending : ajouté au lot
  pending --> delivered : livraison reçue
  delivered --> auto_check_failed : contrôle bloquant KO (empreinte, virus, format)
  auto_check_failed --> delivered : nouvelle livraison
  delivered --> ocr_in_progress : contrôles OK
  ocr_in_progress --> quality_check : anomalies auto ou échantillon (RG-171)
  ocr_in_progress --> accepted : sans anomalie, hors échantillon
  quality_check --> accepted : contrôle humain OK
  quality_check --> rejected : contrôle humain KO
  rejected --> delivered : nouvelle livraison
  accepted --> [*]
```

### 5.3 Lot de numérisation

`draft` → `open` (affecté, livrable) → `in_progress` (première livraison) → `delivered` (tous les items livrés) → `closed` (tous acceptés ou abandonnés, RG-175) ; `cancelled` depuis `draft` ou `open` sans livraison.

### 5.4 Affiliation et invitation

- Affiliation : `pending` (demande) → `active` (approuvée ou automatique) → `expired` (date de fin) / `revoked`.
- Invitation : `pending` (courriel envoyé) → `active` (compte vérifié avec ce courriel) → `expired` / `revoked`.

## 6. Exigences non fonctionnelles

Réponse aux exigences QUA et INT du cahier (détail dans le DAT).

| Exigence | Spécification vérifiable | Référence |
|---|---|---|
| QUA-001 Responsive | Portail et back-office utilisables de 360 px à 1920 px ; parcours dépôt réalisable sur smartphone | Guide B6 ; recette sur 3 tailles d'écran |
| QUA-002 24/7 | Disponibilité ≥ 99,5 % mensuelle hors maintenance annoncée 72 h avant | DAT §18 |
| QUA-003 Recherche rapide | p95 < 2 s, p99 < 4 s pour `searchDocuments` à 2 000 utilisateurs simultanés | Test de charge en préproduction |
| QUA-004 / QUA-005 Charge et montée en charge | 2 000 utilisateurs simultanés ; ajout de réplicas sans interruption | DAT §2, §15 |
| QUA-006 Français | Toute l'interface et les courriels en français ; textes externalisés | Guide B6 |
| QUA-007 Maintenabilité | Tests d'architecture, couverture de contrat, documentation à jour | Guide A14, C5 |
| QUA-008 / QUA-009 Sécurité, HTTPS | `PNMT-CI-Securite.md` ; TLS 1.2+ partout, HSTS | DAT §14 |
| QUA-010 Contrôle des fichiers | Quarantaine + antivirus + type réel avant stockage | RG-056, RG-058 |
| QUA-011 Journalisation | Actions sensibles au journal d'audit | RG-246 |
| QUA-012 Sauvegarde testée | Restauration trimestrielle avec procès-verbal | RG-263 |
| QUA-013 Données personnelles | Formalités ARTCI, AIPD, minimisation (RG-055), droits des personnes | Sécurité §14 |
| QUA-014 Droits d'auteur | Autorisation avant diffusion large (RG-097), licence (RG-101), retrait (RG-089) | — |
| QUA-015 Export standard | Dublin Core XML, CSV, XML (US-098) | — |
| QUA-016 Nouvel établissement sans refonte | Intégration par configuration (US-001, US-005) | Architecture §10 |
| INT-001 API REST | Surface partenaires (US-091) | `openapi.yaml` |
| INT-002 / INT-006 Dublin Core, CSV, XML | Import (US-039) et export (US-098) | — |
| INT-003 OAI-PMH | V1.x (Could) : point `/oai` sur les fiches publiques | — |
| INT-004 Handle / DOI | V1.x (Could) : colonne prévue, permalien interne en V1 | DAT §13 |
| INT-005 PDF et PDF/A | RG-056 | — |
| INT-007 SI universitaires | Hors V1 (Could) | — |
| INT-008 Moteur de recherche | OpenSearch | DAT §11 |
| INT-009 Moteur OCR | OCRmyPDF/Tesseract substituable | ADR-001 |
| INT-010 Stockage indépendant | Stockage objet S3 | DAT §9 |

## 7. Écrans

### 7.1 Portail public

| Écran | Contenu | Actions | États vides / erreurs |
|---|---|---|---|
| Accueil | Barre de recherche, chiffres clés (US-092), derniers travaux (US-088), plus consultés (US-089), accès par université et discipline | Rechercher, naviguer | Indisponibilité de la recherche : message + navigation par référentiel (A11) |
| Résultats | Liste (titre, auteurs, établissement, année, type, badge d'accès), facettes, tri, pagination, extraits surlignés | Filtrer, trier, ouvrir | « Aucun résultat » + suggestions d'élargissement ; > 10 000 : invitation à affiner |
| Fiche `/d/{pnmtId}` | Métadonnées, résumé(s), chemin de l'établissement, licence, version, badge d'accès, annexes, similaires | Lire, télécharger, citer, partager | Retiré : mention ; embargo : date de fin ; accès refusé : raison et action (se connecter, demander une affiliation) |
| Visionneuse | PDF.js, navigation par page, recherche dans le document | Zoom, recherche, (télécharger si autorisé) | Expiration du lien : renouvellement transparent |
| Navigation université / discipline | Arbre avec compteurs | Ouvrir une branche → résultats filtrés | Branche sans document : compteur 0, non cliquable |
| Mon compte | Profil, affiliations, demandes, préférences, invitations reçues | Modifier, demander une affiliation | — |
| Pages statiques | À propos, aide, mentions légales, données personnelles, accessibilité | — | — |

### 7.2 Back-office

| Écran | Rôles | Contenu | Actions |
|---|---|---|---|
| Accueil (tableau de bord personnel) | Tous | Mes dépôts, ma file de validation, mes lots, alertes | Accès rapide |
| Mes dépôts / Documents | depositor, library-manager, validator, institution-admin, national-admin | Liste filtrable (état, unité, type, origine) | Créer, ouvrir |
| Assistant de dépôt (étapes) | depositor, library-manager | 1. Type et rattachement · 2. Métadonnées communes · 3. Métadonnées spécifiques · 4. Fichiers · 5. Diffusion et autorisation · 6. Récapitulatif et complétude | Enregistrer le brouillon à chaque étape, soumettre |
| Détail document | Gestion | Métadonnées, fichiers et état de traitement, droits, historique, doublons, décisions | Actions selon `allowedActions` |
| File de validation | validator | Documents à traiter, ancienneté, alertes doublons | Ouvrir, valider, demander correction, rejeter |
| Imports | library-manager | Historique des imports, rapports | Nouvel import |
| Lots de numérisation | library-manager, digitization-provider | Lots, avancement, livraisons, items | Créer, affecter, livrer, contrôler, clore |
| Contrôle qualité | library-manager | Visionneuse côte à côte (pages, miniatures), anomalies auto | Accepter, rejeter avec anomalies codifiées |
| Correction de texte | library-manager | Page image + texte extrait | Corriger, enregistrer |
| Référentiel | institution-admin, national-admin | Arbre des unités, historique, paramétrage, disciplines | Créer, modifier, désactiver |
| Utilisateurs | institution-admin, national-admin | Comptes, rôles, affiliations, demandes, revue périodique | Créer, attribuer, révoquer, confirmer |
| Tableaux de bord | institution-admin, library-manager, national-admin | Indicateurs, graphiques | Filtrer, exporter |
| Audit | institution-admin, national-admin | Journal filtrable | Exporter |
| Préservation | national-admin | État, alertes d'intégrité, contrôles, retraitements | Lancer un contrôle, un retraitement |
| Paramètres | national-admin | Paramètres généraux | Modifier |

## 8. Stratégie de recette

### 8.1 Niveaux de test

| Niveau | Couvre | Automatisé | Qui |
|---|---|---|---|
| Unitaire | Règles de gestion du domaine (transitions, complétude, décision d'accès, validations) | Oui (CI) | Équipe de réalisation |
| Intégration | Endpoints, persistance, Outbox, consommateurs, chaîne d'ingestion | Oui (CI) | Équipe de réalisation |
| Contrat | OpenAPI ↔ code, politiques, événements, codes d'erreur | Oui (CI) | Équipe de réalisation |
| Sécurité | Chaque POL (autorisé, refus rôle, refus portée), non-fuite de la recherche | Oui (CI) + test d'intrusion avant production | Équipe + auditeur externe |
| Bout en bout | Parcours de dépôt, validation, numérisation, consultation | Oui (Playwright, nocturne) | Équipe de réalisation |
| Recette fonctionnelle | Cas `CT-NN-xxx` des cahiers de recette par itération : ergonomie, parcours complets, intégrations réelles (SMTP, Keycloak, SFTP, OCR sur vrais documents) | Manuel (+ renvoi aux preuves CI) | MOA (bibliothèques pilotes, administration nationale) |
| Performance | QUA-003, QUA-004 | Oui (k6, préproduction) | Équipe + exploitation |
| Accessibilité | RGAA / WCAG 2.1 AA | axe (auto) + audit manuel sur les écrans principaux | Équipe + expert |
| Exploitation | Restauration, bascule, alertes | Manuel (procès-verbal) | Exploitation |

### 8.2 Environnements et données

- Recette fonctionnelle sur l'environnement **recette** (DAT §15.1), version taguée `vX.Y.Z-rc.N`.
- Jeux de données : référentiel réaliste (établissements publics, structures fictives si besoin), **documents fictifs** ou documents réels dont la diffusion publique est déjà autorisée ; **aucune donnée personnelle réelle** non anonymisée ; comptes de test par rôle et par établissement.
- Pour la numérisation : un **échantillon d'archives réelles** du pilote (≈ 50 documents), sous accord de l'établissement, sans diffusion hors recette.

### 8.3 Critères d'acceptation globaux (V1)

- Les scénarios **REC-001 à REC-012** (cahier §8, renommés) sont joués et OK.
- Aucune anomalie **bloquante** ni **majeure** ouverte ; anomalies **mineures** acceptées explicitement par la MOA (réserves) avec un plan de correction.
- 100 % des US **Must** ont au moins un cas de test OK ; matrice de traçabilité à jour.
- Test d'intrusion sans vulnérabilité critique ou haute ouverte.
- Test de restauration réussi (REC-012).

| REC | Scénario | US couvertes |
|---|---|---|
| REC-001 | Enregistrer une université | US-001 |
| REC-002 | Enregistrer un mémoire avec ses métadonnées obligatoires | US-020, US-021, US-022, US-023 |
| REC-003 | Numériser un mémoire papier → PDF exploitable | US-060 à US-066 |
| REC-004 | OCR → contenu indexé | US-063, US-076 |
| REC-005 | Rechercher un auteur | US-075 |
| REC-006 | Rechercher une expression présente dans un PDF | US-076 |
| REC-007 | Soumettre à validation → visible dans la file | US-028, US-029 |
| REC-008 | Publier un document autorisé → consultable sur le portail | US-031, US-045, US-046, US-079, US-080 |
| REC-009 | Consulter un document restreint sans autorisation → refusé | US-080, US-081, US-082 |
| REC-010 | Modification non autorisée d'un fichier archivé → anomalie détectée | US-106 |
| REC-011 | Statistiques nationales → indicateurs consolidés | US-095 |
| REC-012 | Restaurer une sauvegarde → données et documents récupérables | US-107 |

### 8.4 Classification des anomalies

| Gravité | Définition | Exemple |
|---|---|---|
| **Bloquante** | Empêche un parcours Must, perte ou corruption de données, faille de sécurité, contenu restreint accessible | Un document `institution` téléchargeable par un anonyme |
| **Majeure** | Parcours Must réalisable avec contournement pénible, règle de gestion non respectée, résultat faux | Mots-clés non pris en compte dans la recherche |
| **Mineure** | Ergonomie, libellé, cosmétique, sans impact sur la règle | Libellé tronqué sur mobile |

### 8.5 Organisation

- **Joue** : référents MOA des bibliothèques pilotes (2 à 3 établissements), administrateur national, un prestataire pilote pour la numérisation.
- **Valide** : comité de pilotage du projet (PV de recette par itération livrant des US, PV global V1).
- Cahier de recette par itération : `realisation/docs/recette/iteration-NN.md` ; matrice : `realisation/docs/recette/matrice-tracabilite.md`.

## 9. Traçabilité cahier des besoins → user stories

| Cahier | US |
|---|---|
| ETB-001, ETB-002 | US-001 |
| ETB-003, ETB-004 | US-002 |
| ETB-005 | US-003 |
| ETB-006 | US-006 |
| ETB-007 | US-096 |
| ETB-008 | US-004 |
| USR-001 | US-006, US-013 |
| USR-002 | US-009 |
| USR-003, USR-004, USR-005 | US-006, US-007 |
| USR-006 | US-045 |
| USR-007 | US-008 |
| USR-008 | US-017 |
| USR-009 | US-100 |
| USR-010 | US-010 |
| DOC-001, DOC-016 | US-020 |
| DOC-002 à DOC-009 | US-021, US-022 |
| DOC-010, DOC-011 | US-022 |
| DOC-012 | US-023 |
| DOC-013 | US-038 |
| DOC-014 | US-024 |
| DOC-015 | US-025 |
| DOC-017 | US-079 |
| DOC-018 | US-039 |
| DOC-019 | US-027 |
| DOC-020 | US-036, US-037 |
| NUM-001, NUM-013 | US-060, US-061 |
| NUM-002 | US-061, US-066 |
| NUM-003, NUM-004, NUM-015 | US-063 |
| NUM-005, NUM-006 | US-064, US-065 |
| NUM-007, NUM-008 | US-063, US-076 |
| NUM-009 | US-068 |
| NUM-010, NUM-011 | US-063 (RG-161, RG-260) |
| NUM-012 | US-067 |
| NUM-014 | US-023 (miniature) |
| VAL-001 à VAL-004 | US-020, US-021, US-026, US-028 |
| VAL-005 | US-029, US-031 |
| VAL-006 | US-034 |
| VAL-007 | US-032, US-033 |
| VAL-008 | US-028 à US-034 (RG-080) |
| VAL-009 | US-101 |
| VAL-010 | US-036 |
| VAL-011 | US-030, US-035 |
| VAL-012 | US-031 |
| SRC-001 à SRC-007, SRC-009 | US-075 |
| SRC-008 | US-076 |
| SRC-010 | US-077 |
| SRC-011 | US-078 |
| SRC-012 | US-085 |
| SRC-013 | US-079 |
| SRC-014 | US-080 |
| SRC-015 | US-081 |
| SRC-016 | US-083 |
| SRC-017 | US-084 |
| ACC-001 à ACC-004, ACC-008 | US-045, US-082 |
| ACC-005 | US-048, US-049 |
| ACC-006 | US-046 |
| ACC-007 | US-047 |
| ACC-009 | US-051, US-052 |
| ACC-010 | US-080, US-081 (RG-104) |
| ACC-004 (invités) | US-050, US-093 |
| PLA-001 à PLA-008 | V2 |
| ADM-001, ADM-003 à ADM-008 | US-095 |
| ADM-002 | US-096 |
| ADM-009 | US-097 |
| ADM-010 | US-099 |
| ADM-011 | US-100 |
| ADM-012 | US-104 |
| NOT-001 à NOT-003, NOT-005 | US-101 |
| NOT-004 | US-102 |
| NOT-006 | US-103 |
| NOT-007 | Won't (V1) |
| VALS-001 | US-079 à US-090 |
| VALS-002 | US-088 |
| VALS-003 | US-089 |
| VALS-004 | US-086 |
| VALS-005 | US-087 |
| VALS-006 | US-084 |
| VALS-007 | US-090 |
| VALS-008 | US-083 |
| VALS-009 | RG-209 (Could) |
| VALS-010, INT-001 | US-091 |
| ARC-001, ARC-003, ARC-004, ARC-006 | US-105 |
| ARC-002, ARC-007, ARC-009 | US-106 |
| ARC-005 | US-038 |
| ARC-008 | US-108 |
| ARC-010 | RG-265 (principes OAIS) |
| QUA-012 | US-107 |
| QUA-015, INT-002, INT-006 | US-098, US-039 |

## 10. Glossaire métier

| Terme | Définition |
|---|---|
| **Affiliation** | Rattachement d'un utilisateur à un établissement (étudiant, personnel, chercheur, ancien), source de l'accès « réservé à l'établissement » |
| **Archive historique** | Document ancien (mémoire, thèse, rapport) détenu par une bibliothèque, numérisé dans le cadre du projet |
| **Autorisation de diffusion** | Pièce signée par l'auteur ou l'ayant droit qui autorise un niveau de diffusion et, éventuellement, une licence |
| **Copie de diffusion** | PDF optimisé pour la consultation en ligne, régénérable |
| **Copie maîtresse (maître)** | Fichier de référence conservé à long terme, immuable après scellement |
| **Embargo** | Période pendant laquelle le contenu d'un document validé n'est pas consultable (brevet, publication en cours, confidentialité) |
| **Établissement** | Université, grande école ou institut d'enseignement supérieur (racine de l'arbre organisationnel) |
| **Extraction de texte** | Texte obtenu par OCR (ou autre moteur, ADR-001) à partir d'un fichier ; une seule est active pour la recherche |
| **Fiche (documentaire)** | Ensemble des métadonnées publiées d'un document, page `/d/{pnmtId}` |
| **Identifiant PNMT** | Identifiant unique et pérenne `PNMT-AAAA-NNNNNN` |
| **Invité désigné** | Personne nommément autorisée par l'établissement à consulter un document restreint |
| **Item** | Document physique à numériser au sein d'un lot |
| **Livraison** | Ensemble de fichiers et manifeste remis par un prestataire pour un lot |
| **Lot** | Ensemble de documents physiques confiés à un prestataire pour numérisation |
| **Manifeste** | Fichier CSV listant les fichiers d'une livraison avec leurs empreintes |
| **Niveau de diffusion** | `public`, `authenticated` (compte), `institution` (établissement), `guests` (invités), `none` (conservation seule) |
| **Portée** | Partie de l'arbre organisationnel sur laquelle s'exerce un rôle |
| **Scellement** | Écriture de la copie maîtresse en stockage non modifiable (WORM), à la validation |
| **Unité** | Nœud de l'arbre organisationnel (UFR, département, filière, laboratoire…) |
| **Version** | État successif d'un même document (correction après publication) ; une seule version publiée à la fois |
