# PNMT-CI — Spécifications fonctionnelles : Consultation et valorisation

> Version 0.1 · 2026-12-24 · Statut : **à valider (Gate 3)** · Chapeau : `PNMT-CI-Specifications-Fonctionnelles.md`
> Règles RG-190 à RG-239 · User stories US-075 à US-094 · Modules : Discovery, Rights (décision d'accès), portail public, surface partenaires

## 1. Règles de gestion

### 1.1 Visibilité et accès

| RG | Règle |
|---|---|
| RG-190 | La décision d'accès au contenu suit `PNMT-CI-Securite.md` §4 (ordre d'évaluation) et les règles RG-095 à RG-104. |
| RG-191 | Une **fiche** est visible publiquement si le document est `published`, ou `validated` sous embargo, **et** `record_visibility = public`, **et** il n'est pas retiré avec fiche masquée. Sinon elle est introuvable (`404`) pour qui n'a pas de droit de gestion. |
| RG-192 | Chaque résultat et chaque fiche indiquent à l'utilisateur courant s'il peut **consulter** et **télécharger** et, sinon, pourquoi : connexion requise, réservé à l'établissement, réservé aux invités, sous embargo (avec date de fin), non diffusé. |
| RG-193 | La **visionneuse** n'est ouverte qu'avec le droit de consulter. Sans droit de télécharger, aucun bouton de téléchargement ni d'impression n'est proposé (mesure dissuasive, pas une protection). |
| RG-194 | Les liens d'accès aux fichiers sont temporaires (60 s) et personnels ; ils ne sont jamais publiés dans les pages. |

### 1.2 Recherche

| RG | Règle |
|---|---|
| RG-200 | La recherche libre porte sur le titre, les auteurs, les directeurs, les mots-clés, les résumés et le **texte intégral** ; le texte intégral et les **extraits** ne portent que sur les documents dont l'utilisateur peut consulter le contenu. |
| RG-201 | Insensible à la casse et aux accents ; **expression exacte** entre guillemets ; troncature avec `*` (3 caractères minimum avant) ; opérateurs `ET` implicite, `OU` explicite, exclusion `-mot`. |
| RG-202 | Critères combinables : titre, auteur, directeur, mots-clés, établissement (avec ses unités), discipline (avec ses sous-disciplines), type, années (de/à), langue, « texte intégral seulement ». Combinaison **ET** entre critères, **OU** entre valeurs d'un même critère. |
| RG-203 | Pondération : titre > auteurs, mots-clés > résumés > texte intégral. |
| RG-204 | Tri : pertinence (défaut), année décroissante ou croissante, titre, date de publication. |
| RG-205 | Facettes avec compteurs : type, établissement, discipline, année (par tranches de 5 ans puis années), langue, « consultable par moi ». |
| RG-206 | Pagination : 20 résultats par défaut, 100 au plus ; au-delà de 10 000 résultats, l'utilisateur est invité à affiner. |
| RG-207 | **Suggestions** dès 2 caractères : titres, auteurs, mots-clés, disciplines, issus des fiches publiques uniquement ; 10 au plus. |
| RG-208 | **Documents similaires** (V1, sans IA) : disciplines communes, mots-clés communs, même établissement, années proches ; 6 au plus, fiches publiques uniquement. |
| RG-209 | **Interface multilingue** (Could) : français en V1, textes externalisés pour l'ajout de l'anglais ; les métadonnées s'affichent dans leur langue de saisie. |

### 1.3 Valorisation

