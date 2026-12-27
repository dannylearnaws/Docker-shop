#!/bin/sh
set -e
awslocal s3 mb s3://documents
awslocal s3api put-bucket-cors --bucket documents --cors-configuration '{
  "CORSRules": [{ "AllowedOrigins": ["http://localhost:8080"], "AllowedMethods": ["PUT"], "AllowedHeaders": ["*"] }]
}'
awslocal sqs create-queue --queue-name failed
awslocal sqs create-queue --queue-name documents --attributes '{
  "RedrivePolicy": "{\"deadLetterTargetArn\":\"arn:aws:sqs:us-east-1:000000000000:failed\",\"maxReceiveCount\":\"3\"}"
}'
awslocal sns create-topic --name documents
awslocal sns subscribe --topic-arn arn:aws:sns:us-east-1:000000000000:documents --protocol sqs \
  --notification-endpoint arn:aws:sqs:us-east-1:000000000000:documents --attributes RawMessageDelivery=true
touch /tmp/ready
