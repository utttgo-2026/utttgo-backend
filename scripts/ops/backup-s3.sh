#!/usr/bin/env bash
set -Eeuo pipefail

# Non-destructive copy of current S3 objects to a separate backup bucket.
# Credentials must come from the AWS CLI profile/role environment, never this file.

: "${S3_SOURCE_BUCKET:?Set S3_SOURCE_BUCKET to the source bucket name}"
: "${S3_BACKUP_BUCKET:?Set S3_BACKUP_BUCKET to a separate backup bucket name}"
: "${AWS_REGION:=us-east-2}"
: "${S3_BACKUP_PREFIX:=images}"
: "${AWS_PROFILE:=}"

if [[ "$S3_SOURCE_BUCKET" == "$S3_BACKUP_BUCKET" ]]; then
  echo "S3_SOURCE_BUCKET and S3_BACKUP_BUCKET must be different" >&2
  exit 2
fi

timestamp="$(date -u +%Y%m%dT%H%M%SZ)"
destination="s3://${S3_BACKUP_BUCKET%/}/${S3_BACKUP_PREFIX#/}/${timestamp}/"
aws_args=(--region "$AWS_REGION")
if [[ -n "$AWS_PROFILE" ]]; then
  aws_args+=(--profile "$AWS_PROFILE")
fi

echo "Copying s3://${S3_SOURCE_BUCKET%/}/ to ${destination}"
aws s3 sync "s3://${S3_SOURCE_BUCKET%/}/" "$destination" \
  "${aws_args[@]}" \
  --only-show-errors \
  --sse AES256

echo "S3 backup completed: ${destination}"