| RG | Règle |
|---|---|
| RG-215 | **Permalien** stable `https://<domaine>/d/{pnmtId}`, jamais modifié ; redirige vers la version publiée courante. |
| RG-216 | **Citation** générée aux formats APA, ISO 690, BibTeX, RIS à partir des métadonnées publiées et du permalien. |
| RG-217 | **Partage** : copie du lien, courriel, liens de partage vers les réseaux sociaux **sans script tiers** (simples URL). |
| RG-218 | **Référencement** : seules les fiches publiques sont exposées aux moteurs (plan de site, métadonnées Highwire Press / Google Scholar, données structurées) ; l'URL du PDF n'est exposée que si le téléchargement est `public`. Les pages de gestion et les contenus restreints sont exclus (`robots`, en-têtes `noindex`). |
| RG-219 | **Derniers travaux** : les 12 derniers documents publiés à fiche publique (filtrables par établissement). |
| RG-220 | **Plus consultés** (Could) : compteur **anonyme** des consultations de fiche et de contenu sur 30 jours glissants, robots exclus ; aucun suivi individuel. |
| RG-221 | **Navigation par université** : arbre des établissements actifs puis de leurs unités, avec le nombre de documents publiés ; **par discipline** : arbre des disciplines actives avec compteurs. Une branche à 0 document est affichée mais non cliquable. |
| RG-222 | **Statistiques publiques** : nombre de documents publiés, d'établissements, répartition par type, établissement, discipline et année ; jamais de donnée personnelle ni de donnée sur les documents non publiés. |

### 1.4 Partenaires

| RG | Règle |
|---|---|
| RG-230 | Accès partenaire par client OAuth (client credentials) créé par l'administration nationale, avec scopes `partners.read` (fiches) et, sur décision, `partners.content` (contenus publics). |
| RG-231 | Seules les fiches publiques sont exposées ; les contenus seulement si `download_level = public`. Champs non publiables (RG-055) exclus. |
| RG-232 | Quotas par défaut : 10 requêtes/s et 100 000 requêtes/jour par client ; dépassement → `429`. |
| RG-233 | Moissonnage incrémental par date de modification et curseur ; les fiches retirées ou masquées sont signalées comme supprimées. Format JSON ou Dublin Core XML (`oai_dc`). OAI-PMH en V1.x. |

## 2. User stories

### US-075 — Rechercher par critères
**Priorité** : Must (directeur : Should) · **Cahier** : SRC-001 à SRC-007, SRC-009 · **Règles** : RG-201 à RG-203 · **Politique** : POL-030
**En tant que** chercheur **je veux** rechercher par titre, auteur, université, discipline, année, directeur et mots-clés, en combinant les critères, **afin de** trouver les travaux pertinents.
**Contrats** : `searchDocuments`
**Critères d'acceptation**
- Étant donné 3 documents publiés de l'auteur « Koné Aminata », quand on recherche l'auteur « kone aminata », alors les 3 sont retournés (REC-005).
- Étant donné les critères discipline « Géographie » et années 1990-1999, alors seuls les documents de géographie (et sous-disciplines) soutenus entre 1990 et 1999 sont retournés.
- Étant donné deux établissements cochés, alors les documents de l'un **ou** l'autre sont retournés.
- Étant donné un document en attente de validation, alors il n'apparaît jamais dans les résultats publics.

### US-076 — Rechercher dans le texte intégral
**Priorité** : Must · **Cahier** : SRC-008, NUM-008 · **Règles** : RG-200, RG-201 · **Politique** : POL-030
**En tant que** chercheur **je veux** retrouver une expression présente dans le contenu des documents, y compris numérisés, **afin de** trouver des travaux que leurs métadonnées ne décrivent pas.
**Contrats** : `searchDocuments` (`q`, `fullTextOnly`)
**Critères d'acceptation**
- Étant donné un mémoire numérisé contenant « cultures maraîchères à Korhogo » page 37, quand on recherche `"cultures maraicheres a Korhogo"`, alors le document est retourné avec un extrait surligné (REC-006).
- Étant donné le même document en consultation `institution` et un visiteur anonyme, alors la recherche plein texte **ne retourne pas** le document par son contenu et n'affiche aucun extrait.
- Étant donné un utilisateur affilié à l'établissement, alors le document est retourné avec son extrait.

