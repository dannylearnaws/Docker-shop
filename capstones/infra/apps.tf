resource "aws_ecr_repository" "caps" {
  name         = "docker-shop-caps"
  force_delete = true
}

resource "aws_cloudwatch_log_group" "caps" {
  name              = "/docker-shop/capstones"
  retention_in_days = 3
}

resource "aws_ecs_cluster" "caps" { name = "docker-shop-caps" }

resource "random_password" "db" {
  length  = 32
  special = false
}

locals {
  image = "${aws_ecr_repository.caps.repository_url}:"
  hub   = "public.ecr.aws/docker/library"

  # In one task, all containers share one computer. So they talk over localhost, each on its own port.
  db    = "Host=localhost;Username=postgres;Password=${random_password.db.result};Database="
  queue = { for name, q in aws_sqs_queue.q : name => q.url }
  topic = { for name, t in aws_sns_topic.t : name => t.arn }

  helpers = {
    db = {
      image   = "${local.hub}/postgres:18-alpine"
      env     = { POSTGRES_PASSWORD = random_password.db.result, POSTGRES_DB = "app" }
      healthy = "pg_isready -U postgres -d app -h localhost"
    }
    redis = { image = "${local.hub}/redis:8-alpine", env = {}, healthy = "redis-cli ping" }
    kafka = {
      image = "apache/kafka:latest"
      env = {
        KAFKA_NODE_ID                                  = "1"
        KAFKA_PROCESS_ROLES                            = "broker,controller"
        KAFKA_LISTENERS                                = "PLAINTEXT://:9092,CONTROLLER://:9093"
        KAFKA_ADVERTISED_LISTENERS                     = "PLAINTEXT://localhost:9092"
        KAFKA_CONTROLLER_LISTENER_NAMES                = "CONTROLLER"
        KAFKA_LISTENER_SECURITY_PROTOCOL_MAP           = "CONTROLLER:PLAINTEXT,PLAINTEXT:PLAINTEXT"
        KAFKA_CONTROLLER_QUORUM_VOTERS                 = "1@localhost:9093"
        KAFKA_OFFSETS_TOPIC_REPLICATION_FACTOR         = "1"
        KAFKA_TRANSACTION_STATE_LOG_REPLICATION_FACTOR = "1"
        KAFKA_TRANSACTION_STATE_LOG_MIN_ISR            = "1"
        KAFKA_NUM_PARTITIONS                           = "3"
        KAFKA_HEAP_OPTS                                = "-Xms512m -Xmx512m"
      }
      healthy = "for t in positions tickets-sold; do /opt/kafka/bin/kafka-topics.sh --bootstrap-server localhost:9092 --create --if-not-exists --topic $t || exit 1; done"
    }
  }

  apps = {
    clinic = {
      port = 8001, cpu = 512, memory = 1024, helpers = ["db"], migrate = "api"
      services = { api = { port = 5001, env = {
        ConnectionStrings__Clinic = "${local.db}app", Queue = local.queue["reminders"], ReminderSeconds = "10"
      } } }
    }
    documents = {
      port = 8002, cpu = 512, memory = 1024, helpers = ["db"], migrate = "api"
      services = { api = { port = 5001, env = {
        ConnectionStrings__Docs = "${local.db}app", Queue = local.queue["documents"]
        Topic                   = local.topic["documents"], Bucket = aws_s3_bucket.documents.bucket
      } } }
    }
    delivery = {
      port     = 8003, cpu = 1024, memory = 3072, helpers = ["kafka", "redis"], migrate = ""
      services = { api = { port = 5001, env = { Kafka = "localhost:9092", ConnectionStrings__Redis = "localhost:6379" } } }
    }
    wallet = {
      port = 8004, cpu = 512, memory = 1024, helpers = ["db"], migrate = "api"
      services = { api = { port = 5001, env = {
        ConnectionStrings__Wallet = "${local.db}app", AlarmQueue = local.queue["big-transfers"]
      } } }
    }
    tickets = {
      port = 8005, cpu = 1024, memory = 3072, helpers = ["kafka", "redis", "db"], migrate = ""
      services = {
        sales = { port = 5001, env = { Kafka = "localhost:9092", ConnectionStrings__Redis = "localhost:6379", Tickets = "100" } }
        orders = { port = 5002, env = {
          Kafka = "localhost:9092", ConnectionStrings__Orders = "${local.db}app"
          Topic = local.topic["tickets"], MailQueue = local.queue["mail"]
        } }
      }
    }
  }

  logs = {
    for name, app in local.apps : name => {
      logDriver = "awslogs"
      options   = { awslogs-group = aws_cloudwatch_log_group.caps.name, awslogs-region = data.aws_region.here.region, awslogs-stream-prefix = name }
    }
  }
  common = {
    AWS__Region = data.aws_region.here.region, AWS_REGION = data.aws_region.here.region
    # The health checks ask the database all the time. Don't write that into the logs.
    "Logging__LogLevel__Microsoft.EntityFrameworkCore" = "Warning"
  }
}

