# Iteration 00 - Groupe 1 (taches 1 a 3) - Revue 2

- **Base** : `11f86df21aa7ca7c0384cbbeb74e9173755f2c62` (travail non commité : `git diff 11f86df` + fichiers non suivis `.claude/agents/`, `realisation/`)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge). Contre-revue produite avec l'aide de l'IA, à valider par l'orchestrateur et l'utilisateur.
- **Date** : 2026-12-24
- **Revue précédente** : `realisation/docs/revues/iteration-00-g1-revue-1.md` (REV-00-001 à REV-00-009)
- **Verdict** : **Corrections requises** (4 points mineurs, aucun bloquant ni majeur)

## Synthèse

Les deux écarts majeurs de la revue 1 sont corrigés. La règle de rétention (COMPLIANCE, 1 jour en local, 100 ans réservés à Ceph RGW) est la même dans le plan (Task 3 Steps 1 et 4), dans la note et dans le tableau D8. L'ADR-002 et `planning/README.md` (D-1, itérations 07 et 09) sont désormais cohérents. Les mineurs 005 à 008 sont corrigés.

Trois corrections sont incomplètes ou ont laissé une incohérence ailleurs :
- la note de réalisation affirme encore que les Steps 2 et 3 sont cochés (REV-00-010) ;
- le commentaire du compose renvoie à une section du README qui a été supprimée (REV-00-011) ;
- `PNMT-CI-Architecture.md` reprend les affirmations non sourcées sur MinIO et Ceph, que l'ADR-002 a reformulées (REV-00-012).

S'y ajoute un engagement du registre des risques (R12) qui n'est pas repris en toutes lettres dans le planning (REV-00-013). Ces quatre points sont documentaires et ne remettent pas en cause le point d'arrêt.

Limites : aucune exécution Docker ni WSL (D8). Les validations Docker restent à jouer, comme listé ci-dessous. Les faits externes sur MinIO et Ceph n'ont pas été vérifiés par le relecteur.

| Gravité | Nombre |
|---|---|
| Bloquant | 0 |
| Majeur | 0 |
| Mineur | 4 |

## Statut des points de la revue 1

| Point | Statut | Constat de vérification |
|---|---|---|
| REV-00-001 | Corrigé | Plan `:186` et `:209` (`Mode: COMPLIANCE`, `Days: 1`, `masters` et `masters-tiff`), note `:91` (arbitrage) et tableau D8 `:112` alignés. |
| REV-00-002 | Corrigé (réserve REV-00-013) | DAT `:410-413` : préproduction et production sur Ceph à partir de 09, recette D-1 sur le S3 léger, réplication multisite en 07. `planning/README.md` `:62`, `:64` et `:92` répercutés ; `grep -i "ceph\|worm"` renvoie les engagements. |
| REV-00-003 | Partiellement corrigé | README `:5` renvoie à l'ADR-002 et présente le service comme provisoire ; `grep "arbitrer\|après accord"` ne renvoie rien. Le commentaire du compose n'est pas aligné : voir REV-00-011. |
| REV-00-004 | Corrigé dans le plan, incohérence dans la note | Plan `:195` et `:199` décochés, ligne D8 `:114` ajoutée. La note `:65` dit le contraire : voir REV-00-010. |
| REV-00-005 | Corrigé (option tableau D8) | Ligne D8 `:113` ajoutée, avec la justification (registre inaccessible sans Docker). L'image reste `atmoz/sftp:alpine` (compose `:171`) jusqu'à la reprise. |
| REV-00-006 | Corrigé | D7 et D8 dans le tableau des décisions (`:17-18`) ; arrêt des conteneurs `pnmt` en D8 (`:115`). |
| REV-00-007 | Corrigé | `realisation/README.md:79` : DAT §9, §9.1, §15.3 (la section §15.3 « Local » existe, DAT `:594`). |
| REV-00-008 | Corrigé | Registre trié (R9 à R12, DAT `:692-695`) ; une seule ligne vide avant §10. |
| REV-00-009 | Corrigé dans le DAT ; reste dans l'Architecture | ADR-002 `:398` : constat daté ; licence et gouvernance de Ceph « à confirmer ». `PNMT-CI-Architecture.md:414` n'a pas été aligné : voir REV-00-012. |