### US-077 — Filtrer et trier les résultats
**Priorité** : Must · **Cahier** : SRC-010 · **Règles** : RG-204 à RG-206 · **Politique** : POL-030
**En tant qu'**utilisateur **je veux** filtrer par facettes et trier les résultats **afin d'**affiner rapidement.
**Contrats** : `searchDocuments`
**Critères d'acceptation**
- Étant donné une recherche, alors les facettes type, établissement, discipline, année, langue et « consultable par moi » s'affichent avec leurs compteurs ; cocher une facette met à jour résultats et compteurs.
- Étant donné le tri « année décroissante », alors les résultats sont ordonnés par année de soutenance ou de publication décroissante.
- Étant donné 25 000 résultats, alors un message invite à affiner au-delà de la page 500.

### US-078 — Obtenir des suggestions de recherche
**Priorité** : Could · **Cahier** : SRC-011 · **Règles** : RG-207 · **Politique** : POL-030
**En tant qu'**utilisateur **je veux** des suggestions pendant la saisie **afin de** formuler plus vite ma recherche.
**Contrats** : `suggestSearchTerms`
**Critères d'acceptation**
- Étant donné la saisie « agro », alors au plus 10 suggestions (titres, auteurs, mots-clés, disciplines) issues des fiches publiques s'affichent en moins de 300 ms.

### US-079 — Consulter une fiche documentaire
**Priorité** : Must · **Cahier** : SRC-013, DOC-017, VALS-001 · **Règles** : RG-191, RG-192, RG-055 · **Politique** : POL-030
**En tant que** visiteur **je veux** consulter la fiche détaillée d'un document **afin de** juger de son intérêt.
**Contrats** : `getPublicDocument`
**Critères d'acceptation**
- Étant donné un document publié, alors la fiche affiche titre, auteurs, directeur, jury, établissement avec son chemin, année, disciplines, mots-clés, résumés, licence, nombre de pages, version, identifiant et permalien, mais **ni la note ni la mention** (par défaut).
- Étant donné un document sous embargo, alors la fiche affiche « Sous embargo jusqu'au … » et aucun accès au contenu.
- Étant donné une fiche masquée ou un document non publié, alors le permalien renvoie « document introuvable ».
- Étant donné l'impression de la fiche, alors la mise en page imprimée est propre (fiche descriptive).

### US-080 — Lire un document en ligne
**Priorité** : Must · **Cahier** : SRC-014, ACC-002 à ACC-004, ACC-010 · **Règles** : RG-190, RG-193, RG-194, RG-104 · **Politique** : POL-031
**En tant que** lectrice **je veux** lire le document dans le navigateur **afin de** le consulter sans le télécharger.
**Contrats** : `viewDocumentContent`
**Critères d'acceptation**
- Étant donné un document `public`, quand un visiteur anonyme clique « Lire », alors la visionneuse s'ouvre, avec recherche dans le document et navigation par page.
- Étant donné un document `authenticated` et un visiteur anonyme, alors il est invité à se connecter ; après connexion, la visionneuse s'ouvre.
- Étant donné un document `institution` et un utilisateur connecté non affilié, alors l'accès est refusé avec le motif et la proposition de demander une affiliation (REC-009).
- Étant donné un document `institution` lu par un membre de l'établissement, alors la consultation est journalisée (RG-104).
- Étant donné un document retiré, alors le message « contenu retiré » s'affiche.

### US-081 — Télécharger un document
**Priorité** : Must · **Cahier** : SRC-015, ACC-008 · **Règles** : RG-095, RG-103, RG-104 · **Politique** : POL-032
**En tant que** chercheur **je veux** télécharger les documents autorisés **afin de** les lire hors ligne.
**Contrats** : `downloadDocument`
**Critères d'acceptation**
- Étant donné un document consultable `public` mais téléchargeable `authenticated`, alors un visiteur anonyme peut le lire mais le bouton « Télécharger » l'invite à se connecter.
- Étant donné un document téléchargeable `none`, alors aucun bouton n'est proposé et l'appel direct à l'API est refusé (`403`).
- Étant donné un téléchargement de niveau `institution`, alors le PDF obtenu porte le filigrane (RG-103) et le téléchargement est journalisé.

