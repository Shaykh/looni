#!/usr/bin/env bash
# Prepare l'installation de recette : secrets du .env, autorite privee, certificats et realm fusionne.
# Rejouable : un secret, l'autorite et les certificats existants ne sont jamais ecrases ; seul le realm
# fusionne (sans secret) est regenere. Prerequis : bash, openssl, docker.
set -euo pipefail
cd "$(dirname "$0")"

JQ_IMAGE=ghcr.io/jqlang/jq:1.7.1@sha256:096b83865ad59b5b02841f103f83f45c51318394331bf1995e187ea3be937432
# Cle de l'autorite : hors du depot.
CA_DIR=${PNMT_CA_DIR:-$HOME/.pnmt-recette/ca}

# Execute openssl en silence, mais montre sa sortie d'erreur s'il echoue.
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
ssl() {
  openssl "$@" 2>"$work/openssl.log" || {
    echo "Echec d'openssl $1 :" >&2
    cat "$work/openssl.log" >&2
    exit 1
  }
}

umask 077
if [ ! -f .env ]; then
  cp .env.example .env
  echo ".env cree."
fi
# Sous /mnt/c, chmod reussit sans effet : les secrets seraient lisibles par les autres comptes du poste.
chmod 600 .env 2>/dev/null || true
if [ "$(stat -c %a .env)" != 600 ]; then
  echo "Les droits de .env ne peuvent pas etre restreints ici ($(pwd))." >&2
  echo "Clonez le depot dans le systeme de fichiers Linux (par exemple ~/pnmt) et relancez. Aucun secret n'a ete genere." >&2
  exit 1
fi

value() { sed -n "s/^$1=//p" .env | tail -1; }

# Remplit une variable vide ou absente ; ne remplace jamais une valeur.
fill() {
  local name=$1 generated=$2
  [ -n "$(value "$name")" ] && return 0
  if grep -q "^$name=" .env; then
    # La valeur generee (hexadecimal ou base64) ne contient pas "|".
    sed -i "s|^$name=.*|$name=$generated|" .env
  else
    printf '%s=%s\n' "$name" "$generated" >>.env
  fi
  echo "$name genere."
}

for name in PNMT_POSTGRES_PASSWORD PNMT_DB_PASSWORD PNMT_KEYCLOAK_DB_PASSWORD PNMT_KEYCLOAK_ADMIN_PASSWORD \
  PNMT_KC_ADMIN_CLIENT_SECRET PNMT_PORTAL_CLIENT_SECRET PNMT_RABBITMQ_PASSWORD PNMT_S3_ACCESS_KEY \
  PNMT_S3_SECRET_KEY PNMT_VALKEY_PASSWORD PNMT_MAILPIT_PASSWORD \
  PNMT_SEED_NATIONAL_ADMIN_PASSWORD PNMT_SEED_ACCOUNT_PASSWORD; do
  fill "$name" "$(openssl rand -hex 24)"
done
fill PNMT_NEXTAUTH_SECRET "$(openssl rand -base64 32)"
fill PNMT_STUDENT_NUMBER_KEY "$(openssl rand -base64 32)"

domain=$(value PNMT_DOMAIN)
[ -n "$domain" ] || { echo "PNMT_DOMAIN est vide dans .env" >&2; exit 1; }

mkdir -p "$CA_DIR" generated/ca generated/certs generated/crl generated/realm
if [ ! -f "$CA_DIR/ca.key" ] && [ ! -f "$CA_DIR/ca.crt" ]; then
  # Limitee au domaine de recette : importee dans un navigateur, elle ne peut pas signer d'autres sites.
  ssl req -x509 -newkey rsa:3072 -nodes -days 730 -subj "/CN=PNMT-CI recette - autorite privee" \
    -addext "basicConstraints=critical,CA:TRUE,pathlen:0" -addext "keyUsage=critical,keyCertSign,cRLSign" \
    -addext "nameConstraints=critical,permitted;DNS:$domain,permitted;DNS:mailpit" \
    -keyout "$work/ca.key" -out "$work/ca.crt"
  mv "$work/ca.key" "$work/ca.crt" "$CA_DIR/"
  echo "Autorite creee dans $CA_DIR."
elif [ ! -f "$CA_DIR/ca.key" ] || [ ! -f "$CA_DIR/ca.crt" ]; then
  echo "Autorite incomplete dans $CA_DIR : ca.key et ca.crt doivent y etre tous les deux." >&2
  exit 1
fi

if [ ! -f generated/certs/server.key ] || [ ! -f generated/certs/server.crt ]; then
  ext=$work/server.ext
  {
    echo "basicConstraints=critical,CA:FALSE"
    echo "keyUsage=critical,digitalSignature,keyEncipherment"
    echo "extendedKeyUsage=serverAuth"
    echo "subjectAltName=DNS:$domain,DNS:gestion.$domain,DNS:api.$domain,DNS:auth.$domain,DNS:mail.$domain,DNS:mailpit"
    # Le worker verifie la revocation du certificat SMTP : la liste est servie par Caddy, sur le reseau interne.
    echo "crlDistributionPoints=URI:http://crl.$domain/ca.crl"
  } >"$ext"
  ssl req -newkey rsa:2048 -nodes -subj "/CN=$domain" -keyout generated/certs/server.key \
    -out "$work/server.csr"
  ssl x509 -req -in "$work/server.csr" -CA "$CA_DIR/ca.crt" -CAkey "$CA_DIR/ca.key" -CAcreateserial \
    -days 397 -extfile "$ext" -out generated/certs/server.crt
  echo "Certificat serveur cree pour $domain."
elif ! openssl x509 -in generated/certs/server.crt -noout -checkhost "auth.$domain" | grep -q "does match"; then
  echo "Le certificat existant ne couvre pas $domain : supprimer generated/certs puis relancer." >&2
  exit 1
fi
openssl verify -CAfile "$CA_DIR/ca.crt" generated/certs/server.crt >/dev/null \
  || { echo "Le certificat n'est pas accepte par l'autorite de $CA_DIR (autre autorite, ou autorite creee pour un autre domaine) : voir recette.md, section 12." >&2; exit 1; }

cp "$CA_DIR/ca.crt" generated/ca/ca.crt
# Liste de revocation vide, renouvelee a chaque passage et valable autant que l'autorite.
: >"$work/index.txt"
printf '[ca]\ndefault_ca=recette\n[recette]\ndatabase=%s\ndefault_md=sha256\n' "$work/index.txt" >"$work/ca.cnf"
ssl ca -config "$work/ca.cnf" -gencrl -crldays 730 -cert "$CA_DIR/ca.crt" -keyfile "$CA_DIR/ca.key" \
  -out "$work/ca.pem"
ssl crl -in "$work/ca.pem" -outform DER -out generated/crl/ca.crl
# Realm du depot et surcharges de recette (R1) ; les valeurs ${...} sont substituees a l'import.
cat ../../../docs/keycloak/realm-pnmt-dev.json realm/overrides.json \
  | docker run --rm -i "$JQ_IMAGE" -s "$(cat realm/merge.jq)" >generated/realm/realm-pnmt.json.tmp
mv generated/realm/realm-pnmt.json.tmp generated/realm/realm-pnmt.json

# Lisibles par les utilisateurs non privilegies des conteneurs (la cle serveur reste reservee a son proprietaire).
chmod 755 generated generated/ca generated/certs generated/crl generated/realm
chmod 644 generated/ca/ca.crt generated/crl/ca.crl generated/certs/server.crt generated/realm/realm-pnmt.json

echo "Pret. Autorite a faire accepter : $CA_DIR/ca.crt"
