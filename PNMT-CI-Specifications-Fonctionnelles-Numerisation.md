# PNMT-CI — Spécifications fonctionnelles : Numérisation

> Version 0.1 · 2026-12-24 · Statut : **à valider (Gate 3)** · Chapeau : `PNMT-CI-Specifications-Fonctionnelles.md`
> Règles RG-150 à RG-189 · User stories US-060 à US-074 · Modules : Digitization, Ingestion · Décision C3 (prestataires externes), ADR-001 (extraction de texte)

## 1. Règles de gestion

### 1.1 Lots et items

| RG | Règle |
|---|---|
| RG-150 | Un **lot** appartient à un établissement (ou une unité) ; il porte un libellé, une référence de marché, une échéance et un cahier des charges (résolution minimale, mode couleur, livraison TIFF exigée ou non). États : `draft` → `open` → `in_progress` → `delivered` → `closed` ; `cancelled` depuis `draft` ou `open` sans livraison. |
| RG-151 | Un **item** représente un document physique identifié par une **cote** (ou code-barres) unique dans le lot. Il est rattaché à une fiche existante ou, à défaut, une **fiche minimale** est créée (type, titre, année, auteurs facultatifs ; origine `digitization` ; état `draft`). |
| RG-152 | Un document ne peut figurer que dans **un seul** lot non clos. |
| RG-153 | Le lot est livrable seulement à l'état `open` ou `in_progress` et uniquement par les prestataires **affectés**. Le prestataire ne voit que ses lots, la cote, le titre, le type et le nombre de pages estimé de chaque item. |
| RG-154 | Les items ne peuvent être ajoutés ou retirés qu'en `draft` ou `open` ; un item livré ne peut plus être retiré. 1 000 items au plus par ajout. |

### 1.2 Livraisons

