# Iteration 01 - Groupe 6 (taches 17 a 18) - Revue 1

- **Base** : `c6e39c3` (travail non commité : `git diff HEAD` et fichiers non suivis)
- **Relecteur** : sous-agent `relecteur` (Opus, contexte vierge), 2026-12-30. Revue produite avec l'aide de l'IA, à valider par l'utilisateur.
- **Verdict** : **Corrections requises** (0 bloquant, 2 majeurs, 5 mineurs)

## Synthèse

La recette s'installe de zéro en suivant `recette.md`, le semis fonctionne et l'administration de Keycloak n'a pas pu être atteinte par l'adresse publique. Aucun point n'empêche de jouer la campagne.

**À corriger avant d'installer la recette sur le poste** (ensuite, il faudrait refaire l'installation ou réimporter l'autorité) :

- REV-01-065 : dans un dépôt placé sous `/mnt/c`, cas de ce poste, les secrets sont lisibles par tous les comptes Windows ;
- REV-01-066 : l'autorité importée dans les navigateurs peut signer n'importe quel site.

**À corriger avant de compter sur une sauvegarde** : REV-01-064, la restauration documentée échoue dans deux cas.

**Le reste** (REV-01-067 à 070) ne gêne pas l'installation.

**Contrôles exécutés** : WSL, copie de l'arbre de travail, quatre images reconstruites, projet Compose distinct, tout supprimé ensuite.

| Contrôle | Résultat |
|---|---|
| `prepare.sh` deux fois | Code 0 ; `.env`, autorité et certificats inchangés au second passage |
| `docker compose up -d --wait` sur volumes neufs | Code 0 en 69 s ; seuls ports publiés : 443 et 8443, sur `127.0.0.1` |
| `smoke-recette.sh` | 8 contrôles OK |
| `--bootstrap-admin`, `--seed-demo`, second semis | Codes 0 ; 16 comptes ; second passage : « nothing changed » |
| 37 variantes de chemin vers `/admin`, `/realms/master` et les pages de gestion (encodage, `..`, `;`, `//`, casse) ; en-tête `Host` croisé | Aucune n'atteint l'administration : 403 de Caddy, sinon 400, 404 ou 500 de Keycloak |
| Mailpit sans mot de passe | 401, sauf `/readyz` et `/livez` |
| Journaux de tous les services, après premier administrateur et semis | Aucune adresse de compte, aucun secret du `.env` |
| Sauvegarde puis restauration (§10) | Correcte si `.env` est le même et PostgreSQL démarré ; sinon voir REV-01-064 |
| Arrêt puis démarrage de tous les conteneurs sans ordre | Tous « healthy » en 25 s environ |
| Renouvellement du certificat (§12) | Correct, contrôles OK |
| Courriels, avec une autorité bridée (REV-01-066) | 18 messages dans Mailpit, aucune erreur TLS |

**Non vérifié** : navigateur réel, import de l'autorité sous Windows, images de `ghcr.io`, mise à jour entre deux versions, accès depuis un autre poste, campagne d'intégration complète. Je n'ai pas rejoué les contrôles annoncés verts (build, format, tests hors intégration, web, topologie RabbitMQ) ; pour ceux-ci et pour l'adresse relayée dans l'audit, j'ai seulement lu le code et les tests.

## Points

### REV-01-064 - La restauration documentée échoue après un arrêt complet et sur une installation neuve

- **Gravité** : Majeur
- **Emplacement** : `realisation/docs/deployment/recette.md:181` et `:200-208`
- **Référence** : plan, tâche 17, étape 3 (retour arrière, sauvegarde simple)
- **Constat** (démontré) :
  1. Le §9 dit « arrêter, restaurer la sauvegarde ». Après `docker compose stop`, les deux `pg_restore` du §10 échouent : `service "postgres" is not running`, code 1.
  2. Le §10 sauvegarde `.env` mais ne dit jamais de le remettre. Sur une installation neuve (volumes et `.env` perdus), `prepare.sh` génère d'autres secrets. Les deux `pg_restore` rendent 0, puis `up` échoue : `keycloak-console`, « Invalid user credentials ». Avec une nouvelle `PNMT_STUDENT_NUMBER_KEY`, les numéros d'étudiant restaurés seraient aussi illisibles (par lecture).
- **Correction attendue** :
  - §9 : renvoyer au §10 sans arrêt préalable, ou démarrer PostgreSQL seul (`up -d --wait postgres`) ;
  - §10 : ajouter le cas de l'installation neuve : remettre `env.sauvegarde` en `.env` **avant** `prepare.sh` et le premier `up`, puis restaurer. Cet ordre a été essayé : 17 comptes retrouvés, contrôles OK.
