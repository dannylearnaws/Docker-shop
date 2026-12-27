#!/bin/bash
# Run this once in AWS CloudShell. It lets GitHub Actions in ONE repository manage the things
# of this course, and nothing else in the account. There are no stored keys.
# Usage: bash bootstrap.sh "<who GitHub says it is>"
set -euo pipefail
who=$1
region=eu-north-1
account=$(aws sts get-caller-identity --query Account --output text)
bucket=docker-shop-state-$account
here="$region:$account"

aws iam create-open-id-connect-provider --url https://token.actions.githubusercontent.com \
  --client-id-list sts.amazonaws.com --tags Key=Project,Value=docker-shop > /dev/null

# 1. The most that any role of the shop may ever do
cat > /tmp/boundary.json <<JSON
{ "Version": "2012-10-17", "Statement": [
  { "Effect": "Allow", "Action": "secretsmanager:GetSecretValue", "Resource": "arn:aws:secretsmanager:$here:secret:docker-shop/*" },
  { "Effect": "Allow", "Action": ["logs:CreateLogGroup", "logs:CreateLogStream", "logs:PutLogEvents"], "Resource": "*" },
  { "Effect": "Allow", "Action": ["ecr:GetAuthorizationToken", "ecr:BatchCheckLayerAvailability", "ecr:GetDownloadUrlForLayer", "ecr:BatchGetImage"], "Resource": "*" } ] }
JSON
boundary=$(aws iam create-policy --policy-name docker-shop-boundary --policy-document file:///tmp/boundary.json \
  --tags Key=Project,Value=docker-shop --query Policy.Arn --output text)

# 2. What GitHub may do
cat > /tmp/work.json <<JSON
{ "Version": "2012-10-17", "Statement": [
  { "Sid": "Look", "Effect": "Allow", "Resource": "*", "Action": [
      "ec2:Describe*", "ec2:GetManagedPrefixListEntries", "elasticloadbalancing:Describe*", "ecs:Describe*", "ecs:List*",
      "rds:Describe*", "rds:ListTagsForResource", "logs:Describe*", "logs:ListTagsForResource", "cloudwatch:DescribeAlarms",
      "cloudwatch:ListTagsForResource", "tag:GetResources", "ecr:GetAuthorizationToken" ] },
  { "Sid": "NetworkCreate", "Effect": "Allow", "Resource": "*", "Action": [
      "ec2:CreateVpc", "ec2:CreateSubnet", "ec2:CreateInternetGateway", "ec2:CreateRouteTable", "ec2:CreateSecurityGroup" ] },
  { "Sid": "NetworkLabels", "Effect": "Allow", "Resource": "*", "Action": "ec2:CreateTags",
    "Condition": { "StringEquals": { "ec2:CreateAction": ["CreateVpc", "CreateSubnet", "CreateInternetGateway", "CreateRouteTable", "CreateSecurityGroup"] } } },
  { "Sid": "NetworkChangeOnlyOurs", "Effect": "Allow", "Resource": "*", "Action": [
      "ec2:Delete*", "ec2:ModifyVpcAttribute", "ec2:ModifySubnetAttribute", "ec2:AttachInternetGateway", "ec2:DetachInternetGateway",
      "ec2:CreateRoute", "ec2:AssociateRouteTable", "ec2:DisassociateRouteTable", "ec2:AuthorizeSecurityGroup*", "ec2:RevokeSecurityGroup*" ],
    "Condition": { "StringEquals": { "aws:ResourceTag/Project": "docker-shop" } } },
  { "Sid": "OnlyOurNames", "Effect": "Allow", "Action": [
      "elasticloadbalancing:*", "ecs:*", "ecr:*", "rds:*", "secretsmanager:*", "s3:*", "lambda:*", "events:*", "logs:*", "cloudwatch:*" ],
    "Resource": [
      "arn:aws:elasticloadbalancing:$here:*/app/docker-shop/*", "arn:aws:elasticloadbalancing:$here:targetgroup/docker-shop-*",
      "arn:aws:ecs:$here:cluster/docker-shop", "arn:aws:ecs:$here:service/docker-shop/*", "arn:aws:ecs:$here:task/docker-shop/*",
      "arn:aws:ecs:$here:task-definition/docker-shop-*", "arn:aws:ecr:$here:repository/docker-shop-*",
      "arn:aws:rds:$here:db:docker-shop", "arn:aws:rds:$here:subgrp:docker-shop",
      "arn:aws:secretsmanager:$here:secret:docker-shop/*", "arn:aws:s3:::docker-shop-*",
      "arn:aws:lambda:$here:function:docker-shop-*", "arn:aws:events:$here:rule/docker-shop-*",
      "arn:aws:logs:$here:log-group:/docker-shop/*", "arn:aws:logs:$here:log-group:/aws/lambda/docker-shop-*",
      "arn:aws:cloudwatch:$here:alarm:docker-shop-*" ] },
  { "Sid": "NoFinerSetting", "Effect": "Allow", "Resource": "*", "Action": ["ecs:DeregisterTaskDefinition", "cloudfront:*"] },
  { "Sid": "RolesOnlyInsideTheBoundary", "Effect": "Allow", "Resource": "arn:aws:iam::$account:role/docker-shop-*",
    "Action": ["iam:CreateRole", "iam:PutRolePolicy", "iam:AttachRolePolicy"],
    "Condition": { "StringEquals": { "iam:PermissionsBoundary": "$boundary" } } },
  { "Sid": "Roles", "Effect": "Allow", "Resource": "arn:aws:iam::$account:role/docker-shop-*", "Action": [
      "iam:GetRole*", "iam:ListRole*", "iam:ListAttachedRolePolicies", "iam:ListInstanceProfilesForRole", "iam:TagRole",
      "iam:DeleteRole", "iam:DeleteRolePolicy", "iam:DetachRolePolicy", "iam:PassRole" ] },
  { "Sid": "NeverItself", "Effect": "Deny", "Resource": "arn:aws:iam::$account:role/docker-shop-github",
    "Action": ["iam:Put*", "iam:Attach*", "iam:Detach*", "iam:Delete*", "iam:Tag*", "iam:PassRole"] } ] }
JSON
cat > /tmp/trust.json <<JSON
{ "Version": "2012-10-17", "Statement": [{
  "Effect": "Allow",
  "Principal": { "Federated": "arn:aws:iam::$account:oidc-provider/token.actions.githubusercontent.com" },
  "Action": "sts:AssumeRoleWithWebIdentity",
  "Condition": { "StringEquals": {
    "token.actions.githubusercontent.com:aud": "sts.amazonaws.com",
    "token.actions.githubusercontent.com:sub": "$who" } } }] }
JSON
aws iam create-role --role-name docker-shop-github --assume-role-policy-document file:///tmp/trust.json \
  --tags Key=Project,Value=docker-shop > /dev/null
python3 -c "import json;print(json.dumps(json.load(open('/tmp/work.json')),separators=(',',':')))" > /tmp/work.min.json
aws iam put-role-policy --role-name docker-shop-github --policy-name only-the-shop --policy-document file:///tmp/work.min.json

# 3. A place for Terraform's notes
aws s3api create-bucket --bucket "$bucket" --region $region --create-bucket-configuration LocationConstraint=$region > /dev/null
aws s3api put-bucket-versioning --bucket "$bucket" --versioning-configuration Status=Enabled
aws s3api put-bucket-tagging --bucket "$bucket" --tagging 'TagSet=[{Key=Project,Value=docker-shop}]'
echo "SETUP DONE"
