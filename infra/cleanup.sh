#!/bin/bash
# Run this in AWS CloudShell AFTER the workflow "AWS: destroy" is green.
# It removes the last things that Terraform can't remove itself, and then looks for leftovers.
set -uo pipefail
region=eu-north-1
account=$(aws sts get-caller-identity --query Account --output text)
bucket=docker-shop-state-$account

for notes in shop capstones; do
  aws s3api head-object --bucket "$bucket" --key "$notes.tfstate" > /dev/null 2>&1 || continue
  left=$(aws s3 cp "s3://$bucket/$notes.tfstate" - | python3 -c "import sys,json; print(len([r for r in json.load(sys.stdin)['resources'] if r['mode']=='managed']))")
  if [ "$left" != "0" ]; then echo "STOP: Terraform still knows ${left:-an unknown number of} things in $notes. Run destroy first."; exit 1; fi
done

python3 - "$bucket" <<'PY'
import json, subprocess, sys
b = sys.argv[1]
def aws(*a): return subprocess.run(["aws", *a, "--output", "json"], capture_output=True, text=True).stdout
v = json.loads(aws("s3api", "list-object-versions", "--bucket", b) or "{}")
for o in v.get("Versions", []) + v.get("DeleteMarkers", []):
    aws("s3api", "delete-object", "--bucket", b, "--key", o["Key"], "--version-id", o["VersionId"])
PY
aws s3api delete-bucket --bucket "$bucket" --region $region
for policy in $(aws iam list-role-policies --role-name docker-shop-github --query PolicyNames --output text); do
  aws iam delete-role-policy --role-name docker-shop-github --policy-name "$policy"
done
aws iam delete-role --role-name docker-shop-github
for name in docker-shop-boundary docker-shop-caps-boundary; do
  aws iam delete-policy --policy-arn "arn:aws:iam::$account:policy/$name" 2>/dev/null
done
aws iam delete-open-id-connect-provider --open-id-connect-provider-arn "arn:aws:iam::$account:oidc-provider/token.actions.githubusercontent.com"

echo "Still there with our label (deleted things can stay in this list for a while):"
aws resourcegroupstaggingapi get-resources --region $region --tag-filters Key=Project,Values=docker-shop --query 'ResourceTagMappingList[].ResourceARN' --output text | tr '\t' '\n'
echo "CLEANUP DONE"
