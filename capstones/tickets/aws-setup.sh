#!/bin/sh
set -e
awslocal sns create-topic --name tickets
awslocal sqs create-queue --queue-name mail
awslocal sns subscribe --topic-arn arn:aws:sns:us-east-1:000000000000:tickets --protocol sqs \
  --notification-endpoint arn:aws:sqs:us-east-1:000000000000:mail --attributes RawMessageDelivery=true
touch /tmp/ready