| RG | Règle |
|---|---|
| RG-160 | Une **livraison** comporte un **manifeste CSV** obligatoire (cote ou identifiant d'item, nom de fichier, SHA-256, nombre de pages, format) et les fichiers, déposés par **SFTP** (répertoire du lot) ou téléversés. |
| RG-161 | Formats livrés : **PDF** (obligatoire, un fichier par item) ; **TIFF** une image par page si le lot l'exige (résolution ≥ minimum du lot). Pages illustrées (schémas, cartes, photographies, tableaux) numérisées en **couleur ou niveaux de gris** conformément au cahier des charges ; aucune image n'est altérée par les traitements (NUM-010). |
| RG-162 | **Intégrité du transfert** (NUM-015) : l'empreinte calculée de chaque fichier doit égaler celle du manifeste ; sinon l'item est en erreur `checksum_mismatch`. |
| RG-163 | Erreurs bloquantes par fichier : empreinte incorrecte, virus, format non accepté, item inconnu, fichier manquant, PDF illisible ou sans page. Une erreur sur un item n'empêche pas le traitement des autres. |
| RG-164 | Un item déjà `accepted` ne peut pas être relivré ; un item `rejected` ou en erreur peut l'être (nouvelle livraison). |

### 1.3 Contrôles et acceptation

| RG | Règle |
|---|---|
| RG-170 | **Contrôles automatiques** (NUM-005, NUM-006) sur chaque fichier valide, après OCR : résolution inférieure au minimum (`low_resolution`), pages blanches hors pages de garde (`blank_page`), écart du nombre de pages > 10 % avec l'estimation (`page_count_mismatch`), confiance OCR moyenne < 70 % (`ocr_low_confidence`), orientation incohérente (`wrong_orientation`). Ces anomalies **ne bloquent pas** : elles imposent un contrôle humain. |
| RG-171 | **Contrôle humain** obligatoire pour tout item présentant une anomalie automatique, plus un **échantillon aléatoire** de 10 % (paramétrable) des autres items de la livraison. Les items sans anomalie hors échantillon sont **acceptés automatiquement** quand tous les items contrôlés de la livraison ont été traités. |
| RG-172 | Le contrôle humain enregistre **accepté** ou **rejeté** ; un rejet exige au moins une anomalie codifiée (`missing_pages`, `blank_page`, `unreadable_page`, `low_resolution`, `wrong_orientation`, `page_count_mismatch`, `wrong_document`, `ocr_low_confidence`, `other` + commentaire) avec les numéros de pages concernés. Le prestataire voit les rejets et leurs motifs. |
| RG-173 | Si plus de **20 %** des items contrôlés d'une livraison sont rejetés, la livraison entière est marquée `rejected` et tous ses items doivent être relivrés (paramétrable, à aligner sur le marché). |
| RG-174 | Item **accepté** : le PDF/A produit devient le **fichier principal** de la fiche ; la copie maîtresse (PDF/A ou TIFF livrés) est conservée en zone de transit jusqu'au scellement (RG-260) ; la fiche reste en `draft` pour complétion des métadonnées par la bibliothèque, puis suit le circuit de validation standard. |
| RG-175 | Un lot passe `delivered` quand tous ses items sont livrés, et ne peut être **clos** que si tous ses items sont `accepted` ou explicitement **abandonnés** (motif obligatoire, ex. document introuvable). |
| RG-176 | Les indicateurs par prestataire (items livrés, acceptés, rejetés, taux de rejet, pages, délais) sont calculés en continu (ADM-008). |

### 1.4 Texte extrait

| RG | Règle |
|---|---|
| RG-180 | L'OCR est appliqué en français et anglais (ADR-001) ; le texte extrait alimente la recherche plein texte (NUM-008) et la couche texte du PDF de diffusion. |
| RG-181 | **Correction manuelle** (NUM-009) par un `library-manager` : page par page, sur le texte extrait ; la correction crée une nouvelle extraction (`engine = manual-correction`) qui devient active pour la recherche. En V1, la couche texte du PDF n'est **pas** régénérée (limite assumée). |
| RG-182 | Toute extraction est tracée (moteur, version, date, auteur pour une correction) et réversible (ADR-001). |

## 2. User stories

### US-060 — Créer un lot de numérisation
**Priorité** : Must · **Cahier** : NUM-001, NUM-013 · **Règles** : RG-150 · **Politique** : POL-040
**En tant que** responsable de bibliothèque **je veux** créer un lot avec son cahier des charges **afin d'**organiser la numérisation de mes archives.
**Contrats** : `createDigitizationBatch` · `digitization.batch-created.v1`
**Critères d'acceptation**
- Étant donné l'UAO dans sa portée, quand Mariam crée le lot « Mémoires de géographie 1980-1995 », 300 dpi, niveaux de gris, sans TIFF, échéance 30/06, alors le lot est créé à l'état `draft`.
- Étant donné une unité hors de sa portée, alors la création est refusée.

### US-061 — Ajouter des documents physiques au lot
**Priorité** : Must · **Cahier** : NUM-001, NUM-002, NUM-013 · **Règles** : RG-151, RG-152, RG-154 · **Politique** : POL-040
**En tant que** responsable de bibliothèque **je veux** ajouter les documents à numériser, saisis ou importés depuis un tableur **afin de** préparer l'enlèvement.
**Contrats** : `addBatchItems` · `catalog.document-created.v1`
**Critères d'acceptation**
- Étant donné 250 items avec cote, titre, type et année, quand elle les ajoute, alors 250 fiches minimales `draft` (origine `digitization`) sont créées avec leur identifiant PNMT, et le bordereau du lot (liste des cotes et identifiants) est imprimable.
- Étant donné une cote déjà présente dans le lot, alors l'item est refusé.
- Étant donné un document déjà dans un autre lot non clos, alors l'item est refusé.

### US-062 — Affecter et ouvrir un lot
**Priorité** : Must · **Cahier** : NUM-003 · **Règles** : RG-150, RG-153 · **Politique** : POL-040
**En tant que** responsable de bibliothèque **je veux** affecter le lot à un prestataire et l'ouvrir **afin qu'**il puisse livrer.
**Contrats** : `updateDigitizationBatch` · notification au prestataire
**Critères d'acceptation**
- Étant donné un lot `draft` avec items, quand elle l'affecte à NumériScan et l'ouvre, alors le prestataire voit le lot, ses items et le répertoire SFTP à utiliser.
- Étant donné un lot sans item, alors l'ouverture est refusée.

### US-063 — Livrer les numérisations
**Priorité** : Must · **Cahier** : NUM-003, NUM-004, NUM-007, NUM-010, NUM-011, NUM-015 · **Règles** : RG-160 à RG-164, RG-180 · **Politique** : POL-041
**En tant que** prestataire **je veux** déposer mes fichiers et déclarer la livraison avec son manifeste **afin qu'**ils soient contrôlés et intégrés.
**Contrats** : `createDelivery`, `listDeliveries` · `digitization.delivery-received.v1`, `ingestion.file-ready.v1`, `ingestion.file-rejected.v1`
**Critères d'acceptation**
- Étant donné 100 PDF déposés en SFTP et un manifeste correct, quand NumériScan déclare la livraison, alors les 100 fichiers sont contrôlés, océrisés et convertis en PDF/A ; les items passent `quality_check` ou `accepted` (RG-171) (REC-003, REC-004).
- Étant donné un fichier dont l'empreinte diffère du manifeste, alors cet item est en erreur `checksum_mismatch` et les 99 autres poursuivent.
- Étant donné un lot qui ne lui est pas affecté, alors la déclaration est refusée (`batch.not-assigned`).
- Étant donné un lot clos, alors la déclaration est refusée (`batch.closed`).
- Étant donné un mémoire comportant des cartes en couleur, alors les images sont conservées à l'identique dans la copie maîtresse et la copie de diffusion.

### US-064 — Consulter le résultat des contrôles automatiques
**Priorité** : Must (pages manquantes ou illisibles : Should) · **Cahier** : NUM-005, NUM-006 · **Règles** : RG-170 · **Politique** : POL-043
**En tant que** responsable de bibliothèque ou prestataire **je veux** voir les anomalies détectées automatiquement **afin de** cibler les contrôles et les reprises.
**Contrats** : `getDigitizationBatch`, `listDeliveries`
**Critères d'acceptation**
- Étant donné un PDF dont 3 pages sont blanches au milieu du document, alors l'item affiche l'anomalie `blank_page` avec les numéros de page.
- Étant donné un PDF de 80 pages pour 120 estimées, alors l'anomalie `page_count_mismatch` est affichée.

### US-065 — Contrôler la qualité d'un item
**Priorité** : Must · **Cahier** : NUM-005, NUM-006 · **Règles** : RG-171 à RG-173 · **Politique** : POL-042
**En tant que** responsable de bibliothèque **je veux** examiner un document numérisé page par page et l'accepter ou le rejeter **afin de** garantir la qualité du fonds.
**Contrats** : `recordQualityCheck` · `digitization.item-accepted.v1`, `digitization.item-rejected.v1`
**Critères d'acceptation**
- Étant donné un item en `quality_check`, quand Mariam l'ouvre, alors elle voit les miniatures, la visionneuse et les anomalies automatiques.
- Étant donné un rejet avec `missing_pages` pages 45-46, alors l'item passe `rejected` et le prestataire voit le motif et les pages.
- Étant donné un rejet sans anomalie codifiée, alors il est refusé.
- Étant donné 25 % des items contrôlés d'une livraison rejetés, alors la livraison est marquée `rejected` (RG-173).

### US-066 — Compléter et envoyer en validation un document numérisé
**Priorité** : Must · **Cahier** : NUM-002 · **Règles** : RG-174, RG-051 · **Politique** : POL-011, POL-013
**En tant que** responsable de bibliothèque **je veux** compléter la fiche d'un document numérisé accepté **afin qu'**il suive le circuit de validation.
**Contrats** : `updateDocument`, `submitDocument`
**Critères d'acceptation**
- Étant donné un item accepté, alors la fiche correspondante a son fichier principal prêt et apparaît dans la liste « Documents numérisés à compléter ».
- Étant donné la fiche complétée, quand elle la soumet, alors elle suit le circuit de l'établissement comme un dépôt.

### US-067 — Suivre l'avancement de la numérisation
**Priorité** : Must · **Cahier** : NUM-012, ADM-008 · **Règles** : RG-176 · **Politique** : POL-043
**En tant que** responsable de bibliothèque **je veux** suivre l'avancement de chaque lot **afin de** piloter le marché et les délais.
**Contrats** : `listDigitizationBatches`, `getDigitizationBatch`
**Critères d'acceptation**
- Étant donné un lot de 250 items, alors elle voit les compteurs à livrer, livrés, en contrôle, acceptés, rejetés et le nombre de pages numérisées, ainsi que l'échéance.
- Étant donné un lot en retard sur son échéance, alors il est signalé.

### US-068 — Corriger le texte OCR d'une page
**Priorité** : Should · **Cahier** : NUM-009 · **Règles** : RG-181, RG-182 · **Politique** : POL-011
**En tant que** responsable de bibliothèque **je veux** corriger le texte reconnu d'une page mal océrisée **afin d'**améliorer la recherche.
**Contrats** : `getPageText`, `correctPageText` · `ingestion.text-extraction-activated.v1`
**Critères d'acceptation**
- Étant donné une page dont le texte extrait est erroné, quand elle saisit la correction et enregistre, alors une recherche sur un mot corrigé retrouve le document dans les 2 minutes.
- Étant donné la correction, alors l'historique de l'extraction indique l'auteur et la date, et l'extraction précédente reste restaurable.

### US-069 — Clore un lot
**Priorité** : Must · **Cahier** : NUM-012 · **Règles** : RG-175 · **Politique** : POL-040
**En tant que** responsable de bibliothèque **je veux** clore un lot terminé **afin de** solder la prestation.
**Contrats** : `updateDigitizationBatch`
**Critères d'acceptation**
- Étant donné un lot dont 2 items ne sont ni acceptés ni abandonnés, alors la clôture est refusée avec la liste de ces items.
- Étant donné un item abandonné avec le motif « document introuvable », puis tous les autres acceptés, alors la clôture est possible et le bilan du lot (acceptés, abandonnés, taux de rejet) est figé.
