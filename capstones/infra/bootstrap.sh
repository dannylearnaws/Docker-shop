#!/bin/bash
# Run this once in AWS CloudShell, after infra/bootstrap.sh of the shop.
# It adds what the capstones need. Everything is still limited to names that begin with docker-shop-caps.
set -euo pipefail
region=eu-north-1
account=$(aws sts get-caller-identity --query Account --output text)
here="$region:$account"
aws iam get-role --role-name docker-shop-github > /dev/null

cat > /tmp/caps-boundary.json <<JSON
{ "Version": "2012-10-17", "Statement": [
  { "Effect": "Allow", "Action": ["sqs:SendMessage", "sqs:ReceiveMessage", "sqs:DeleteMessage"], "Resource": "arn:aws:sqs:$here:docker-shop-caps-*" },
  { "Effect": "Allow", "Action": "sns:Publish", "Resource": "arn:aws:sns:$here:docker-shop-caps-*" },
  { "Effect": "Allow", "Action": ["s3:GetObject", "s3:PutObject"], "Resource": "arn:aws:s3:::docker-shop-caps-*/*" },
  { "Effect": "Allow", "Action": "events:PutEvents", "Resource": "arn:aws:events:$here:event-bus/default" },
  { "Effect": "Allow", "Action": ["logs:CreateLogStream", "logs:PutLogEvents"], "Resource": "arn:aws:logs:$here:log-group:/docker-shop/*" },
  { "Effect": "Allow", "Action": ["ecr:GetAuthorizationToken", "ecr:BatchCheckLayerAvailability", "ecr:GetDownloadUrlForLayer", "ecr:BatchGetImage"], "Resource": "*" } ] }
JSON
boundary=$(aws iam create-policy --policy-name docker-shop-caps-boundary --policy-document file:///tmp/caps-boundary.json \
  --tags Key=Project,Value=docker-shop --query Policy.Arn --output text)

cat > /tmp/caps-work.json <<JSON
{ "Version": "2012-10-17", "Statement": [
  { "Effect": "Allow", "Action": ["sqs:*", "sns:*", "ecs:*", "elasticloadbalancing:*", "ecr:*"], "Resource": [
      "arn:aws:sqs:$here:docker-shop-caps-*", "arn:aws:sns:$here:docker-shop-caps-*",
      "arn:aws:ecs:$here:cluster/docker-shop-caps", "arn:aws:ecs:$here:service/docker-shop-caps/*", "arn:aws:ecs:$here:task/docker-shop-caps/*",
      "arn:aws:elasticloadbalancing:$here:*/app/docker-shop-caps/*", "arn:aws:ecr:$here:repository/docker-shop-caps" ] },
  { "Effect": "Allow", "Action": ["iam:CreateRole", "iam:PutRolePolicy", "iam:AttachRolePolicy"],
    "Resource": "arn:aws:iam::$account:role/docker-shop-caps-*",
    "Condition": { "StringEquals": { "iam:PermissionsBoundary": "$boundary" } } } ] }
JSON
aws iam put-role-policy --role-name docker-shop-github --policy-name only-the-capstones --policy-document file:///tmp/caps-work.json
echo "CAPSTONES READY"