### US-082 — Être informé des restrictions d'accès
**Priorité** : Must · **Cahier** : ACC-002 à ACC-005 · **Règles** : RG-192 · **Politique** : POL-030
**En tant qu'**utilisateur **je veux** savoir avant de cliquer si je peux lire ou télécharger un document, et pourquoi **afin de** ne pas être frustré.
**Contrats** : `searchDocuments`, `getPublicDocument` (`contentAccess`)
**Critères d'acceptation**
- Étant donné une liste de résultats, alors chaque document porte un badge : « Accès libre », « Connexion requise », « Réservé à l'établissement », « Sur invitation », « Sous embargo jusqu'au … », « Fiche seule ».
- Étant donné un utilisateur affilié, alors les badges reflètent ses droits réels (un document réservé à son établissement apparaît « Accès libre » pour lui).

### US-083 — Partager le lien d'une fiche
**Priorité** : Should · **Cahier** : SRC-016, VALS-008 · **Règles** : RG-215, RG-217 · **Politique** : POL-030
**En tant que** chercheur **je veux** partager le lien pérenne d'un document **afin de** le recommander ou le citer.
**Contrats** : permalien `/d/{pnmtId}`
**Critères d'acceptation**
- Étant donné une fiche, quand il clique « Copier le lien », alors le permalien est copié ; ouvert plus tard, même après une nouvelle version, il mène à la fiche courante.
- Étant donné les boutons de partage, alors aucun script tiers n'est chargé par la page.

### US-084 — Citer un document
**Priorité** : Should · **Cahier** : VALS-006, SRC-017 · **Règles** : RG-216 · **Politique** : POL-030
**En tant qu'**étudiante **je veux** obtenir la référence bibliographique d'un document **afin de** la citer correctement.
**Contrats** : `getDocumentCitation`
**Critères d'acceptation**
- Étant donné une thèse publiée, quand elle choisit APA, alors la référence contient auteur(s), année, titre, type de diplôme, établissement et permalien ; BibTeX et RIS sont téléchargeables et importables dans Zotero.
- Étant donné des références bibliographiques saisies (US-025), alors elles sont affichées sur la fiche.

### US-085 — Découvrir des documents similaires
**Priorité** : Could · **Cahier** : SRC-012 · **Règles** : RG-208 · **Politique** : POL-030
**En tant que** chercheur **je veux** voir des documents proches **afin de** élargir ma bibliographie.
**Contrats** : `listSimilarDocuments`
**Critères d'acceptation**
- Étant donné une fiche, alors au plus 6 documents publics partageant disciplines et mots-clés sont proposés, sans le document courant.

### US-086 — Naviguer par université
**Priorité** : Must · **Cahier** : VALS-004 · **Règles** : RG-221 · **Politique** : POL-003, POL-030
**En tant que** visiteur **je veux** parcourir les travaux par établissement puis par UFR et département **afin de** découvrir la production d'une université.
**Contrats** : `listPublicOrganizations`, `searchDocuments` (`institutionId`)
**Critères d'acceptation**
- Étant donné la page « Universités », alors les établissements actifs sont listés avec leur nombre de documents publiés ; ouvrir un établissement affiche ses unités et leurs compteurs ; cliquer une unité ouvre les résultats filtrés.

### US-087 — Naviguer par domaine scientifique
**Priorité** : Must · **Cahier** : VALS-005 · **Règles** : RG-221 · **Politique** : POL-003, POL-030
**En tant que** visiteur **je veux** parcourir les travaux par domaine et discipline **afin de** explorer un champ de recherche.
**Contrats** : `listDisciplines`, `searchDocuments` (`disciplineId`)
**Critères d'acceptation**
- Étant donné la page « Disciplines », alors l'arbre domaine > discipline s'affiche avec compteurs ; cliquer un domaine inclut ses sous-disciplines.

