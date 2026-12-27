# Every morning, a small function looks at the shop and writes a report.
data "archive_file" "report" {
  type        = "zip"
  source_dir  = "${path.module}/../report/out"
  output_path = "${path.module}/report.zip"
}

data "aws_iam_policy_document" "lambda" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "report" {
  name                 = "docker-shop-report"
  assume_role_policy   = data.aws_iam_policy_document.lambda.json
  permissions_boundary = local.boundary
}

resource "aws_iam_role_policy_attachment" "report" {
  role       = aws_iam_role.report.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

resource "aws_cloudwatch_log_group" "report" {
  name              = "/aws/lambda/docker-shop-report"
  retention_in_days = 3
}

resource "aws_lambda_function" "report" {
  function_name    = "docker-shop-report"
  role             = aws_iam_role.report.arn
  runtime          = "dotnet10"
  architectures    = ["x86_64"]
  handler          = "Report::Report.Function::HandleAsync"
  filename         = data.archive_file.report.output_path
  source_code_hash = data.archive_file.report.output_base64sha256
  memory_size      = 512
  timeout          = 20
  environment { variables = { SHOP = "https://${aws_cloudfront_distribution.shop.domain_name}" } }
  depends_on = [aws_cloudwatch_log_group.report]
}

resource "aws_cloudwatch_event_rule" "morning" {
  name                = "docker-shop-morning"
  schedule_expression = "cron(0 7 * * ? *)"
}

resource "aws_cloudwatch_event_target" "morning" {
  rule = aws_cloudwatch_event_rule.morning.name
  arn  = aws_lambda_function.report.arn
}

resource "aws_lambda_permission" "morning" {
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.report.function_name
  principal     = "events.amazonaws.com"
  source_arn    = aws_cloudwatch_event_rule.morning.arn
}

resource "aws_cloudwatch_metric_alarm" "errors" {
  alarm_name          = "docker-shop-server-errors"
  namespace           = "AWS/ApplicationELB"
  metric_name         = "HTTPCode_Target_5XX_Count"
  dimensions          = { LoadBalancer = aws_lb.shop.arn_suffix }
  statistic           = "Sum"
  period              = 60
  evaluation_periods  = 1
  threshold           = 5
  comparison_operator = "GreaterThanOrEqualToThreshold"
  treat_missing_data  = "notBreaching"
}