data "aws_iam_policy_document" "ecs" {
  statement {
    actions = ["sts:AssumeRole"]
    principals {
      type        = "Service"
      identifiers = ["ecs-tasks.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "start" {
  name                 = "docker-shop-caps-start"
  assume_role_policy   = data.aws_iam_policy_document.ecs.json
  permissions_boundary = local.boundary
}

resource "aws_iam_role_policy_attachment" "start" {
  role       = aws_iam_role.start.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
}

# One role for each app. The wallet can't read the documents.
resource "aws_iam_role" "app" {
  for_each             = local.apps
  name                 = "docker-shop-caps-${each.key}"
  assume_role_policy   = data.aws_iam_policy_document.ecs.json
  permissions_boundary = local.boundary
}

locals {
  use = ["sqs:SendMessage", "sqs:ReceiveMessage", "sqs:DeleteMessage"]
  may = {
    clinic = [{ Effect = "Allow", Action = local.use, Resource = aws_sqs_queue.q["reminders"].arn }]
    documents = [
      { Effect = "Allow", Action = local.use, Resource = aws_sqs_queue.q["documents"].arn },
      { Effect = "Allow", Action = ["sns:Publish"], Resource = aws_sns_topic.t["documents"].arn },
      { Effect = "Allow", Action = ["s3:GetObject", "s3:PutObject"], Resource = "${aws_s3_bucket.documents.arn}/*" }
    ]
    wallet = [
      { Effect = "Allow", Action = local.use, Resource = aws_sqs_queue.q["big-transfers"].arn },
      { Effect = "Allow", Action = ["events:PutEvents"], Resource = "arn:aws:events:${data.aws_region.here.region}:${data.aws_caller_identity.me.account_id}:event-bus/default" }
    ]
    tickets = [
      { Effect = "Allow", Action = local.use, Resource = aws_sqs_queue.q["mail"].arn },
      { Effect = "Allow", Action = ["sns:Publish"], Resource = aws_sns_topic.t["tickets"].arn }
    ]
  }
}

resource "aws_iam_role_policy" "app" {
  for_each = local.may
  name     = "messages"
  role     = aws_iam_role.app[each.key].id
  policy   = jsonencode({ Version = "2012-10-17", Statement = each.value })
}

resource "aws_ecs_task_definition" "app" {
  for_each                 = local.apps
  family                   = "docker-shop-caps-${each.key}"
  requires_compatibilities = ["FARGATE"]
  network_mode             = "awsvpc"
  cpu                      = each.value.cpu
  memory                   = each.value.memory
  execution_role_arn       = aws_iam_role.start.arn
  task_role_arn            = aws_iam_role.app[each.key].arn

  container_definitions = jsonencode(concat(
    [for h in each.value.helpers : {
      name        = h, image = local.helpers[h].image, essential = true, logConfiguration = local.logs[each.key]
      environment = [for k, v in local.helpers[h].env : { name = k, value = v }]
      healthCheck = { command = ["CMD-SHELL", local.helpers[h].healthy], interval = 10, timeout = 20, retries = 10, startPeriod = 20 }
    }],
    [for m in compact([each.value.migrate]) : {
      name             = "migrate", image = "${local.image}${each.key}-${m}-${var.tag}", essential = false, command = ["--migrate"]
      environment      = [for k, v in merge(local.common, each.value.services[m].env) : { name = k, value = v }]
      dependsOn        = [for h in each.value.helpers : { containerName = h, condition = "HEALTHY" }]
      logConfiguration = local.logs[each.key]
    }],
    [for s, c in each.value.services : {
      name        = s, image = "${local.image}${each.key}-${s}-${var.tag}", essential = true
      environment = [for k, v in merge(local.common, { ASPNETCORE_HTTP_PORTS = tostring(c.port) }, c.env) : { name = k, value = v }]
      dependsOn = concat(
        [for h in each.value.helpers : { containerName = h, condition = "HEALTHY" }],
        [for m in compact([each.value.migrate]) : { containerName = "migrate", condition = "SUCCESS" }]
      )
      logConfiguration = local.logs[each.key]
    }],
    [{
      name = "web", image = "${local.image}${each.key}-web-${var.tag}", essential = true, portMappings = [{ containerPort = 8080 }]
      # In compose, each service has its own name. Here, it's localhost and a port.
      command = ["sh", "-c", join(" && ", concat(
        [for s, c in each.value.services : "sed -i 's/${s}:8080/127.0.0.1:${c.port}/' /etc/nginx/conf.d/default.conf"],
        ["exec nginx -g 'daemon off;'"]
      ))]
      dependsOn        = [for s, c in each.value.services : { containerName = s, condition = "START" }]
      logConfiguration = local.logs[each.key]
    }]
  ))
}

resource "aws_lb" "caps" {
  name            = "docker-shop-caps"
  subnets         = aws_subnet.public[*].id
  security_groups = [aws_security_group.balancer.id]
}

resource "aws_lb_target_group" "app" {
  for_each             = local.apps
  name                 = "docker-shop-caps-${each.key}"
  port                 = 8080
  protocol             = "HTTP"
  target_type          = "ip"
  vpc_id               = aws_vpc.caps.id
  deregistration_delay = 10
  health_check {
    path              = "/"
    interval          = 10
    healthy_threshold = 2
  }
}

resource "aws_lb_listener" "app" {
  for_each          = local.apps
  load_balancer_arn = aws_lb.caps.arn
  port              = each.value.port
  default_action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.app[each.key].arn
  }
}

resource "aws_ecs_service" "app" {
  for_each                          = local.apps
  name                              = each.key
  cluster                           = aws_ecs_cluster.caps.id
  task_definition                   = aws_ecs_task_definition.app[each.key].arn
  desired_count                     = var.copies
  launch_type                       = "FARGATE"
  health_check_grace_period_seconds = 180
  wait_for_steady_state             = true
  deployment_circuit_breaker {
    enable   = true
    rollback = true
  }
  network_configuration {
    subnets          = aws_subnet.public[*].id
    security_groups  = [aws_security_group.app.id]
    assign_public_ip = true
  }
  load_balancer {
    target_group_arn = aws_lb_target_group.app[each.key].arn
    container_name   = "web"
    container_port   = 8080
  }
  depends_on = [aws_lb_listener.app, aws_route_table_association.public, aws_iam_role_policy.app, aws_iam_role_policy_attachment.start]
}

data "aws_cloudfront_cache_policy" "never" { name = "Managed-CachingDisabled" }
data "aws_cloudfront_origin_request_policy" "all" { name = "Managed-AllViewer" }

resource "aws_cloudfront_distribution" "app" {
  for_each    = local.apps
  enabled     = true
  price_class = "PriceClass_100"
  comment     = "docker-shop-caps-${each.key}"
  origin {
    origin_id   = "app"
    domain_name = aws_lb.caps.dns_name
    custom_origin_config {
      http_port              = each.value.port
      https_port             = 443
      origin_protocol_policy = "http-only"
      origin_ssl_protocols   = ["TLSv1.2"]
    }
  }
  default_cache_behavior {
    target_origin_id         = "app"
    viewer_protocol_policy   = "redirect-to-https"
    allowed_methods          = ["GET", "HEAD", "OPTIONS", "PUT", "POST", "PATCH", "DELETE"]
    cached_methods           = ["GET", "HEAD"]
    cache_policy_id          = data.aws_cloudfront_cache_policy.never.id
    origin_request_policy_id = data.aws_cloudfront_origin_request_policy.all.id
  }
  restrictions {
    geo_restriction { restriction_type = "none" }
  }
  viewer_certificate { cloudfront_default_certificate = true }
}