- **Vérification** : rejouer les deux cas en copiant les commandes du document.
- **Décision** : Corrigé : §9 et §10 réécrits (PostgreSQL démarré seul, `.env` sauvegardé remis avant `prepare.sh`) (2026-12-30)

### REV-01-065 - Sous `/mnt/c`, `.env` et la clé du serveur sont lisibles par tous les comptes du poste

- **Gravité** : Majeur
- **Emplacement** : `realisation/deploy/recette/prepare.sh:12-17` et `:92-94` ; `realisation/docs/deployment/recette.md:31`
- **Référence** : plan, tâche 17, étape 2 (secrets dans un `.env` non suivi) ; commentaire de `prepare.sh:92` (« la cle serveur reste reservee a son proprietaire »)
- **Constat** (démontré) : `recette.md` demande seulement « le dépôt cloné », et le dépôt de ce poste est sous `C:\Cheick\looni`. Sur ce montage, `umask 077` et `chmod 600` n'ont aucun effet : un fichier créé ainsi reste en `-rwxrwxrwx`, et `chmod` rend 0. Côté Windows, les droits hérités du dossier donnent la modification à tous les « Utilisateurs authentifiés ». Le script ne signale rien.
- **Scénario** : un autre compte du poste lit dans `.env` le mot de passe d'administration Keycloak, les mots de passe des comptes semés et la clé des numéros d'étudiant.
- **Correction attendue** : demander dans `recette.md` un clone dans le système de fichiers Linux (par exemple `~/pnmt`). Dans `prepare.sh`, relire les droits de `.env` après `chmod` et s'arrêter, ou au moins avertir, s'ils ne sont pas `600`.
- **Vérification** : `prepare.sh` lancé sous `/mnt/c` affiche le message ; sous `~`, `.env` est en `600`.
- **Décision** : Corrigé : clone Linux demandé ; `prepare.sh` s'arrête, avant de générer un secret, si `.env` ne peut pas être en `600` (2026-12-30)

### REV-01-066 - L'autorité de recette peut signer n'importe quel site

- **Gravité** : Mineur (à traiter avant le premier import dans un navigateur)
- **Emplacement** : `realisation/deploy/recette/prepare.sh:48-50` ; `realisation/docs/deployment/recette.md:87` et `:149`
- **Référence** : note, choix R3
- **Constat** (par lecture) : l'autorité est importée dans le magasin racine de chaque navigateur, y compris des postes invités (§6). Sa clé n'est pas chiffrée et aucune contrainte de nom ne la limite. `recette.md` décrit bien le risque, mais rien ne le réduit.
- **Correction attendue** : ajouter à la création `nameConstraints=critical,permitted;DNS:<domaine>,permitted;DNS:mailpit`. Essayé sur la composition complète : démarrage, contrôles de fumée et envoi des 18 courriels corrects. L'import dans un navigateur n'a pas été essayé.
- **Vérification** : `openssl x509 -noout -ext nameConstraints` sur `ca.crt`, puis installation neuve.
- **Décision** : Corrigé : `nameConstraints` critique (domaine et `mailpit`) (2026-12-30)

### REV-01-067 - Les contrôles de fumée réussissent quand aucun courriel ne peut partir

- **Gravité** : Mineur (les contrôles demandés par le plan sont tous présents)
- **Emplacement** : `realisation/deploy/scripts/smoke-recette.sh:110` ; `realisation/docs/deployment/recette.md:121`
- **Référence** : cahier de recette, prérequis 1 et 2
- **Constat** (démontré) : avec `worker-background` et `mailpit` arrêtés, le script affiche « Tous les controles sont passes. » et rend 0. Or CT-01-001 dépend d'un courriel d'activation, et les courriels de rôle dépendent du worker.
- **Correction attendue** : contrôler `https://mail.<hote>/readyz` (200 sans mot de passe) et l'interface (401 sans mot de passe). Le worker n'est pas exposé : écrire dans le message final et au §4.6 qu'il n'est pas couvert, et renvoyer à `docker compose ps`.
- **Vérification** : Mailpit arrêté, le script échoue.
- **Décision** : Corrigé : contrôle de Mailpit ajouté ; worker annoncé comme non couvert (2026-12-30)

### REV-01-068 - `prepare.sh` peut s'arrêter sans aucun message

- **Gravité** : Mineur
- **Emplacement** : `realisation/deploy/recette/prepare.sh:48-50`, `:67-70`, `:84-85`
- **Référence** : plan, tâche 17, étape 3 (installation par une personne extérieure)
- **Constat** (démontré) : les erreurs d'`openssl` vont dans `/dev/null` et `set -e` arrête le script. Deux cas donnent un code 1 sans une ligne : clé de l'autorité présente sans son certificat (création interrompue), et `generated/certs` non inscriptible.
- **Correction attendue** : garder la sortie d'erreur d'`openssl` et l'afficher en cas d'échec ; tester la présence de `ca.crt` avec celle de `ca.key`.
- **Vérification** : les deux cas affichent la cause.
- **Décision** : Corrigé : erreurs d'`openssl` affichées, autorité incomplète détectée, création atomique (2026-12-30)