## Points

### REV-00-010 : la note affirme encore que les Steps 2 et 3 de la Task 3 sont cochés

- **Gravité** : Mineur
- **Emplacement** : `realisation/docs/implementation-notes/iteration-00.md:65`
- **Référence** : correction de REV-00-004 ; plan Task 3 (`planning/iteration-00-socle-technique.md:195`, `:199`) ; même note `:114` et `:156`
- **Constat** : la section « Avancement Task 3 » indique « Steps 2 et 3 cochés ; Steps 1 et 4 laissés ouverts ». Depuis la correction, les quatre Steps sont décochés dans le plan, et la même note l'écrit deux fois (tableau D8 et tableau des corrections). La note se contredit.
- **Correction attendue** : remplacer par « Steps 1 à 4 non cochés : Steps 2 et 3 décochés après REV-00-004 jusqu'au passage au service `s3` ».
- **Vérification** : `grep -n "cochés" realisation/docs/implementation-notes/iteration-00.md` ne renvoie plus « Steps 2 et 3 cochés ».
- **Décision** : A corriger (corrigé par l'orchestrateur après le tour 2, soumis à l'utilisateur)

### REV-00-011 : le commentaire du compose renvoie à une section du README qui n'existe plus

- **Gravité** : Mineur
- **Emplacement** : `realisation/infra/local-dev/docker-compose.yml:42`
- **Référence** : REV-00-003 (« aligner le commentaire du compose ») ; ADR-002 ; D7
- **Constat** : le commentaire reste « ATTENTION : image retiree du registre (voir README, "Blocage MinIO") ». Le README ne contient plus de section « Blocage MinIO » : c'est maintenant l'encadré « Stockage S3 provisoire », et ce commentaire ne mentionne ni l'ADR-002 ni le remplacement prévu par `s3`/`s3-init`.
- **Correction attendue** : par exemple, `# PROVISOIRE : image retiree du registre ; remplace par s3/s3-init apres l'essai ADR-002 (DAT 9.1, README "Stockage S3 provisoire").` (sans accent, comme le reste du fichier).
- **Vérification** : `grep -n "Blocage MinIO" realisation/infra/local-dev/` ne renvoie rien.
- **Décision** : A corriger (corrigé par l'orchestrateur après le tour 2, soumis à l'utilisateur)

### REV-00-012 : `PNMT-CI-Architecture.md` reprend les affirmations non sourcées que l'ADR-002 a reformulées

- **Gravité** : Mineur
- **Emplacement** : `PNMT-CI-Architecture.md:414`
- **Référence** : REV-00-009 ; charte IA ASI (vérification des faits avant diffusion) ; DAT §9.1
- **Constat** : la ligne « Stockage objet » du tableau de la stack affirme toujours, sans source ni date, « MinIO (distribution communautaire arrêtée fin 2025, dépôts archivés) » et « licence LGPL » pour Ceph. Dans le DAT, ces affirmations sont désormais formulées comme un constat daté et la licence est marquée « à confirmer ». Deux documents qui font foi disent donc la même chose avec des degrés de certitude différents. Par ailleurs, la ligne ne cite que le poste de développement pour le S3 léger, alors que l'ADR-002 l'étend à la recette D-1 et aux tests d'intégration.
- **Correction attendue** : reprendre la formulation de l'ADR-002 : « MinIO (images introuvables et dépôts archivés, constat du 2026-12-24) », « licence libre (LGPL, à confirmer) ». Écrire « poste de développement, tests d'intégration et recette transitoire D-1 », ou renvoyer simplement au DAT §9.1.
- **Vérification** : `grep -n "fin 2025" PNMT-CI-Architecture.md` ne renvoie rien ; la ligne `:414` est cohérente avec le DAT `:398-411`.
- **Décision** : A corriger (corrigé par l'orchestrateur après le tour 2, soumis à l'utilisateur)

