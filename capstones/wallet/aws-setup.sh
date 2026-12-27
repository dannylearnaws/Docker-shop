#!/bin/sh
set -e
awslocal sqs create-queue --queue-name big-transfers
awslocal events put-rule --name big-transfers --event-pattern '{
  "source": ["wallet"],
  "detail-type": ["MoneySent"],
  "detail": { "Amount": [{ "numeric": [">=", 50] }] }
}'
awslocal events put-targets --rule big-transfers \
  --targets Id=1,Arn=arn:aws:sqs:us-east-1:000000000000:big-transfers
touch /tmp/ready