### REV-01-069 - `CLAUDE.md` présente comme vérifiées des commandes qui ne l'ont pas été

- **Gravité** : Mineur
- **Emplacement** : `CLAUDE.md:26` et `:36-39`
- **Référence** : plan, tâche 18, étape 2
- **Constat** : le titre dit « vérifiées à l'itération 01 ». Les notes ne contiennent aucune preuve de `--migrate`, `--bootstrap-admin` et `--seed-demo` lancés par `dotnet run`, et `local-onboarding.md` §0 classe `dotnet run` pour l'API et les workers dans « Non vérifié ». De plus, telle qu'écrite, la commande échoue : sans `ASPNETCORE_ENVIRONMENT=Development`, les user-secrets ne sont pas lus (essayé avec `--migrate` : « The ConnectionString property has not been initialized »). `local-onboarding.md` §4 donne la bonne forme.
- **Correction attendue** : ajouter la variable d'environnement et signaler ces trois lignes comme éprouvées en conteneur seulement, ou les exécuter contre le Compose local et le consigner.
- **Vérification** : relecture, ou preuve d'exécution dans la note.
- **Décision** : Corrigé : lignes signalées comme éprouvées en conteneur seulement, variable d'environnement indiquée (2026-12-30)

### REV-01-070 - Mentions périmées dans la documentation de clôture

- **Gravité** : Mineur
- **Emplacement** : `realisation/README.md:90` ; `docs/events/catalogue-evenements.md:3` ; `realisation/docs/implementation-notes/iteration-01.md:994`
- **Référence** : plan, tâche 18, étape 1
- **Constat** :
  - le README annonce le catalogue « v0.3 (30 événements) » ; il est en v0.4 et son tableau en compte 32 ;
  - le catalogue gagne une règle (`x-delivery-limit`) en gardant la version 0.4 du 2026-12-28 ;
  - la note dit « Non vérifié : semis sur le Compose de recette », alors que la section suivante en donne la preuve.
- **Correction attendue** : aligner les trois mentions.
- **Vérification** : relecture.
- **Décision** : Corrigé : README, version 0.5 du catalogue, note (2026-12-30)

## Points vérifiés sans remarque

- **Semis** : la configuration est lue avant tout démarrage du bus, donc rien n'est écrit en cas de refus (testé avec des hôtes injoignables). La reprise après interruption et le rejeu sont testés. `SeedActor` n'est inscrit que si `--seed-demo` est passé, dans un processus sans serveur HTTP ; les messages locaux d'un autre hôte qu'il pourrait reprendre (recopie, audit) n'utilisent pas l'acteur courant.
- **`ISeedCredentials`** : inscrit dans tous les hôtes, mais résolu par la seule commande et relié à aucun endpoint.
- **`SendActivation`** : vrai par défaut ; l'endpoint `createUser` construit la commande sans ce champ, le parcours normal est inchangé.
- **Composition** : images tierces épinglées par digest, secrets exigés au démarrage, `.env` et `generated/` ignorés par Git, migration avant l'API, semis réservé au profil `seed`.
- **Adresse du client** : Caddy remplace l'en-tête reçu ; le portail ne relaie que la dernière valeur, si c'est une adresse IP. Les tests couvrent l'en-tête forgé, absent et mal formé.
- **RabbitMQ** : limite de 20 et file de rejet sur chaque file quorum ; `pnmt.commands` en `direct`, conforme au catalogue §2. Le test contrôle les arguments, les types d'échange et les liaisons sur un courtier réel.
- **Bandeau** : absent sans réglage (tests des deux interfaces) ; présent à l'essai sur la connexion Keycloak, la connexion du portail et sa page 404. Le rendu à la demande de tout le portail est consigné dans la note.
- **Realm** : `merge.jq` refuse un client inconnu et garde les attributs non surchargés (PKCE). Les adresses `localhost` des deux clients web sont toutes remplacées.
- **Mailpit** : aucun usage vivant de MailHog ; il ne reste que l'historique et la consigne de migration du poste local. Les assertions gardent leur force : même recherche par destinataire, message brut analysé, et échec si la page de résultats est tronquée.
- **Chiffres** : 25 opérations dues, 91 au contrat, 10 migrations, 9 politiques, 661 fichiers et environ 37 500 lignes, tables et événements publiés : conformes au code.
- **Secrets et données personnelles** : aucun dans les fichiers du lot ; adresses en `.example`.
