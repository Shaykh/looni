# PNMT-CI — Spécifications fonctionnelles : Pilotage, notifications et préservation

> Version 0.1 · 2026-12-24 · Statut : **à valider (Gate 3)** · Chapeau : `PNMT-CI-Specifications-Fonctionnelles.md`
> Règles RG-240 à RG-289 · User stories US-095 à US-119 · Modules : Reporting, Audit, Notification, Preservation

## 1. Règles de gestion

### 1.1 Pilotage et administration

| RG | Règle |
|---|---|
| RG-240 | **Tableau de bord national** : nombre de documents (total, par état), publiés, en attente de validation, numérisés, pages numérisées ; répartitions par établissement, discipline, type, année ; activité de numérisation par prestataire (livrés, acceptés, rejetés, pages) ; délai moyen de validation. Données rafraîchies en **15 minutes** au plus ; date de mise à jour affichée. |
| RG-241 | **Tableau de bord d'établissement** : mêmes indicateurs restreints à la portée de l'utilisateur, plus la liste des documents en attente par niveau et leur ancienneté. |
| RG-242 | Filtres communs : période (années de soutenance/publication ou dates de dépôt), type, unité. |
| RG-243 | **Exports** Excel et PDF des tableaux de bord avec les filtres appliqués, la date de génération et l'auteur ; aucune donnée personnelle (l'activité de numérisation est présentée par entreprise). |
| RG-244 | **Export des métadonnées** (Dublin Core XML, CSV, XML) : documents publiés et champs publiables par défaut ; tous états et tous champs pour `national-admin` ; traitement asynchrone, fichier disponible 7 jours, lien notifié. |
| RG-245 | **Rapport périodique** (Could) : chaque 1er du mois, synthèse PDF du mois écoulé envoyée aux administrateurs (national et établissements). |
| RG-246 | **Journal d'audit** : événements de `PNMT-CI-Securite.md` §10, non modifiable, filtrable (période, acteur, action, ressource), exportable en CSV ; 1 an en ligne, 5 ans en archive (à valider). |
| RG-247 | **Paramètres généraux** (`national-admin`) : message de maintenance, taille maximale d'upload, types de fichiers principaux acceptés, inscription libre activée, filigrane, durée maximale d'embargo, publication de la mention, taux d'échantillonnage du contrôle qualité, seuil de rejet de livraison, rétention de l'audit. Chaque modification est auditée. |

### 1.2 Notifications

