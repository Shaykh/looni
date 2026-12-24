#!/bin/sh
# Cree les buckets du DAT 9 (idempotent). Le verrouillage d'objets ne s'active qu'a la creation.
set -eu

mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"

for bucket in quarantine deliveries masters-staging access text thumbs supporting exports; do
  mc mb --ignore-existing "local/$bucket"
done

for bucket in masters masters-tiff; do
  mc mb --ignore-existing --with-lock "local/$bucket"
  # Echoue si le bucket preexistait sans verrouillage.
  mc stat --json "local/$bucket" | grep -q '"ObjectLock"'
done

mc ls local
