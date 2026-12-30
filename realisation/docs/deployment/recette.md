# PNMT-CI — Environnement de recette

> Public : personne qui installe ou exploite la recette, sans connaître le projet. Rédigé avec l'aide de l'IA, à relire.
> Composition : `realisation/deploy/recette/` (projet Compose `pnmt-recette`). Contrôle : `realisation/deploy/scripts/smoke-recette.sh`.

> **Données fictives uniquement.** Ne saisissez aucune donnée personnelle réelle (nom, courriel, numéro d'étudiant, document) : la recette n'est pas un environnement de production, l'analyse d'impact (AIPD) n'est pas faite, les courriels sont capturés dans une boîte commune. Le portail, le back-office et les pages Keycloak l'affichent (bandeau « Environnement de recette : données fictives uniquement ») ; Mailpit et la console d'administration Keycloak ne l'affichent pas : transmettez-le à chaque recetteur.

La machine de recette reste à désigner. Cette procédure a été éprouvée sur un poste Windows (Docker dans WSL2, 8 Go de mémoire), pas encore sur un serveur Linux ni en conditions réseau réelles : sur un serveur, ignorez ce qui est propre à Windows et WSL, et prévoyez l'accès réseau (§6).

Sauf mention contraire, les commandes se lancent **dans un terminal WSL (Ubuntu)**, depuis `realisation/deploy/recette`.

## 1. Ce qui est installé

| Adresse (domaine `pnmt.test`) | Contenu |
|---|---|
| `https://pnmt.test` | Portail public et « Mon compte » |
| `https://gestion.pnmt.test` | Back-office |
| `https://api.pnmt.test` | API (`/health/ready`) |
| `https://auth.pnmt.test` | Keycloak (connexion ; administration fermée) |
| `https://auth.pnmt.test:8443/admin/` | Console d'administration Keycloak, **depuis le poste hôte seulement** |
| `https://mail.pnmt.test` | Mailpit : courriels émis par la recette (protégé par mot de passe) |

Services internes, sans port publié : PostgreSQL, RabbitMQ, RustFS (S3), Valkey, worker `background`. Les tâches ponctuelles `migrate`, `s3-init`, `keycloak-console` (adresse de la console d'administration) et `keycloak-config` (import du realm) s'exécutent à chaque démarrage. OpenSearch, ClamAV et SFTP ne sont pas installés (itérations suivantes). Seul Caddy publie des ports, en HTTPS, liés par défaut à `127.0.0.1`.

## 2. Prérequis

| Outil | Remarque |
|---|---|
| WSL2 avec Ubuntu, Docker Engine et Docker Compose 2.23.1 ou plus | Docker Desktop convient aussi. 8 Go de mémoire, environ 10 Go de disque |
| `bash`, `openssl`, `curl`, `git` | Présents dans Ubuntu |
| Le dépôt cloné **dans le système de fichiers Linux** (par exemple `git clone <URL-du-dépôt> ~/pnmt`) | Sous `/mnt/c`, les droits des fichiers ne peuvent pas être restreints : tous les comptes du poste liraient les secrets. `prepare.sh` s'y arrête |
| Les images `pnmt-{api,workers,portal,backoffice}` | Publiées sur `ghcr.io` par le workflow `images`, ou construites localement (§4.2) |

Les ports 443 et 8443 du poste doivent être libres.

## 3. Noms de machine (fichier hosts)

Sous Windows, ouvrez un éditeur **en tant qu'administrateur** et ajoutez à `C:\Windows\System32\drivers\etc\hosts` :

```
127.0.0.1 pnmt.test gestion.pnmt.test api.pnmt.test auth.pnmt.test mail.pnmt.test
```

WSL reprend ce fichier au démarrage de la distribution (réglage par défaut). Sinon, ajoutez la même ligne à `/etc/hosts` dans Ubuntu, ou lancez le contrôle avec `PNMT_RESOLVE=127.0.0.1` (§4.6).

## 4. Installation depuis zéro

### 4.1 Préparer les secrets et les certificats

```bash
bash prepare.sh
```

Le script crée, sans jamais écraser l'existant :

- `.env` (non suivi par Git) avec des secrets aléatoires ;
- une autorité de certification privée dans `~/.pnmt-recette/ca` (hors du dépôt ; sa clé ne doit jamais être copiée ailleurs) ;
- le certificat des adresses de la recette et le realm Keycloak fusionné dans `generated/` (non suivi).

Relancez-le après toute modification du realm du dépôt ou de `realm/overrides.json`.

Sauvegardez `.env` en lieu sûr : sans `PNMT_STUDENT_NUMBER_KEY`, les numéros d'étudiant enregistrés sont illisibles.

### 4.2 Choisir les images

Dans `.env`, `PNMT_IMAGE_PREFIX` et `PNMT_IMAGE_TAG` désignent les images (par défaut `ghcr.io/shaykh` et `0.1.0-rc.1` : un tag Git `v0.1.0-rc.1` publie l'étiquette sans `v`). Si le registre est privé, connectez-vous d'abord avec `docker login ghcr.io` (jeton en lecture de paquets).

Sans image publiée, construisez-les depuis la racine du dépôt, puis réglez `PNMT_IMAGE_PREFIX=local` et `PNMT_IMAGE_TAG=essai` :

```bash
for i in api workers portal backoffice; do
  docker build -f realisation/deploy/docker/$i.Dockerfile -t local/pnmt-$i:essai .
done
```

### 4.3 Démarrer

```bash
docker compose up -d --wait
docker compose ps -a
```

Comptez une à quelques minutes, plus le téléchargement des images la première fois. Attendu : `migrate`, `s3-init`, `keycloak-console` et `keycloak-config` terminés avec le code 0, les autres « healthy » (`s3` n'a pas de sonde). En cas d'échec : `docker compose logs <service>`.

### 4.4 Faire confiance à l'autorité

Sans cette étape, le navigateur signale un certificat inconnu. **N'installez que l'autorité que vous avez créée vous-même.** Elle ne peut signer que pour le domaine de la recette ; qui détient sa clé peut tout de même se faire passer pour la recette.

```bash
cp ~/.pnmt-recette/ca/ca.crt /mnt/c/Users/Public/pnmt-recette-ca.crt
```

Puis, dans PowerShell (utilisateur courant ; Windows demande une confirmation) :

```powershell
Import-Certificate -FilePath C:\Users\Public\pnmt-recette-ca.crt -CertStoreLocation Cert:\CurrentUser\Root
```

Edge et Chrome utilisent ce magasin (redémarrez-les). Firefox : *Paramètres* > *Certificats* > *Importer*. À la fin de la recette, retirez l'autorité (`certmgr.msc`, *Autorités de certification racines de confiance*).

### 4.5 Créer le premier administrateur national

À faire **avant** les comptes de démonstration (§5) : après le semis, la commande est refusée (`user.role-already-assigned`). Utilisez une adresse fictive (le courriel reste dans Mailpit) :

```bash
docker compose run --rm -e PNMT_BOOTSTRAP_ADMIN_EMAIL=admin@demo.example bootstrap-admin
```

Code de sortie 0 : compte créé, courriel d'activation envoyé. Code 2 : compte créé, envoi en attente. Code 1 : rien n'est créé (une seconde exécution est refusée, c'est normal).

Ouvrez `https://mail.pnmt.test` (identifiants `PNMT_MAILPIT_USER` et `PNMT_MAILPIT_PASSWORD` du `.env`), suivez le lien d'activation : mot de passe (12 caractères au moins), puis second facteur (application TOTP). Connectez-vous ensuite à `https://gestion.pnmt.test`.

### 4.6 Contrôler

```bash
bash ../scripts/smoke-recette.sh https://pnmt.test
# Sans fichier hosts dans WSL :
PNMT_RESOLVE=127.0.0.1 bash ../scripts/smoke-recette.sh https://pnmt.test
```

Tous les contrôles doivent afficher `OK`. Le worker, qui envoie les courriels de l'application, n'est pas joignable par ce script : vérifiez qu'il est « healthy » avec `docker compose ps`. Le premier échec arrête le script avec un code non nul et un extrait de la réponse. Lancez-le depuis WSL : le `curl` de Windows refuse une autorité sans liste de révocation.

### Bandeau d'environnement

Le bandeau est activé par `docker-compose.yml` : variable `PNMT_ENVIRONMENT_BANNER` du service `portal`, champ `environmentBanner` de la configuration du back-office, et `displayNameHtml` du realm (`realm/overrides.json`) pour les pages Keycloak. Sans ces réglages, aucun bandeau n'est affiché : c'est le cas attendu en production.

## 5. Comptes de démonstration (facultatif)

```bash
docker compose run --rm seed
```

Après le premier administrateur (§4.5). Rejouable : ce qui existe n'est pas modifié. Code 0 : jeu en place. Code 1 : refus (mot de passe absent ou de moins de 12 caractères) ou échec, relançable après correction. Code 2 : un compte n'est pas encore recopié dans Keycloak après 60 s, relancez.

Les deux mots de passe sont générés par `bash prepare.sh`. Si vous les choisissez : 12 caractères au moins et hors de la liste refusée (`docs/keycloak/password-blacklist.txt`).

Établissements fictifs : « Université fictive des Lagunes » (A) et « Institut fictif de la Savane » (B), leurs unités et quatre disciplines d'exemple (ce n'est pas la nomenclature CAMES).

| Comptes | Mot de passe (variable du `.env`) |
|---|---|
| `admin.national1@pnmt.example`, `admin.national2@pnmt.example` | `PNMT_SEED_NATIONAL_ADMIN_PASSWORD` |
| Par établissement (`.a` ou `.b`) : `admin.`, `bibliotheque.`, `validateur.`, `numerisation.`, `encadrant.`, `deposant.` suivis de `a@pnmt.example` ou `b@pnmt.example` | `PNMT_SEED_ACCOUNT_PASSWORD` |
| `etudiant@etu.ufl.example`, `chercheur@chercheurs.example` | `PNMT_SEED_ACCOUNT_PASSWORD` |

Les comptes à rôle de gestion enrôlent un second facteur à leur première connexion au back-office. Comme les mots de passe sont communs, ne les diffusez qu'aux recetteurs.

## 6. Accès pour la MOA

Par défaut, la recette n'est visible que du poste hôte. Pour l'ouvrir au réseau local : `PNMT_BIND_ADDRESS=0.0.0.0` dans `.env`, `docker compose up -d`, règle de pare-feu et redirection de port Windows vers WSL selon votre réseau, puis sur chaque poste invité la ligne `hosts` (avec l'adresse du poste hôte) et l'autorité (§4.4). Cette ouverture n'a pas été essayée ; validez-la avec votre administrateur réseau. La console d'administration reste fermée au réseau.

## 7. Administration de Keycloak

La console est fermée sur l'adresse publique (403) et servie sur `https://auth.pnmt.test:8443/admin/`, port lié à `127.0.0.1` : depuis le poste hôte, ou par tunnel SSH. Compte : `PNMT_KEYCLOAK_ADMIN` / `PNMT_KEYCLOAK_ADMIN_PASSWORD`.

Ne supprimez pas ce compte et ne lui ajoutez pas de second facteur : les tâches `keycloak-console` et `keycloak-config` s'en servent à chaque mise à jour. Pour une personne, créez un compte nominatif distinct dans le realm `master`, avec second facteur.

Toute modification faite à la main dans le realm `pnmt` peut être écrasée par la prochaine mise à jour du realm.

### Perte du second facteur (RG-021)

1. Vérifier l'identité du demandeur par un moyen indépendant du courriel du compte, et noter la demande (qui, quand, comment vérifié).
2. Console d'administration > realm `pnmt` > *Users* > le compte > *Credentials* > supprimer l'entrée `otp`.
3. Le second facteur est de nouveau imposé à la prochaine connexion au back-office.

## 8. Mise à jour

1. Sauvegarder (§10) et noter l'étiquette en place.
2. Récupérer la version du dépôt correspondante (`git fetch`, puis le tag).
3. Comparer `.env.example` et `.env` ; `bash prepare.sh` ajoute les secrets nouveaux.
4. Mettre `PNMT_IMAGE_TAG` à la nouvelle étiquette.
5. `bash prepare.sh`, puis `docker compose up -d --wait` (la migration s'exécute avant l'API).
6. Contrôler (§4.6).

`up` rejoue les tâches ponctuelles : le realm fusionné est réimporté s'il a changé. Si `Caddyfile` a changé : `docker compose restart caddy`.

## 9. Retour arrière

Les migrations ne sont pas réversibles automatiquement : une image ancienne sur une base migrée par une version plus récente n'est pas garantie.

- La nouvelle version n'a ajouté aucune migration (vérifier avec la note de version) : remettre l'ancienne étiquette, `docker compose up -d --wait`.
- Sinon : remettre l'ancienne version du dépôt et l'ancienne étiquette, relancer `bash prepare.sh`, puis **restaurer la sauvegarde prise avant la mise à jour** (§10 ; elle arrête et redémarre elle-même les services). Les saisies faites depuis la sauvegarde sont perdues.

## 10. Sauvegarde et restauration

Sauvegarde simple, services applicatifs arrêtés, pour la cohérence :

```bash
mkdir -p ~/pnmt-sauvegardes/$(date +%F) && cd $_
R=<chemin-du-dépôt>/realisation/deploy/recette
docker compose -f $R/docker-compose.yml stop api worker-background portal keycloak
docker compose -f $R/docker-compose.yml exec -T postgres pg_dump -U postgres -Fc pnmt > pnmt.dump
docker compose -f $R/docker-compose.yml exec -T postgres pg_dump -U postgres -Fc keycloak > keycloak.dump
docker run --rm -v pnmt-recette_s3-data:/data:ro -v "$PWD":/out postgres:17.12 tar -czf /out/s3-data.tar.gz -C /data .
cp $R/.env env.sauvegarde && chmod 600 env.sauvegarde
docker compose -f $R/docker-compose.yml up -d --wait
```

`env.sauvegarde` contient les secrets : protégez le dossier. Les messages en attente dans RabbitMQ ne sont pas sauvegardés.

Restauration, depuis le dossier de la sauvegarde. **Sur une installation neuve** (volumes ou `.env` perdus), remettez d'abord le `.env` sauvegardé, avant `prepare.sh` : avec d'autres secrets, Keycloak refuserait la configuration et les numéros d'étudiant seraient illisibles.

```bash
R=<chemin-du-dépôt>/realisation/deploy/recette
# Installation neuve seulement :
cp env.sauvegarde $R/.env && bash $R/prepare.sh && docker compose -f $R/docker-compose.yml up -d --wait
# Dans tous les cas (PostgreSQL démarré, le reste arrêté) :
docker compose -f $R/docker-compose.yml up -d --wait postgres
docker compose -f $R/docker-compose.yml stop api worker-background portal keycloak
for base in pnmt keycloak; do
  docker compose -f $R/docker-compose.yml exec -T postgres pg_restore -U postgres -d postgres --clean --if-exists --create < $base.dump
done
docker compose -f $R/docker-compose.yml up -d --wait
```

Les fichiers S3 (vides en itération 01) se restaurent en extrayant `s3-data.tar.gz` dans le volume, service `s3` arrêté.

## 11. Arrêt et suppression

```bash
docker compose stop                                   # arrêt, données conservées
docker compose --profile tools --profile seed down    # conteneurs supprimés, données conservées
docker compose --profile tools --profile seed down -v # tout supprimer (données perdues)
```

Après un `down -v` : `rm -rf generated` et, pour repartir d'une autorité neuve, `rm -rf ~/.pnmt-recette` puis retirez l'ancienne autorité des navigateurs.

Les conteneurs redémarrent avec Docker (`restart: unless-stopped`). WSL2 peut éteindre une distribution inactive : gardez un terminal WSL ouvert.

## 12. Limites

- Pas de HSTS (domaine d'essai, autorité privée).
- L'adresse journalisée est celle que Caddy voit : le portail relaie à l'API celle que Caddy lui transmet. Sous WSL2, l'adresse vue par la recette peut être celle de la passerelle Docker plutôt que celle du poste client.
- Aucun rôle PostgreSQL restreint à l'ajout pour le journal d'audit : l'application se connecte avec le propriétaire de la base.
- Le worker vérifie la révocation du certificat SMTP : `prepare.sh` publie une liste de révocation vide à `http://crl.pnmt.test/ca.crl`, sur le réseau interne seulement.
- Certificat serveur valable 397 jours : supprimer `generated/certs`, relancer `bash prepare.sh`, puis `docker compose restart caddy mailpit`.
- Changement de `PNMT_DOMAIN` : l'autorité est limitée au domaine d'origine. Déplacer `~/.pnmt-recette/ca`, supprimer `generated/certs`, relancer `bash prepare.sh`, recréer les conteneurs (`docker compose up -d --force-recreate --wait`) et importer la nouvelle autorité dans les navigateurs.
