#!/usr/bin/env bash
# Controles de fumee d'un environnement de recette : smoke-recette.sh https://<hote-du-portail>
# Sous-domaines deduits : api., auth., gestion., mail. Arret au premier echec, code de sortie non nul.
# Variables facultatives :
#   PNMT_CA_CERT  autorite privee (defaut : ~/.pnmt-recette/ca/ca.crt si le fichier existe)
#   PNMT_RESOLVE  adresse IP a utiliser pour ces noms (si le poste n'a pas de fichier hosts)
set -uo pipefail

[ $# -eq 1 ] || { echo "Usage : $0 https://<hote>" >&2; exit 2; }
portal=${1%/}
case $portal in
  https://*) ;;
  *) echo "L'adresse doit commencer par https://" >&2; exit 2 ;;
esac
host=${portal#https://}
host=${host%%/*}
portal=https://$host
api=https://api.$host
auth=https://auth.$host
backoffice=https://gestion.$host
mail=https://mail.$host

body=$(mktemp)
headers=$(mktemp)
trap 'rm -f "$body" "$headers"' EXIT

options=(--silent --show-error --max-time 20 --output "$body" --dump-header "$headers")
ca=${PNMT_CA_CERT:-$HOME/.pnmt-recette/ca/ca.crt}
[ -f "$ca" ] && options+=(--cacert "$ca")
if [ -n "${PNMT_RESOLVE:-}" ]; then
  for name in "$host" "api.$host" "auth.$host" "gestion.$host" "mail.$host"; do
    options+=(--resolve "$name:443:$PNMT_RESOLVE")
  done
fi

fail() {
  echo "ECHEC  $1" >&2
  echo "       $2" >&2
  if [ -s "$headers" ]; then
    echo "--- en-tetes recus" >&2
    head -15 "$headers" >&2
  fi
  if [ -s "$body" ]; then
    echo "--- debut du corps recu" >&2
    head -c 600 "$body" >&2
    echo >&2
  fi
  exit 1
}

# get <libelle> <url> <statut attendu>
get() {
  : >"$body"
  : >"$headers"
  local status
  status=$(curl "${options[@]}" --write-out '%{http_code}' "$2") \
    || fail "$1" "Requete impossible vers $2 (nom, autorite ou service : voir le message de curl ci-dessus)."
  [ "$status" = "$3" ] || fail "$1" "$2 : statut $status, attendu $3."
}

# contains <libelle> <motif etendu> <fichier>
contains() {
  grep -Eqi "$2" "$3" || fail "$1" "Contenu attendu absent : $2"
}

ok() { echo "OK     $1"; }

label="Sante de l'API (/health/ready)"
get "$label" "$api/health/ready" 200
contains "$label" '^Healthy' "$body"
ok "$label"

label="Emetteur Keycloak"
get "$label" "$auth/realms/pnmt/.well-known/openid-configuration" 200
contains "$label" "\"issuer\" *: *\"$auth/realms/pnmt\"" "$body"
contains "$label" "\"token_endpoint\" *: *\"$auth/" "$body"
ok "$label"

label="Administration Keycloak fermee sur l'adresse publique"
get "$label" "$auth/admin/master/console/" 403
ok "$label"

label="Page d'accueil du portail"
get "$label" "$portal/" 200
contains "$label" '<html[^>]*lang="fr"' "$body"
ok "$label"

label="Page d'accueil du back-office"
get "$label" "$backoffice/" 200
contains "$label" '<div id="root"' "$body"
contains "$label" "^content-security-policy:.*connect-src 'self' $api $auth" "$headers"
ok "$label"

label="Configuration du back-office (config.json)"
get "$label" "$backoffice/config.json" 200
contains "$label" "\"apiBaseUrl\" *: *\"$api\"" "$body"
contains "$label" "\"oidcAuthority\" *: *\"$auth/realms/pnmt\"" "$body"
ok "$label"

label="401 problem+json sur /me sans jeton"
get "$label" "$api/api/public/v1/me" 401
contains "$label" '^content-type: *application/problem\+json' "$headers"
contains "$label" '"code" *:' "$body"
ok "$label"

label="Liste publique des etablissements"
get "$label" "$api/api/public/v1/organizations?rootsOnly=true" 200
contains "$label" '^content-type: *application/json' "$headers"
ok "$label"

label="Messagerie de recette (Mailpit), protegee par mot de passe"
get "$label" "$mail/readyz" 200
get "$label" "$mail/" 401
ok "$label"

echo "Tous les controles sont passes."
echo "Non couvert : le worker, qui envoie les courriels de l'application (docker compose ps worker-background)."
