# The real queues, topics and files. On your own computer, LocalStack plays these parts.
resource "aws_sqs_queue" "q" {
  for_each = toset(["reminders", "documents", "failed", "big-transfers", "mail"])
  name     = "docker-shop-caps-${each.key}"
}

resource "aws_sqs_queue_redrive_policy" "documents" {
  queue_url      = aws_sqs_queue.q["documents"].id
  redrive_policy = jsonencode({ deadLetterTargetArn = aws_sqs_queue.q["failed"].arn, maxReceiveCount = 3 })
}

resource "aws_sns_topic" "t" {
  for_each = toset(["documents", "tickets"])
  name     = "docker-shop-caps-${each.key}"
}

locals { topic_to_queue = { documents = "documents", tickets = "mail" } }

resource "aws_sns_topic_subscription" "s" {
  for_each             = local.topic_to_queue
  topic_arn            = aws_sns_topic.t[each.key].arn
  protocol             = "sqs"
  endpoint             = aws_sqs_queue.q[each.value].arn
  raw_message_delivery = true
}

# A topic may write into its queue. Without this, the messages just disappear.
resource "aws_sqs_queue_policy" "topic" {
  for_each  = local.topic_to_queue
  queue_url = aws_sqs_queue.q[each.value].id
  policy = jsonencode({ Version = "2012-10-17", Statement = [{
    Effect    = "Allow", Principal = { Service = "sns.amazonaws.com" }, Action = "sqs:SendMessage"
    Resource  = aws_sqs_queue.q[each.value].arn
    Condition = { ArnEquals = { "aws:SourceArn" = aws_sns_topic.t[each.key].arn } }
  }] })
}

resource "aws_cloudwatch_event_rule" "big" {
  name = "docker-shop-caps-big-transfers"
  event_pattern = jsonencode({
    source = ["wallet"], "detail-type" = ["MoneySent"], detail = { Amount = [{ numeric = [">=", 50] }] }
  })
}

resource "aws_cloudwatch_event_target" "big" {
  rule = aws_cloudwatch_event_rule.big.name
  arn  = aws_sqs_queue.q["big-transfers"].arn
}

resource "aws_sqs_queue_policy" "rule" {
  queue_url = aws_sqs_queue.q["big-transfers"].id
  policy = jsonencode({ Version = "2012-10-17", Statement = [{
    Effect    = "Allow", Principal = { Service = "events.amazonaws.com" }, Action = "sqs:SendMessage"
    Resource  = aws_sqs_queue.q["big-transfers"].arn
    Condition = { ArnEquals = { "aws:SourceArn" = aws_cloudwatch_event_rule.big.arn } }
  }] })
}

resource "aws_s3_bucket" "documents" {
  bucket_prefix = "docker-shop-caps-documents-"
  force_destroy = true
}

resource "aws_s3_bucket_public_access_block" "documents" {
  bucket                  = aws_s3_bucket.documents.id
  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_cors_configuration" "documents" {
  bucket = aws_s3_bucket.documents.id
  cors_rule {
    allowed_origins = ["https://${aws_cloudfront_distribution.app["documents"].domain_name}"]
    allowed_methods = ["PUT"]
    allowed_headers = ["*"]
  }
}