| RG | Règle |
|---|---|
| RG-250 | Matrice des notifications (V1 : courriel) — voir §1.4. |
| RG-251 | Les courriels sont en français, envoyés depuis une adresse de la plateforme, contiennent un lien vers l'élément concerné et, pour les décisions sur un dépôt, le **motif** destiné au déposant ; jamais de pièce jointe ni de contenu de document. |
| RG-252 | Notifications **obligatoires** (non désactivables) : décisions sur ses propres dépôts, sécurité du compte, invitations, affiliation, expiration de compte prestataire. Les autres (rappels, files de validation, rapports) sont désactivables dans le profil. |
| RG-253 | Regroupement : les notifications de file (« nouveaux documents à valider ») sont regroupées en un **résumé quotidien** à 07:00 (heure d'Abidjan) au-delà de 5 par jour pour un même destinataire. |
| RG-254 | Notifications dans la plateforme (Could) : mêmes événements, centre de notifications avec lu / non lu, conservées 90 jours. |

### 1.3 Préservation

| RG | Règle |
|---|---|
| RG-260 | **Scellement** : à la validation du dernier niveau, la copie maîtresse est écrite en stockage **non modifiable** (WORM, rétention de très longue durée) ; avant validation, elle est conservée en zone de transit modifiable (permet la suppression des brouillons et des rejets). |
| RG-261 | **Empreinte** SHA-256 calculée à l'ingestion, vérifiée à chaque copie (transit → scellé → réplique) et **périodiquement** : cycle complet du fonds chaque trimestre + tout fichier scellé depuis moins de 7 jours. |
| RG-262 | **Anomalie d'intégrité** (empreinte différente, objet manquant, réplique divergente) : alerte critique immédiate aux administrateurs nationaux et à l'exploitation ; la consultation est servie depuis la copie saine si elle existe ; la restauration est déclenchée par un humain et journalisée (REC-010). |
| RG-263 | **Sauvegardes** selon le DAT §17 ; **test de restauration trimestriel** en préproduction avec procès-verbal (QUA-012, REC-012). |
| RG-264 | **Copie sur un site distinct** : réplication continue des copies maîtresses, de diffusion et des sauvegardes de bases vers le site secondaire (ARC-004). |
| RG-265 | **Métadonnées de préservation** (principes OAIS, ARC-006, ARC-010) : pour chaque fichier, événements datés (ingestion, conversion PDF/A, validation de format, scellement, contrôle d'intégrité, réplication, migration de format, restauration) avec agent et résultat. |
| RG-266 | **Formats** acceptés en copie maîtresse : PDF/A-2b, PDF (si conversion impossible, signalé), TIFF ; rapport annuel des formats du fonds ; une migration de format (ARC-008) crée une nouvelle copie maîtresse, l'ancienne étant conservée. |
| RG-267 | Le **journal des opérations d'archivage** (ARC-009) est consultable par les administrateurs nationaux et exportable. |
| RG-268 | **Retraitement du texte** (ADR-001) : un administrateur national peut relancer l'extraction de texte sur une sélection (lot, établissement, période, confiance moyenne inférieure à un seuil) ; les nouvelles extractions sont créées comme candidates ou activées selon le choix, et le résultat est comparé avant bascule. |

### 1.4 Matrice des notifications (RG-250)

| Événement | Destinataires | Obligatoire | Gabarit |
|---|---|---|---|
| Document soumis / passé à un nouveau niveau | Personnes habilitées pour le niveau (encadrant ou validateurs de la portée) | Non (résumé quotidien RG-253) | `workflow.to-review` |
| Demande de correction (ou avis défavorable) | Déposant | Oui | `workflow.correction-requested` |
| Document validé | Déposant | Oui | `workflow.validated` |
| Document publié | Déposant, auteurs reliés à un compte | Oui | `workflow.published` |
| Document rejeté | Déposant | Oui | `workflow.rejected` |
| Document retiré / remis en ligne | Déposant, auteurs reliés | Oui | `workflow.withdrawn`, `workflow.republished` |
| Rappel de validation (RG-091) | Personnes habilitées pour le niveau | Non | `workflow.reminder` |
| Embargo expirant dans 30 jours / levé | Déposant, `library-manager` de la portée | Oui (déposant) | `rights.embargo-expiring`, `rights.embargo-lifted` |
| Invitation à consulter | Invité (courriel de l'invitation) | Oui | `rights.guest-invited` |
| Fichier rejeté (dépôt) | Déposant | Oui | `ingestion.file-rejected` |
| Demande d'affiliation | `institution-admin` de l'établissement | Non | `access.affiliation-requested` |
| Décision d'affiliation / échéance à 30 jours | Demandeur / titulaire | Oui | `access.affiliation-decided`, `access.affiliation-expiring` |
| Compte prestataire expirant dans 30 jours (RG-023, décision du 2026-12-28) | Titulaire | Oui | `access.provider-account-expiring` |
| Rôle attribué / révoqué (à l'échéance : le courriel indique la date de fin, même ancienne ou pour un compte désactivé ; décision du 2026-12-28) / à confirmer (revue) | Titulaire / `institution-admin` | Oui | `access.role-changed`, `access.review-due` |
| Lot ouvert / livraison rejetée / items rejetés | Prestataire affecté | Oui | `digitization.batch-opened`, `digitization.items-rejected` |
| Livraison reçue | `library-manager` du lot | Non | `digitization.delivery-received` |
| Anomalie d'intégrité | `national-admin`, exploitation | Oui | `preservation.integrity-failed` |
| Export prêt | Demandeur | Oui | `reporting.export-ready` |
| Brouillon inactif (RG-069) | Créateur | Oui | `catalog.draft-expiring` |

## 2. User stories

### US-095 — Consulter le tableau de bord national
**Priorité** : Must (répartitions et activité : Should) · **Cahier** : ADM-001, ADM-003 à ADM-008 · **Règles** : RG-240, RG-242 · **Politique** : POL-050
**En tant qu'**administratrice nationale **je veux** un tableau de bord consolidé **afin de** piloter la constitution de la bibliothèque nationale.
**Contrats** : `getNationalDashboard`
**Critères d'acceptation**
- Étant donné des documents dans plusieurs établissements, alors le tableau de bord affiche les totaux et les répartitions par établissement, discipline, type et année, avec la date de mise à jour (REC-011).
- Étant donné un document publié il y a 10 minutes, alors il est compté au plus tard 15 minutes après sa publication.
- Étant donné un administrateur d'établissement, alors l'accès au tableau national est refusé.

### US-096 — Consulter le tableau de bord de mon établissement
**Priorité** : Must · **Cahier** : ADM-002, ETB-007 · **Règles** : RG-241, RG-242 · **Politique** : POL-051
**En tant qu'**administrateur d'établissement ou responsable de bibliothèque **je veux** les indicateurs de mon établissement **afin de** suivre l'activité documentaire.
**Contrats** : `getInstitutionDashboard`
**Critères d'acceptation**
- Étant donné un responsable de bibliothèque de l'UAO, alors il voit les indicateurs de l'UAO uniquement et la liste des documents en attente par niveau avec leur ancienneté.
- Étant donné l'identifiant d'un autre établissement, alors l'accès est refusé.

### US-097 — Exporter les statistiques
**Priorité** : Should · **Cahier** : ADM-009 · **Règles** : RG-243 · **Politique** : POL-051 (national : POL-050)
**En tant qu'**administrateur **je veux** exporter les indicateurs en Excel ou PDF **afin de** les intégrer à mes rapports.
**Contrats** : `exportStatistics`
**Critères d'acceptation**
- Étant donné des filtres (2020-2025, mémoires de Master), alors l'export Excel contient les mêmes chiffres que l'écran, avec les filtres et la date de génération en en-tête.

### US-098 — Exporter les métadonnées
**Priorité** : Should · **Cahier** : QUA-015, INT-002, INT-006 · **Règles** : RG-244, RG-055 · **Politique** : POL-051 (national : POL-050)
**En tant que** responsable de bibliothèque **je veux** exporter les métadonnées de mon fonds en Dublin Core, CSV ou XML **afin de** les réutiliser dans d'autres catalogues.
**Contrats** : `exportMetadata` · commande `reporting.export.v1`
**Critères d'acceptation**
- Étant donné un export Dublin Core de l'UAO, alors le fichier, valide au schéma `oai_dc`, contient les documents publiés de l'UAO sans note ni mention, et le lien est notifié.
- Étant donné un export par un administrateur national, alors il peut inclure tous les états.

### US-099 — Gérer les paramètres généraux
**Priorité** : Must · **Cahier** : ADM-010 · **Règles** : RG-247 · **Politique** : POL-006
**En tant qu'**administratrice nationale **je veux** régler les paramètres de la plateforme **afin de** l'adapter sans développement.
**Contrats** : `getPlatformSettings`, `updatePlatformSettings`
**Critères d'acceptation**
- Étant donné l'activation d'un message de maintenance, alors il s'affiche en bandeau sur le portail et le back-office.
- Étant donné la désactivation de l'inscription libre, alors le lien « Créer un compte » disparaît et l'inscription Keycloak est refusée.
- Étant donné une modification, alors elle apparaît au journal d'audit avec les valeurs avant/après.

### US-100 — Consulter le journal d'audit
**Priorité** : Must · **Cahier** : ADM-011, USR-009, QUA-011 · **Règles** : RG-026, RG-246 · **Politique** : POL-005
**En tant qu'**administrateur **je veux** consulter l'historique des connexions et actions sensibles **afin de** détecter les abus et répondre aux contrôles.
**Contrats** : `listAuditEntries`
**Critères d'acceptation**
- Étant donné un changement de rôle, une validation et un téléchargement restreint, alors chacun apparaît avec acteur, date, action, ressource, adresse IP et résultat.
- Étant donné un administrateur d'établissement, alors il ne voit que les entrées de sa portée.
- Étant donné une tentative de modification d'une entrée (même par un administrateur national), alors aucune fonction ne le permet.

### US-101 — Recevoir les notifications du circuit documentaire
**Priorité** : Should · **Cahier** : NOT-001, NOT-002, NOT-003, NOT-005, VAL-009 · **Règles** : RG-250 à RG-253 · **Politique** : système
**En tant que** déposante ou validateur **je veux** être prévenu par courriel des étapes qui me concernent **afin d'**agir sans surveiller la plateforme.
**Contrats** : événements `workflow.*`, commande `notification.send.v1`
**Critères d'acceptation**
- Étant donné une demande de correction, alors la déposante reçoit en quelques minutes un courriel en français contenant le motif et le lien vers son dépôt.
- Étant donné 12 documents soumis dans la journée pour un même validateur, alors il reçoit un résumé quotidien au lieu de 12 courriels.
- Étant donné la désactivation des rappels dans son profil, alors il ne reçoit plus de rappel mais reçoit toujours les décisions sur ses propres dépôts.

### US-102 — Être notifié de l'expiration d'un embargo
**Priorité** : Should · **Cahier** : NOT-004 · **Règles** : RG-100, RG-250 · **Politique** : système
**En tant que** déposant ou responsable de bibliothèque **je veux** être prévenu avant et à la levée d'un embargo **afin de** pouvoir le prolonger si nécessaire.
**Contrats** : `rights.embargo-expired.v1`, commande `notification.send.v1`
**Critères d'acceptation**
- Étant donné un embargo se terminant dans 30 jours, alors le déposant et la bibliothèque reçoivent un avis ; à la levée, un second avis confirme la publication.

### US-103 — Consulter mes notifications dans la plateforme
**Priorité** : Could · **Cahier** : NOT-006 · **Règles** : RG-254 · **Politique** : POL-034
**En tant qu'**utilisateur **je veux** un centre de notifications **afin de** retrouver les messages sans ma messagerie.
**Contrats** : `listMyNotifications`, `markNotificationRead`
**Critères d'acceptation**
- Étant donné 3 notifications non lues, alors l'icône affiche « 3 » ; ouvrir une notification la marque lue et mène à l'élément concerné.

### US-104 — Recevoir un rapport périodique
**Priorité** : Could · **Cahier** : ADM-012 · **Règles** : RG-245 · **Politique** : système
**En tant qu'**administrateur **je veux** recevoir chaque mois une synthèse **afin de** suivre l'évolution sans me connecter.
**Contrats** : commande `reporting.export.v1`, `notification.send.v1`
**Critères d'acceptation**
- Étant donné le 1er du mois, alors chaque administrateur reçoit le PDF de synthèse du mois écoulé pour sa portée.

### US-105 — Suivre l'état de la préservation
**Priorité** : Must · **Cahier** : ARC-001, ARC-003, ARC-004, ARC-006 · **Règles** : RG-261, RG-263, RG-264 · **Politique** : POL-060
**En tant qu'**administratrice nationale **je veux** voir l'état du fonds conservé (volumes, contrôles, réplication, sauvegardes) **afin de** m'assurer de sa pérennité.
**Contrats** : `getPreservationStatus`
**Critères d'acceptation**
- Étant donné l'écran « Préservation », alors il affiche le nombre et le volume des copies maîtresses, la date du dernier cycle complet de contrôle, les alertes ouvertes, le retard de réplication, la date de la dernière sauvegarde réussie de chaque composant et du dernier test de restauration.
- Étant donné une sauvegarde manquée depuis plus de 26 heures, alors l'indicateur est en alerte.

### US-106 — Contrôler l'intégrité des fichiers archivés
**Priorité** : Must · **Cahier** : ARC-002, ARC-007, ARC-009 · **Règles** : RG-261, RG-262, RG-265, RG-267 · **Politique** : POL-060
**En tant qu'**administratrice nationale **je veux** que l'intégrité des fichiers soit vérifiée régulièrement et sur demande **afin de** détecter toute altération.
**Contrats** : `startFixityCheck`, `listIntegrityAlerts` · `preservation.integrity-failed.v1`
**Critères d'acceptation**
- Étant donné une copie maîtresse modifiée hors application (scénario de test en préproduction), quand le contrôle passe, alors une anomalie `checksum_mismatch` est créée et une alerte critique est envoyée (REC-010).
- Étant donné un contrôle lancé sur un établissement, alors son résultat (fichiers contrôlés, anomalies) est consultable et journalisé.
- Étant donné une anomalie, quand la restauration depuis la réplique est effectuée, alors l'anomalie est résolue avec la mention de la restauration et l'événement de préservation est enregistré.

### US-107 — Restaurer une sauvegarde
**Priorité** : Must · **Cahier** : QUA-012, ARC-003 · **Règles** : RG-263 · **Politique** : exploitation (hors application)
**En tant qu'**exploitant **je veux** une procédure de restauration testée **afin de** récupérer données et documents après un incident.
**Contrats** : runbook `realisation/docs/operations/restauration.md`
**Critères d'acceptation**
- Étant donné une sauvegarde de la veille, quand la procédure est jouée en préproduction, alors la base est restaurée à l'instant choisi, un échantillon de 100 copies maîtresses est récupéré depuis le site secondaire avec empreintes conformes, l'index est reconstruit et les tests de fumée passent (REC-012).
- Étant donné le test trimestriel, alors un procès-verbal daté est versé dans le dépôt et la date apparaît dans l'état de préservation.

### US-108 — Migrer un format obsolète
**Priorité** : Should · **Cahier** : ARC-008 · **Règles** : RG-266 · **Politique** : POL-060
**En tant qu'**administratrice nationale **je veux** connaître les formats du fonds et migrer ceux qui deviennent obsolètes **afin de** garantir leur lisibilité future.
**Contrats** : `getPreservationStatus` (répartition des formats) ; migration par procédure d'exploitation
**Critères d'acceptation**
- Étant donné le rapport annuel, alors la répartition des formats des copies maîtresses (PDF/A-2b, PDF, TIFF) est fournie.
- Étant donné une migration, alors une nouvelle copie maîtresse est créée, l'ancienne est conservée et l'événement `format_migration` est enregistré.

### US-109 — Retraiter le texte d'un ensemble de documents
**Priorité** : Should · **Cahier** : NUM-007, INT-009 · **Règles** : RG-268, RG-182 · **Politique** : POL-060
**En tant qu'**administratrice nationale **je veux** relancer l'extraction de texte sur des documents mal océrisés ou avec un nouveau moteur **afin d'**améliorer la recherche sans renumériser.
**Contrats** : `startTextReextraction` · commande `ingestion.reextract-text.v1`, `ingestion.text-extraction-activated.v1`
**Critères d'acceptation**
- Étant donné une sélection « confiance moyenne < 70 % dans l'établissement X », quand le retraitement est lancé en mode candidat, alors de nouvelles extractions sont produites sans changer la recherche, avec un rapport comparatif.
- Étant donné l'activation des candidates, alors la recherche utilise le nouveau texte et l'extraction précédente reste restaurable.
