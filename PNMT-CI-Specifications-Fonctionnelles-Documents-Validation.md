# PNMT-CI — Spécifications fonctionnelles : Documents, validation et droits de diffusion

> Version 0.1 · 2026-12-24 · Statut : **à valider (Gate 3)** · Chapeau : `PNMT-CI-Specifications-Fonctionnelles.md`
> Règles RG-050 à RG-149 · User stories US-020 à US-059 · Modules : Catalog, Ingestion (fichiers), Workflow, Rights

## 1. Règles de gestion — catalogage

### 1.1 Identification et métadonnées communes

| RG | Règle |
|---|---|
| RG-050 | Un **identifiant PNMT** `PNMT-AAAA-NNNNNN` est attribué à la création de la fiche (AAAA = année de création) ; il est immuable et jamais réattribué, même après suppression d'un brouillon. |
| RG-051 | **Champs communs obligatoires à la soumission** (tous types) : type, titre, langue principale, unité de rattachement **active**, au moins un auteur, au moins une discipline, **3 à 10 mots-clés**, au moins un résumé (≥ 300 caractères) dont un **en français** pour les mémoires, thèses et rapports, date selon le type (RG-052), fichier principal prêt (RG-057), politique de diffusion définie (RG-095), autorisation de diffusion si exigée (RG-097), plus les champs supplémentaires exigés par l'établissement (RG-006). |
| RG-052 | **Champs spécifiques par type** (validés par le schéma JSON du type, versionné) — voir §1.2. |
| RG-053 | Les mots-clés sont normalisés (espaces superflus supprimés, casse conservée à l'affichage, comparaison insensible à la casse et aux accents) et dédoublonnés. |
| RG-054 | Les contributeurs ont un rôle (`author`, `supervisor`, `co_supervisor`, `jury_president`, `jury_member`, `jury_reporter`, `editor`) et un ordre ; l'ORCID, s'il est fourni, est contrôlé (format et clé). Un contributeur peut être relié à un compte (encadrant, auteur inscrit) : ce lien ouvre les droits `supervisor` (POL-012, POL-015). |
| RG-055 | La **note** n'est jamais publiée. La **mention** n'est pas publiée par défaut (paramètre national). Les membres du jury sont publiés. |
| RG-056 | **Fichier principal** : PDF ou PDF/A, ≤ 500 Mo, un seul par version. **Annexes** : 20 par version au plus, ≤ 500 Mo chacune, formats PDF, images (PNG, JPEG, TIFF), tableurs (CSV, XLSX, ODS), archives ZIP (contenu analysé par l'antivirus). |
| RG-057 | Un fichier passe par quarantaine, antivirus, contrôle du type réel, empreinte, OCR si nécessaire et conversion PDF/A (DAT §10) ; il n'est **prêt** qu'au terme de ces étapes ; un fichier rejeté affiche son motif (`virus_detected`, `unsupported_format`, `checksum_mismatch`, `corrupted`, `too_large`). |
| RG-058 | Si le client fournit une empreinte SHA-256, elle doit correspondre à l'empreinte calculée ; sinon le fichier est rejeté (`file.checksum-mismatch`). |
| RG-059 | **Doublon certain** : le fichier principal a la même empreinte que celui d'un autre document non rejeté → la soumission est **bloquée** ; seul un `library-manager` peut lever le blocage en confirmant, avec motif, qu'il ne s'agit pas d'un doublon. |
| RG-060 | **Doublon probable** : titre similaire (similarité ≥ 0,8) **et** année identique à ± 1 an **et** au moins un auteur commun (nom normalisé) → alerte non bloquante affichée au déposant et au validateur. |
| RG-061 | La **fiche descriptive** (DOC-017) est la page `/d/{pnmtId}` du portail, imprimable (feuille de style d'impression) et exportable via la citation (US-084). |

### 1.2 Métadonnées spécifiques par type

O = obligatoire à la soumission · F = facultatif · P = publié sur la fiche publique.

| Champ | Licence | Master | Doctorat | Rapport de stage | Archive historique | Article | Ouvrage | Acte de colloque |
|---|---|---|---|---|---|---|---|---|
| Année universitaire | O P | O P | O P | O P | F P | — | — | — |
| Date de soutenance | O P | O P | O P | F P | F P | — | — | — |
| Date / année de publication | — | — | — | — | O P (année, « approximative » possible) | O P | O P | O P |
| Diplôme (intitulé) | O P | O P | O P | O P | F P | — | — | — |
| Spécialité / parcours | O P | O P | O P | F P | F P | — | — | — |
| Filière (unité `program`) | F P | F P | — | F P | — | — | — | — |
| École doctorale | — | — | O P | — | — | — | — | — |
| Laboratoire (unité) | — | F P | F P | — | — | F P | — | — |
| Directeur (≥ 1) | O P | O P | O P | O P (encadrant académique) | F P | — | — | — |
| Codirecteur | F P | F P | F P | F P | F P | — | — | — |
| Jury | F P | F P | O P (président + 2 membres min.) | — | F P | — | — | — |
| Mention | F (RG-055) | F (RG-055) | F (RG-055) | F (RG-055) | F (RG-055) | — | — | — |
| Note | F (jamais P) | F (jamais P) | — | F (jamais P) | — | — | — | — |
| N° national de thèse | — | — | F P | — | — | — | — | — |
| Organisme d'accueil | — | — | — | O P | — | — | — | — |
| Période de stage | — | — | — | F P | — | — | — | — |
| Type d'origine (mémoire, thèse, rapport…) | — | — | — | — | O P | — | — | — |
| Cote d'origine | — | — | — | — | O P | — | — | — |
| État physique | — | — | — | — | F | — | — | — |
| Revue | — | — | — | — | — | O P | — | — |
| Volume, numéro, pages | — | — | — | — | — | F P | F P (pages) | F P (pages) |
| DOI | — | — | — | — | — | F P (format contrôlé) | F P | F P |
| Évaluation par les pairs | — | — | — | — | — | F P | — | F P |
| Éditeur | — | — | — | — | — | — | O P | F P |
| ISBN | — | — | — | — | — | — | F P (clé contrôlée) | F P |
| Édition, lieu | — | — | — | — | — | — | F P | — |
| Nom du colloque | — | — | — | — | — | — | — | O P |
| Lieu, dates du colloque | — | — | — | — | — | — | — | F P |
| Titre des actes | — | — | — | — | — | — | — | F P |
| Rôles de contributeurs autorisés | author, supervisor, co_supervisor, jury_* | idem | idem | author, supervisor, co_supervisor | tous | author, editor | author, editor | author, editor |

> Hypothèse à valider par la MOA : liste et caractère obligatoire des champs par type ; elle conditionne les schémas JSON servis par `listDocumentTypes`.

### 1.3 Modification, versions, historique, import

| RG | Règle |
|---|---|
| RG-065 | Le déposant (créateur) modifie métadonnées, fichiers et proposition de diffusion **uniquement** en `draft` ou `in_correction`. Un `library-manager` de la portée peut corriger les métadonnées à tout état sauf `rejected` ; sur un document publié, la correction est historisée et déclenche la réindexation, sans repasser en validation. |
| RG-066 | Le **fichier principal** d'un document validé ou publié ne se modifie que par une **nouvelle version** (RG-067). |
| RG-067 | **Nouvelle version** (`library-manager`) : créée en `draft` avec copie des métadonnées de la version courante et motif obligatoire ; elle suit le circuit de validation ; la version publiée reste visible jusqu'à la publication de la nouvelle, qui passe alors l'ancienne en `archived` (conservée, accessible en gestion). Une seule version en cours à la fois. La fiche publique affiche le numéro de version et la date de mise à jour. |
| RG-068 | Toute modification de métadonnées, de fichier, de droits ou d'état est **historisée** : date, auteur, champ, valeur avant, valeur après (DOC-020). L'historique n'est jamais modifiable. |
| RG-069 | Un brouillon **jamais soumis** peut être supprimé par son créateur ou un `library-manager` ; un brouillon sans modification depuis **12 mois** fait l'objet d'un rappel au créateur, puis est supprimé un mois plus tard sans action (fichiers non scellés supprimés). (Hypothèse à valider.) |
| RG-070 | **Import en masse** : fichier CSV (gabarit fourni) ou Dublin Core XML + archive ZIP des fichiers référencés ; 5 000 lignes et 20 Go au plus par import ; chaque ligne est validée indépendamment ; les lignes valides sont créées en `draft` (ou soumises si l'option est choisie et la ligne complète) ; rapport d'erreurs par ligne ; origine `import`. |

## 2. Règles de gestion — circuit de validation

| RG | Règle |
|---|---|
| RG-080 | **Transitions autorisées** : voir le cycle de vie (chapeau §5.1) ; toute autre transition est refusée (`document.invalid-transition`). |
| RG-081 | La **soumission** exige la complétude (RG-051, RG-052, RG-057, RG-097) et l'absence de doublon certain non levé (RG-059) ; le rapport de complétude liste chaque manque. |
| RG-082 | Les **niveaux de validation** sont figés à la soumission à partir du paramétrage de l'établissement de rattachement (RG-006). Le niveau `supervisor_opinion` est traité par un encadrant du document (contributeur `supervisor`/`co_supervisor` relié à un compte) ; s'il n'y a aucun encadrant relié à un compte, ce niveau est sauté et l'historique l'indique. Les niveaux `validator` sont traités par les validateurs dont la portée couvre l'unité indiquée pour ce niveau (ou l'unité de rattachement du document). |
| RG-083 | **Avis d'encadrant** : favorable → niveau suivant ; défavorable (commentaire obligatoire) → retour en `in_correction`. |
| RG-084 | **Séparation des tâches** : un validateur ne traite jamais un document dont il est créateur ou contributeur ; ces documents n'apparaissent pas dans sa file. |
| RG-085 | **Demande de correction** et **rejet** exigent un motif d'au moins 10 caractères, communiqué au déposant. Le rejet est définitif : le document passe en `rejected`, n'est plus modifiable ; ses fichiers non scellés sont supprimés après **2 ans**, la fiche reste en gestion. |
| RG-086 | **Resoumission** après correction : le document reprend au niveau qui a demandé la correction (les niveaux antérieurs restent acquis) ; si le **fichier principal** a été remplacé, il reprend au premier niveau. |
| RG-087 | La validation du **dernier niveau** fait passer le document en `validated` et déclenche le **scellement** de la copie maîtresse (RG-260). |
| RG-088 | **Publication automatique** (VAL-012), dans la même opération que RG-087, si : politique de diffusion définie, pas d'embargo actif, `view_level` ≠ `none` ou `record_visibility = public`, autorisation de diffusion présente si exigée (RG-097). Sinon le document reste `validated` (sous embargo : fiche visible selon RG-191). |
| RG-089 | **Retrait** (`library-manager`, `national-admin`) : motif obligatoire ; mode `temporary` (réversible par remise en ligne) ou `permanent` (irréversible) ; option « masquer la fiche ». Effet immédiat : contenu inaccessible, désindexation du texte intégral. Fiche non masquée : affichée avec la mention « contenu retiré » ; fiche masquée : permalien en `410`. |
| RG-090 | Les **décisions** (soumission, avis, validation, correction, rejet, publication, retrait, remise en ligne) sont historisées en ajout seul (VAL-010). |
| RG-091 | Un document en attente depuis plus de **10 jours ouvrés** à un même niveau déclenche un rappel hebdomadaire aux personnes habilitées pour ce niveau. |

## 3. Règles de gestion — droits de diffusion

| RG | Règle |
|---|---|
| RG-095 | Chaque document a une **politique de diffusion** : `view_level` (consulter), `download_level` (télécharger), `record_visibility` (fiche), licence, embargo éventuel. Le droit de **conserver** est acquis dès la validation. `download_level` est toujours au moins aussi restrictif que `view_level` (`rights.download-less-restrictive`). Ordre : `public` < `authenticated` < `institution` < `guests` < `none`. |
| RG-096 | La politique par défaut à la création est celle de l'établissement (RG-006) ; à défaut : consultation et téléchargement `authenticated`, fiche publique. Archives historiques sans autorisation : consultation `institution`, téléchargement `none`, fiche publique. |
| RG-097 | Une **autorisation de diffusion** enregistrée (pièce signée, signataire, date, niveau accordé) est **obligatoire** pour tout niveau de consultation ou de téléchargement `public` ou `authenticated`. Le niveau demandé ne peut être plus large que le niveau accordé par l'autorisation la plus récente. (Hypothèse juridique à valider : niveaux `institution` et `guests` sans autorisation, au titre de l'usage académique interne.) |
| RG-098 | Le déposant **propose** la politique en `draft`/`in_correction` ; le `library-manager` la modifie à tout état. Une **restriction** sur un document publié est immédiate (accès, index, cache invalidés sous 60 s) ; un **élargissement** exige RG-097. |
| RG-099 | **Embargo** : date de fin obligatoire, motif (`patent`, `publication_pending`, `confidentiality`, `other`), durée maximale paramétrable (5 ans par défaut) ; prolongation par un `library-manager` avec motif ; pendant l'embargo, le contenu n'est accessible qu'aux personnes ayant un droit de gestion (POL-012). |
| RG-100 | **Levée d'embargo** : chaque jour à 01:00 UTC, les embargos échus sont levés ; un document `validated` dont rien d'autre n'empêche la publication est publié (`trigger = embargo_expired`) ; le déposant et le `library-manager` sont prévenus 30 jours avant et le jour de la levée. |
| RG-101 | **Licence** obligatoire si `view_level = public` ; liste fermée gérée au niveau national (CC BY 4.0, CC BY-NC 4.0, CC BY-NC-ND 4.0, tous droits réservés…) ; elle ne peut être plus permissive que celle de l'autorisation. |
| RG-102 | **Invitation** : courriel, date de fin (au plus 1 an), droit de téléchargement oui/non ; l'invité accède avec un compte dont le courriel vérifié est celui de l'invitation ; révocable à tout moment ; une invitation ne donne accès qu'au document visé et seulement si `view_level` ∈ {`institution`, `guests`}. |
| RG-103 | **Filigrane** (paramètre national, activé par défaut) sur les téléchargements de niveau `institution` ou `guests` : identifiant de l'utilisateur, date, mention « Usage personnel – diffusion interdite ». |
| RG-104 | **Traçabilité** : toute consultation ou tout téléchargement d'un contenu `institution`, `guests` ou en gestion est journalisé (utilisateur, document, action, date) et conservé 1 an (ACC-010). |

## 4. User stories — dépôt et catalogage

### US-020 — Créer un dépôt
**Priorité** : Must · **Cahier** : DOC-001, DOC-016, VAL-001 · **Règles** : RG-008, RG-050, RG-096 · **Politique** : POL-010
**En tant que** déposante **je veux** créer un dépôt en choisissant le type et le rattachement **afin de** commencer l'enregistrement de mon mémoire.
**Contrats** : `createDocument` · `catalog.document-created.v1`
**Critères d'acceptation**
- Étant donné Fatou affiliée à l'UAO, quand elle crée un dépôt « mémoire de Master » rattaché au département de géographie de l'UAO, alors un brouillon est créé avec un identifiant `PNMT-2027-NNNNNN` et la politique de diffusion par défaut de l'UAO.
- Étant donné un déposant sans affiliation active à l'établissement choisi, quand il crée le dépôt, alors l'action est refusée (`403`) avec l'invitation à demander une affiliation.
- Étant donné une unité désactivée, quand elle est choisie comme rattachement, alors la création est refusée (`422`).
- Étant donné un établissement sans validateur actif, quand un dépôt y est créé, alors il est refusé avec un message explicite (RG-008).

### US-021 — Saisir les métadonnées communes
**Priorité** : Must · **Cahier** : DOC-002 à DOC-009, VAL-002 · **Règles** : RG-051, RG-053, RG-054 · **Politique** : POL-011
**En tant que** déposante **je veux** saisir titre, résumés, auteurs, directeur, disciplines, mots-clés et dates **afin de** décrire mon travail.
**Contrats** : `updateDocument`, `listDisciplines`
**Critères d'acceptation**
- Étant donné un brouillon, quand elle enregistre des données partielles, alors elles sont conservées (enregistrement à chaque étape) et l'ETag change.
- Étant donné 12 mots-clés, quand elle enregistre, alors l'enregistrement est refusé avec le message « 10 mots-clés au plus ».
- Étant donné un ORCID invalide, quand elle enregistre, alors le champ est signalé en erreur.
- Étant donné une modification concurrente par un autre onglet, quand elle enregistre avec un ETag périmé, alors elle reçoit `412` et un message l'invitant à recharger.

### US-022 — Saisir les métadonnées spécifiques au type
**Priorité** : Must (jury, mention, note : Should) · **Cahier** : DOC-002, DOC-010, DOC-011 · **Règles** : RG-052, RG-055 · **Politique** : POL-011
**En tant que** déposante **je veux** que le formulaire me demande les informations propres au type de document **afin de** ne saisir que ce qui est pertinent.
**Contrats** : `listDocumentTypes`, `updateDocument`
**Critères d'acceptation**
- Étant donné une thèse de doctorat, quand le formulaire s'affiche, alors il demande école doctorale, jury (président + 2 membres) et propose laboratoire et numéro national.
- Étant donné un article, quand le formulaire s'affiche, alors il demande la revue et propose volume, numéro, pages et DOI, sans champ de soutenance.
- Étant donné un ISBN dont la clé est fausse, quand elle enregistre, alors le champ est signalé (`document.invalid-specific-metadata`).
- Étant donné une note saisie, quand la fiche est publiée, alors la note n'apparaît ni sur le portail, ni dans l'API publique, ni dans l'export Dublin Core.

### US-023 — Téléverser le fichier principal
**Priorité** : Must · **Cahier** : DOC-012, INT-005, QUA-010, NUM-014 · **Règles** : RG-056 à RG-059 · **Politique** : POL-011
**En tant que** déposante **je veux** téléverser le PDF intégral de mon mémoire **afin qu'**il soit contrôlé, rendu cherchable et conservé.
**Contrats** : `uploadDocumentFile`, `getManagedDocument` · `ingestion.file-received.v1`, `ingestion.file-ready.v1`, `ingestion.file-rejected.v1`
**Critères d'acceptation**
- Étant donné un PDF de 12 Mo, quand elle le téléverse, alors elle voit une progression, puis l'état « en contrôle », puis « prêt » avec le nombre de pages et une miniature.
- Étant donné un PDF scanné sans couche texte, quand il est prêt, alors son contenu est cherchable (OCR appliqué, ADR-001).
- Étant donné un fichier `.docx` renommé en `.pdf`, quand il est contrôlé, alors il est rejeté (`unsupported_format`) avec un message clair.
- Étant donné un fichier contenant un virus de test (EICAR), alors il est rejeté (`virus_detected`) et n'est jamais accessible.
- Étant donné un PDF de 600 Mo, alors l'envoi est refusé (`413`).
- Étant donné un fichier principal identique à celui d'un autre document, alors une alerte « doublon certain » s'affiche (RG-059).

### US-024 — Joindre des annexes
**Priorité** : Should · **Cahier** : DOC-014 · **Règles** : RG-056 · **Politique** : POL-011
**En tant que** déposante **je veux** joindre des annexes (données, questionnaires, cartes) **afin de** compléter mon travail.
**Contrats** : `uploadDocumentFile` (kind `annex`), `removeDocumentFile`
**Critères d'acceptation**
- Étant donné un brouillon, quand elle joint un tableur et une archive ZIP avec un libellé, alors ils apparaissent dans la liste des annexes avec leur état de contrôle.
- Étant donné 20 annexes, quand elle en ajoute une 21ᵉ, alors l'ajout est refusé.
- Étant donné un document publié, alors les annexes suivent la même politique de diffusion que le fichier principal.

### US-025 — Saisir les références bibliographiques
**Priorité** : Could · **Cahier** : DOC-015 · **Politique** : POL-011
**En tant que** déposante **je veux** saisir ou coller ma bibliographie **afin qu'**elle soit consultable sur la fiche.
**Contrats** : `updateDocument` (`references`)
**Critères d'acceptation**
- Étant donné une liste de références collée (une par ligne), quand elle enregistre, alors chaque ligne devient une référence affichée sur la fiche publiée.

### US-026 — Vérifier la complétude du dossier
**Priorité** : Must · **Cahier** : VAL-003 · **Règles** : RG-051, RG-052, RG-081 · **Politique** : POL-012
**En tant que** déposante **je veux** voir ce qui manque avant de soumettre **afin de** ne pas être bloquée.
**Contrats** : `checkDocumentCompleteness`
**Critères d'acceptation**
- Étant donné un brouillon sans résumé en français ni fichier prêt, quand elle ouvre le récapitulatif, alors les deux manques sont listés avec un lien vers l'étape concernée.
- Étant donné un niveau de diffusion `public` sans autorisation enregistrée, alors le manque `authorization_missing` est listé.
- Étant donné un dossier complet, alors le bouton « Soumettre » est actif.

### US-027 — Être alerté des doublons
**Priorité** : Should · **Cahier** : DOC-019 · **Règles** : RG-059, RG-060 · **Politique** : POL-012
**En tant que** validateur **je veux** être alerté des doublons probables **afin d'**éviter d'enregistrer deux fois le même travail.
**Contrats** : `listPotentialDuplicates`
**Critères d'acceptation**
- Étant donné un document au titre quasi identique, de même année et ayant un auteur commun avec un document publié, quand le validateur ouvre le dossier, alors une alerte « doublon probable » liste le document candidat et les raisons.
- Étant donné un doublon certain, quand le `library-manager` confirme avec motif qu'il ne s'agit pas d'un doublon, alors la soumission est possible et la confirmation est historisée.

### US-036 — Consulter l'historique d'un document
**Priorité** : Must · **Cahier** : DOC-020, VAL-010 · **Règles** : RG-068, RG-090 · **Politique** : POL-012
**En tant que** responsable de bibliothèque **je veux** consulter l'historique complet d'un document **afin de** savoir qui a modifié ou décidé quoi.
**Contrats** : `getDocumentHistory`
**Critères d'acceptation**
- Étant donné un document corrigé puis validé, quand elle ouvre l'historique, alors chaque modification (champ, avant, après) et chaque décision (avec motif) apparaissent dans l'ordre chronologique, avec l'auteur.
- Étant donné une lectrice sans droit de gestion, alors l'historique n'est pas accessible (`404`).

### US-037 — Corriger les métadonnées d'un document publié
**Priorité** : Must · **Cahier** : DOC-020 · **Règles** : RG-065, RG-068 · **Politique** : POL-011
**En tant que** responsable de bibliothèque **je veux** corriger une faute dans la fiche d'un document publié **afin que** le catalogue soit exact, sans repasser par la validation.
**Contrats** : `updateDocument` · `catalog.document-updated.v1`
**Critères d'acceptation**
- Étant donné un document publié, quand elle corrige le titre, alors la fiche publique et la recherche reflètent la correction dans les 2 minutes et l'historique la trace.
- Étant donné le déposant, quand il tente la même correction, alors elle est refusée (`403`).

### US-038 — Créer une nouvelle version
**Priorité** : Should · **Cahier** : DOC-013, ARC-005 · **Règles** : RG-066, RG-067 · **Politique** : POL-011
**En tant que** responsable de bibliothèque **je veux** remplacer le fichier d'un document publié par une version corrigée **afin de** diffuser la bonne version tout en conservant l'ancienne.
**Contrats** : `createDocumentVersion`, `uploadDocumentFile`, `submitDocument` · `catalog.version-added.v1`, `workflow.document-published.v1`
**Critères d'acceptation**
- Étant donné un document publié en version 1, quand elle crée la version 2, alors la version 1 reste publiée jusqu'à la publication de la version 2.
- Étant donné la version 2 publiée, alors la fiche indique « version 2 » et la version 1 passe en `archived`, consultable en gestion.
- Étant donné une version 2 déjà en cours, quand elle en crée une autre, alors l'action est refusée (`409`).

### US-039 — Importer des documents en masse
**Priorité** : Should · **Cahier** : DOC-018, INT-002, INT-006 · **Règles** : RG-070 · **Politique** : POL-017
**En tant que** responsable de bibliothèque **je veux** importer le catalogue numérique existant de ma bibliothèque **afin de** ne pas ressaisir des milliers de fiches.
**Contrats** : `createBulkImport`, `getBulkImport`
**Critères d'acceptation**
- Étant donné un CSV de 1 000 lignes dont 20 invalides et l'archive des PDF, quand l'import se termine, alors 980 brouillons sont créés (origine `import`) et le rapport liste les 20 lignes en erreur avec leur motif.
- Étant donné une ligne référençant un PDF absent de l'archive, alors cette ligne est en erreur et les autres sont traitées.
- Étant donné un import ciblant une unité hors de sa portée, alors il est refusé.

### US-040 — Supprimer un brouillon
**Priorité** : Must · **Règles** : RG-069 · **Politique** : POL-018
**En tant que** déposante **je veux** supprimer un brouillon créé par erreur **afin de** garder une liste propre.
**Contrats** : `deleteDraftDocument`
**Critères d'acceptation**
- Étant donné un brouillon jamais soumis, quand elle le supprime, alors il disparaît de sa liste et son identifiant PNMT n'est jamais réattribué.
- Étant donné un document déjà soumis une fois, alors la suppression est refusée (`409`).

### US-041 — Suivre mes dépôts
**Priorité** : Must · **Cahier** : VAL-008 · **Politique** : POL-012
**En tant que** déposante **je veux** voir l'état de mes dépôts et les actions attendues **afin de** savoir où j'en suis.
**Contrats** : `listManagedDocuments` (`mine=true`)
**Critères d'acceptation**
- Étant donné trois dépôts (brouillon, en correction, publié), quand elle ouvre « Mes dépôts », alors chacun affiche son état, la date de dernière action et, pour celui en correction, le motif et l'action « Corriger ».

## 5. User stories — circuit de validation

### US-028 — Soumettre à validation
**Priorité** : Must · **Cahier** : VAL-004, VAL-008 · **Règles** : RG-081, RG-082 · **Politique** : POL-013
**En tant que** déposante **je veux** soumettre mon dossier complet **afin qu'**il soit examiné.
**Contrats** : `submitDocument` · `workflow.document-submitted.v1`
**Critères d'acceptation**
- Étant donné un dossier complet, quand elle soumet, alors l'état devient « En attente de validation », le circuit de l'établissement est figé et le document apparaît dans la file des personnes habilitées pour le premier niveau (REC-007).
- Étant donné un dossier incomplet, quand elle soumet, alors elle reçoit `422 document.incomplete` avec la liste des manques.
- Étant donné un fichier principal encore en traitement, alors la soumission est refusée (`document.main-file-not-ready`).

### US-029 — Consulter la file de validation
**Priorité** : Must · **Cahier** : VAL-005, ADM-005 · **Règles** : RG-082, RG-084 · **Politique** : POL-014
**En tant que** validateur **je veux** voir les documents qui attendent ma décision **afin de** les traiter par ancienneté.
**Contrats** : `listValidationQueue`
**Critères d'acceptation**
- Étant donné un validateur de l'UFR de sciences, alors sa file ne contient que les documents de cette UFR (et descendants) au niveau qu'il peut traiter, triés du plus ancien au plus récent.
- Étant donné un document dont il est codirecteur, alors ce document n'apparaît pas dans sa file (RG-084).

### US-030 — Émettre un avis d'encadrant
**Priorité** : Should · **Cahier** : VAL-011 · **Règles** : RG-082, RG-083 · **Politique** : POL-015
**En tant que** directeur de thèse **je veux** donner mon avis sur le dépôt de mon doctorant **afin de** garantir que la version déposée est la version définitive.
**Contrats** : `giveSupervisorOpinion` · `workflow.level-advanced.v1`, `workflow.correction-requested.v1`
**Critères d'acceptation**
- Étant donné un circuit avec avis encadrant et le Pr Bamba relié comme directeur, quand le dépôt est soumis, alors il est notifié et voit le document dans « Documents que j'encadre ».
- Étant donné un avis favorable, alors le document passe au niveau suivant.
- Étant donné un avis défavorable avec commentaire, alors le document passe « En correction » et la déposante reçoit le commentaire.
- Étant donné un autre enseignant non encadrant, quand il tente de donner un avis, alors l'action est refusée.

### US-031 — Valider un document
**Priorité** : Must · **Cahier** : VAL-005, VAL-012 · **Règles** : RG-084, RG-087, RG-088 · **Politique** : POL-014
**En tant que** validateur **je veux** valider un document conforme **afin qu'**il soit archivé et publié selon ses droits.
**Contrats** : `getManagedDocument`, `downloadManagedFile`, `validateDocument` · `workflow.level-advanced.v1`, `workflow.document-validated.v1`, `workflow.document-published.v1`
**Critères d'acceptation**
- Étant donné un circuit à un niveau et un document public avec autorisation, quand Yao valide, alors le document passe « Validé » puis « Publié » dans la même opération, est consultable sur le portail sous 2 minutes (REC-008) et la déposante est notifiée.
- Étant donné un document sous embargo jusqu'au 30/06/2028, quand il est validé, alors il reste « Validé », la fiche est visible avec la date de fin d'embargo et le contenu n'est pas accessible.
- Étant donné un circuit à deux niveaux, quand le premier niveau est validé, alors le document reste « En attente de validation » au niveau 2.
- Étant donné un validateur auteur du document, alors l'action est refusée (`document.self-validation-forbidden`).
- Étant donné deux validateurs agissant en même temps, alors le second reçoit `412` ou `409` et aucune double décision n'est enregistrée.

### US-032 — Demander une correction
**Priorité** : Must · **Cahier** : VAL-007 · **Règles** : RG-085 · **Politique** : POL-014
**En tant que** validateur **je veux** retourner un document avec un motif **afin que** la déposante le corrige.
**Contrats** : `requestDocumentCorrection` · `workflow.correction-requested.v1`
**Critères d'acceptation**
- Étant donné un document en attente, quand Yao demande une correction avec le motif « Résumé en français manquant page 2 », alors l'état devient « En correction », la déposante est notifiée avec le motif et peut à nouveau modifier.
- Étant donné un motif de moins de 10 caractères, alors la demande est refusée (`422`).

### US-033 — Corriger et resoumettre
**Priorité** : Must · **Cahier** : VAL-007 · **Règles** : RG-065, RG-086 · **Politique** : POL-011, POL-013
**En tant que** déposante **je veux** corriger mon dossier et le resoumettre **afin qu'**il soit validé.
**Contrats** : `updateDocument`, `submitDocument`
**Critères d'acceptation**
- Étant donné un document retourné par le niveau 2, quand elle resoumet sans changer le fichier principal, alors il revient directement au niveau 2.
- Étant donné un document retourné par le niveau 2, quand elle remplace le fichier principal puis resoumet, alors il repart au niveau 1.

### US-034 — Rejeter un document
**Priorité** : Must · **Cahier** : VAL-006 · **Règles** : RG-085 · **Politique** : POL-014
**En tant que** validateur **je veux** rejeter définitivement un dépôt non recevable **afin qu'**il ne soit jamais publié.
**Contrats** : `rejectDocument` · `workflow.document-rejected.v1`
**Critères d'acceptation**
- Étant donné un document en attente, quand Yao le rejette avec motif, alors il passe « Rejeté », n'est plus modifiable ni soumissible, et la déposante est notifiée du motif.
- Étant donné un document rejeté, alors il n'apparaît jamais sur le portail ni dans l'API publique.

### US-035 — Valider sur plusieurs niveaux
**Priorité** : Should · **Cahier** : VAL-011 · **Règles** : RG-006, RG-082 · **Politique** : POL-014, POL-015
**En tant qu'**administrateur d'établissement **je veux** un circuit à plusieurs niveaux (encadrant, département, bibliothèque) **afin de** respecter l'organisation de mon établissement.
**Contrats** : `updateInstitutionSettings`, `validateDocument`
**Critères d'acceptation**
- Étant donné un circuit à trois niveaux, quand le document est validé au niveau 1 puis 2 puis 3, alors chaque décision est historisée avec son niveau et seul le niveau 3 déclenche la publication.
- Étant donné un validateur de niveau 3, alors il ne voit pas les documents encore au niveau 1 ou 2.

## 6. User stories — droits de diffusion

### US-045 — Définir la politique de diffusion
**Priorité** : Must · **Cahier** : ACC-001 à ACC-004, ACC-008, USR-006 · **Règles** : RG-095 à RG-098 · **Politique** : POL-020
**En tant que** responsable de bibliothèque **je veux** définir qui peut voir la fiche, consulter et télécharger le document **afin de** respecter les droits de l'auteur.
**Contrats** : `getAccessPolicy`, `updateAccessPolicy` · `rights.policy-changed.v1`
**Critères d'acceptation**
- Étant donné un téléchargement `authenticated` avec une consultation `institution`, quand elle enregistre, alors l'enregistrement est refusé (`rights.download-less-restrictive`).
- Étant donné un document publié `public`, quand elle restreint la consultation à `institution`, alors un visiteur anonyme ne peut plus le lire dans la minute et ses extraits disparaissent de la recherche.
- Étant donné un document `institution` sans autorisation, quand elle l'élargit à `public`, alors l'action est refusée (`rights.authorization-required`).
- Étant donné la déposante sur un document en attente de validation, quand elle tente de modifier la diffusion, alors l'action est refusée.

### US-046 — Enregistrer une autorisation de diffusion
**Priorité** : Must · **Cahier** : ACC-006, QUA-014 · **Règles** : RG-097 · **Politique** : POL-022 (lecture POL-023)
**En tant que** déposante **je veux** joindre mon autorisation de diffusion signée **afin que** mon mémoire puisse être diffusé publiquement.
**Contrats** : `uploadDiffusionAuthorization`, `listDiffusionAuthorizations`
**Critères d'acceptation**
- Étant donné une autorisation signée accordant `public` sous licence CC BY-NC-ND, quand elle l'enregistre, alors le niveau `public` et cette licence deviennent sélectionnables.
- Étant donné un lecteur sans droit de gestion, alors il n'a jamais accès à la pièce signée.

### US-047 — Appliquer une licence
**Priorité** : Should · **Cahier** : ACC-007 · **Règles** : RG-101 · **Politique** : POL-020
**En tant que** responsable de bibliothèque **je veux** associer une licence au document **afin que** les lecteurs connaissent les conditions de réutilisation.
**Contrats** : `listLicenses`, `updateAccessPolicy`
**Critères d'acceptation**
- Étant donné un document `public` sans licence, alors la politique est refusée (`422`).
- Étant donné une licence CC BY sur la fiche, alors le portail affiche le libellé et le lien vers la licence.

### US-048 — Placer un document sous embargo
**Priorité** : Must · **Cahier** : ACC-005 · **Règles** : RG-099 · **Politique** : POL-020
**En tant que** doctorant (proposition) ou responsable de bibliothèque **je veux** placer ma thèse sous embargo jusqu'au dépôt de brevet **afin de** protéger les résultats.
**Contrats** : `updateAccessPolicy`
**Critères d'acceptation**
- Étant donné un embargo de 3 ans pour motif « brevet », quand la thèse est validée, alors la fiche est publique avec la mention « sous embargo jusqu'au … » et le contenu est inaccessible à tous hors gestion.
- Étant donné un embargo de 7 ans (maximum 5), alors il est refusé.
- Étant donné un embargo en cours, quand la responsable le prolonge avec motif, alors la nouvelle date est historisée.

### US-049 — Lever automatiquement un embargo
**Priorité** : Must · **Cahier** : ACC-005, NOT-004 · **Règles** : RG-100 · **Politique** : système
**En tant que** déposant **je veux** que mon document soit publié automatiquement à la fin de l'embargo **afin de** ne pas avoir à le redemander.
**Contrats** : tâche planifiée · `rights.embargo-expired.v1`, `workflow.document-published.v1`
**Critères d'acceptation**
- Étant donné un embargo se terminant dans 30 jours, alors le déposant et la bibliothèque reçoivent un avis.
- Étant donné un embargo échu ce jour, après le traitement de 01:00 UTC, alors le document est publié selon sa politique et le déposant est notifié.

### US-050 — Inviter des personnes à consulter un document restreint
**Priorité** : Must · **Cahier** : ACC-004 · **Règles** : RG-102 · **Politique** : POL-021
**En tant que** responsable de bibliothèque **je veux** inviter nommément un membre de jury extérieur **afin qu'**il consulte un document réservé.
**Contrats** : `listGuestGrants`, `createGuestGrant`, `revokeGuestGrant` · `rights.guest-granted.v1`
**Critères d'acceptation**
- Étant donné un document `guests`, quand elle invite `expert@univ-xyz.fr` jusqu'au 31/12/2027 sans téléchargement, alors l'invité reçoit un courriel et, une fois connecté avec ce courriel vérifié, peut lire le document mais pas le télécharger.
- Étant donné une invitation révoquée ou échue, alors l'invité n'a plus accès.
- Étant donné une invitation sans date de fin ou à plus d'un an, alors elle est refusée.

### US-051 — Retirer un document publié
**Priorité** : Must · **Cahier** : ACC-009 · **Règles** : RG-089 · **Politique** : POL-016
**En tant que** responsable de bibliothèque **je veux** retirer temporairement ou définitivement un document **afin de** répondre à une demande justifiée (auteur, ayant droit, décision de justice).
**Contrats** : `withdrawDocument` · `workflow.document-withdrawn.v1`
**Critères d'acceptation**
- Étant donné un retrait temporaire sans masquage de fiche, alors la fiche affiche « contenu retiré », le contenu est inaccessible et le texte intégral n'est plus cherchable sous 2 minutes.
- Étant donné un retrait définitif avec fiche masquée, alors le permalien renvoie « document retiré » (`410`) et la fiche disparaît de la recherche.
- Étant donné un retrait sans motif, alors il est refusé.

### US-052 — Remettre en ligne un document retiré
**Priorité** : Must · **Cahier** : ACC-009 · **Règles** : RG-089 · **Politique** : POL-016
**En tant que** responsable de bibliothèque **je veux** remettre en ligne un document retiré temporairement **afin de** rétablir sa diffusion.
**Contrats** : `republishDocument` · `workflow.document-published.v1`
**Critères d'acceptation**
- Étant donné un retrait temporaire, quand elle remet en ligne avec motif, alors le document est de nouveau publié et indexé.
- Étant donné un retrait définitif, alors la remise en ligne est refusée (`409`).
