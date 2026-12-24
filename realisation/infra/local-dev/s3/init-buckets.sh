#!/bin/sh
# Cree les buckets du DAT 9 (idempotent). Le verrouillage d'objets ne s'active qu'a la creation.
set -eu

s3api() {
  aws --endpoint-url http://s3:9000 s3api "$@"
}

# Attente du serveur : 30 essais espaces de 2 s.
attempt=1
until s3api list-buckets >/dev/null 2>&1; do
  if [ "$attempt" -ge 30 ]; then
    echo "S3 indisponible apres $attempt essais" >&2
    s3api list-buckets
    exit 1
  fi
  attempt=$((attempt + 1))
  sleep 2
done

exists() {
  s3api head-bucket --bucket "$1" >/dev/null 2>&1
}

for bucket in quarantine deliveries masters-staging access text thumbs supporting exports; do
  exists "$bucket" || s3api create-bucket --bucket "$bucket"
done

for bucket in masters masters-tiff; do
  exists "$bucket" || s3api create-bucket --bucket "$bucket" --object-lock-enabled-for-bucket
  s3api put-object-lock-configuration --bucket "$bucket" --object-lock-configuration \
    '{"ObjectLockEnabled":"Enabled","Rule":{"DefaultRetention":{"Mode":"COMPLIANCE","Days":1}}}'
  # Echoue si le bucket preexistait sans verrouillage.
  lock=$(s3api get-object-lock-configuration --bucket "$bucket" --output text \
    --query "join(' ', [ObjectLockConfiguration.ObjectLockEnabled, ObjectLockConfiguration.Rule.DefaultRetention.Mode])")
  if [ "$lock" != "Enabled COMPLIANCE" ]; then
    echo "Bucket $bucket non verrouille : $lock" >&2
    exit 1
  fi
done

s3api list-buckets --query 'Buckets[].Name' --output text