### REV-00-013 : les procédures d'exploitation et de restauration Ceph (R12) ne figurent pas explicitement au périmètre de l'itération 09

- **Gravité** : Mineur
- **Emplacement** : `planning/README.md:64` ; `PNMT-CI-Architecture-Technique.md:695`
- **Référence** : REV-00-002 (« reporter … les procédures d'exploitation et de restauration Ceph (itération 09) ») ; R12
- **Constat** : R12 engage des « procédures d'exploitation et de restauration testées (itération 09) ». La ligne 09 du planning cite Ceph RGW, le test WORM et des « runbooks » génériques, mais ni la restauration ni l'exploitation de Ceph. Cet engagement risque de ne pas être planifié.
- **Correction attendue** : compléter la ligne 09, par exemple « Ceph RGW (Rook), test WORM des buckets `masters`/`masters-tiff` et procédures d'exploitation et de restauration Ceph testées (ADR-002, R12) ».
- **Vérification** : `grep -n "restauration" planning/README.md` renvoie la ligne 09.
- **Décision** : A corriger (corrigé par l'orchestrateur après le tour 2, soumis à l'utilisateur)

## Validations restant à jouer (D8, non exécutées dans cette revue)

Rappel du tableau de la note (`iteration-00.md:104-115`), complet et à jour, sauf la mention de REV-00-010 :
- essai ADR-002, puis remplacement de `minio` par `s3`/`s3-init` ;
- `.env.example` et README de l'infra locale réalignés (Steps 2 et 3) ;
- épinglage de `atmoz/sftp` par digest ;
- `docker compose up -d` : services sains en moins de 3 min, issuer, 10 buckets, Object Lock `COMPLIANCE`/1 jour sur `masters` et `masters-tiff`, extensions PG, vhost `pnmt` ;
- import du realm et claims du jeton ;
- `init.sql` avec `\getenv` ;
- arrêt préalable des conteneurs `pnmt` résiduels dans WSL.

## Points vérifiés sans remarque

- **Absence de régression** : `docs/keycloak/realm-pnmt-dev.json` reste un JSON valide (`JSON.parse`). Le compose n'est modifié que par les points listés. La section DAT §9.1 est bien formée (une seule ligne vide entre les blocs, aucune ligne vide double).
- **Cohérence de l'ADR-002** : DAT §2 (`:61`), §3 (`:139`), §9 (`:392`), §15.2 et §15.3 (`:588-596`), §17 (`:621`), R8 et R12 ; Architecture (diagramme `:112`, composants `:292`) ; Guide (`:311`) ; CLAUDE.md (`:15`) ; plan D7 et D8 (`:46-47`). Aucune mention de MinIO comme choix courant, hors l'historique et REV-00-012.
- **Plan Task 3** : l'étape de vérification (Step 4, `:209`) contrôle la règle par défaut d'Object Lock avec `aws s3api get-object-lock-configuration`, cohérent avec le service `s3-init` (`amazon/aws-cli`).
- **Note de réalisation** : la section « Corrections d'alignement post-revue » trace les 9 points. L'écart de forme (corrections faites par l'orchestrateur, sans code applicatif) y est signalé. Les limites restantes citent D8, le risque d'écart S3 de développement / Ceph et D-7.
- **Secrets et données personnelles** : `realisation/infra/local-dev/.env` est ignoré (`git check-ignore`) ; `git ls-files | grep '\.env$'` est vide ; `.env.example` ne contient que des valeurs factices ; aucun secret ni donnée personnelle dans les fichiers modifiés.
- **Encodage** : tous les fichiers modifiés ou non suivis sont en UTF-8 sans BOM, fins de ligne LF.
