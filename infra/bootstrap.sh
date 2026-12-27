#!/bin/bash
# Run this once in AWS CloudShell. It lets GitHub Actions in ONE repository work in this account,
# without any stored keys. Usage: bash bootstrap.sh <github-owner>/<repository>
set -euo pipefail
repo=$1
region=eu-central-1
account=$(aws sts get-caller-identity --query Account --output text)
bucket=docker-shop-state-$account

aws iam create-open-id-connect-provider --url https://token.actions.githubusercontent.com \
  --client-id-list sts.amazonaws.com --tags Key=Project,Value=docker-shop > /dev/null 2>&1 || echo "GitHub is already known"

cat > /tmp/trust.json <<JSON
{ "Version": "2012-10-17", "Statement": [{
  "Effect": "Allow",
  "Principal": { "Federated": "arn:aws:iam::$account:oidc-provider/token.actions.githubusercontent.com" },
  "Action": "sts:AssumeRoleWithWebIdentity",
  "Condition": { "StringEquals": {
    "token.actions.githubusercontent.com:aud": "sts.amazonaws.com",
    "token.actions.githubusercontent.com:sub": "repo:$repo:environment:aws" } } }] }
JSON
cat > /tmp/iam.json <<JSON
{ "Version": "2012-10-17", "Statement": [
  { "Effect": "Allow", "Action": ["iam:*Role", "iam:*RolePolicy", "iam:*RolePolicies", "iam:*RoleTags", "iam:ListInstanceProfilesForRole", "iam:UpdateAssumeRolePolicy"],
    "Resource": "arn:aws:iam::$account:role/docker-shop-*" },
  { "Effect": "Deny", "Action": "iam:*", "Resource": "arn:aws:iam::$account:role/docker-shop-github" } ] }
JSON
aws iam create-role --role-name docker-shop-github --assume-role-policy-document file:///tmp/trust.json \
  --max-session-duration 7200 --tags Key=Project,Value=docker-shop > /dev/null
aws iam attach-role-policy --role-name docker-shop-github --policy-arn arn:aws:iam::aws:policy/PowerUserAccess
aws iam put-role-policy --role-name docker-shop-github --policy-name shop-roles --policy-document file:///tmp/iam.json

aws s3api create-bucket --bucket "$bucket" --region $region --create-bucket-configuration LocationConstraint=$region > /dev/null
aws s3api put-bucket-versioning --bucket "$bucket" --versioning-configuration Status=Enabled
aws s3api put-bucket-tagging --bucket "$bucket" --tagging 'TagSet=[{Key=Project,Value=docker-shop}]'

echo "Done. Give this number to the course: $account"