### US-088 — Découvrir les derniers travaux publiés
**Priorité** : Should · **Cahier** : VALS-002 · **Règles** : RG-219 · **Politique** : POL-030
**En tant que** visiteur **je veux** voir les dernières publications sur l'accueil **afin de** suivre l'actualité de la recherche.
**Contrats** : `listLatestDocuments`
**Critères d'acceptation**
- Étant donné l'accueil, alors les 12 derniers documents publiés à fiche publique s'affichent du plus récent au plus ancien.

### US-089 — Voir les travaux les plus consultés
**Priorité** : Could · **Cahier** : VALS-003 · **Règles** : RG-220 · **Politique** : POL-033
**En tant que** visiteur **je veux** voir les travaux les plus consultés **afin de** repérer les références incontournables.
**Contrats** : `getPublicStatistics` (`mostViewed`)
**Critères d'acceptation**
- Étant donné les consultations des 30 derniers jours, alors l'accueil affiche les 10 fiches les plus consultées, robots exclus, sans aucune donnée sur les lecteurs.

### US-090 — Être référencé par les moteurs de recherche
**Priorité** : Should · **Cahier** : VALS-007, OBJ-08 · **Règles** : RG-218 · **Politique** : POL-030
**En tant qu'**auteur **je veux** que mon travail public soit trouvable sur les moteurs de recherche et Google Scholar **afin d'**en accroître la visibilité.
**Contrats** : portail (rendu serveur, `sitemap.xml`, métadonnées)
**Critères d'acceptation**
- Étant donné une fiche publique, alors le code HTML servi contient les balises `citation_title`, `citation_author`, `citation_publication_date` et, si le téléchargement est public, `citation_pdf_url`.
- Étant donné le plan de site, alors il liste toutes les fiches publiques et aucune fiche masquée ou non publiée.
- Étant donné une page du back-office, alors elle porte `noindex`.

### US-091 — Moissonner les fiches via l'API partenaires
**Priorité** : Should (INT-001) / Could (VALS-010) · **Cahier** : INT-001, INT-002, VALS-010 · **Règles** : RG-230 à RG-233 · **Politique** : POL-070, POL-071
**En tant que** partenaire institutionnel **je veux** récupérer les fiches publiées et les contenus publics **afin de** les intégrer à mon catalogue.
**Contrats** : `listPartnerDocuments`, `getPartnerDocument`, `downloadPartnerDocument`
**Critères d'acceptation**
- Étant donné un client `partners.read`, quand il moissonne avec `modifiedSince`, alors il reçoit les fiches publiques modifiées depuis cette date, page par page via curseur, au format JSON ou `oai_dc`.
- Étant donné un document téléchargeable `authenticated`, quand le client `partners.content` demande son téléchargement, alors l'accès est refusé.
- Étant donné plus de 10 requêtes par seconde, alors le client reçoit `429`.

### US-092 — Consulter les statistiques publiques
**Priorité** : Should · **Cahier** : OBJ-07 · **Règles** : RG-222 · **Politique** : POL-033
**En tant que** visiteur **je veux** voir les chiffres clés de la production scientifique nationale **afin de** mesurer l'ampleur du fonds.
**Contrats** : `getPublicStatistics`
**Critères d'acceptation**
- Étant donné l'accueil et la page « Chiffres clés », alors le nombre de documents publiés, d'établissements et les répartitions par type, établissement et discipline s'affichent ; seuls les documents publiés sont comptés.

### US-093 — Consulter un document sur invitation
**Priorité** : Must · **Cahier** : ACC-004 · **Règles** : RG-102 · **Politique** : POL-031, POL-032
**En tant qu'**invité désigné **je veux** accéder au document pour lequel j'ai été invité **afin de** l'examiner.
**Contrats** : `viewDocumentContent`, `downloadDocument`, `getMyProfile` (invitations reçues)
**Critères d'acceptation**
- Étant donné une invitation reçue par courriel, quand l'invité crée un compte avec ce courriel et le vérifie, alors « Mon compte » liste le document et la visionneuse s'ouvre.
- Étant donné une invitation sans téléchargement, alors le téléchargement est refusé.
- Étant donné un autre document `guests` du même établissement, alors l'invité n'y a pas accès.
