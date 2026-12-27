resource "aws_ecr_repository" "api" {
  name         = "docker-shop-api"
  force_delete = true
  image_scanning_configuration { scan_on_push = true }
}

resource "aws_cloudwatch_log_group" "api" {
  name              = "/docker-shop/api"
  retention_in_days = 3
}

resource "aws_ecs_cluster" "shop" { name = "docker-shop" }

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
  name                 = "docker-shop-start"
  assume_role_policy   = data.aws_iam_policy_document.ecs.json
  permissions_boundary = local.boundary
}

resource "aws_iam_role_policy_attachment" "start" {
  role       = aws_iam_role.start.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
}

resource "aws_iam_role_policy" "secret" {
  name = "read-one-secret"
  role = aws_iam_role.start.id
  policy = jsonencode({
    Version   = "2012-10-17"
    Statement = [{ Effect = "Allow", Action = "secretsmanager:GetSecretValue", Resource = aws_secretsmanager_secret.connection.arn }]
  })
}

locals {
  logs = {
    logDriver = "awslogs"
    options = {
      awslogs-group         = aws_cloudwatch_log_group.api.name
      awslogs-region        = data.aws_region.here.region
      awslogs-stream-prefix = "shop"
    }
  }
  api = {
    image            = "${aws_ecr_repository.api.repository_url}:${var.tag}"
    logConfiguration = local.logs
    secrets          = [{ name = "ConnectionStrings__Shop", valueFrom = aws_secretsmanager_secret.connection.arn }]
    environment = [
      { name = "ConnectionStrings__Redis", value = "localhost:6379" },
      # The health check asks the database all the time. Don't write that into the logs.
      { name = "Logging__LogLevel__Microsoft.EntityFrameworkCore", value = "Warning" }
    ]
  }
}

resource "aws_ecs_task_definition" "api" {
  family                   = "docker-shop-api"
  requires_compatibilities = ["FARGATE"]
  network_mode             = "awsvpc"
  cpu                      = 256
  memory                   = 512
  execution_role_arn       = aws_iam_role.start.arn
  depends_on               = [aws_secretsmanager_secret_version.connection]

  container_definitions = jsonencode([
    { name = "redis", image = "public.ecr.aws/docker/library/redis:8-alpine", essential = true, logConfiguration = local.logs },
    merge(local.api, { name = "migrate", command = ["--migrate"], essential = false }),
    merge(local.api, {
      name         = "api"
      essential    = true
      portMappings = [{ containerPort = 8080 }]
      dependsOn = [
        { containerName = "migrate", condition = "SUCCESS" },
        { containerName = "redis", condition = "START" }
      ]
    })
  ])
}

resource "aws_lb" "shop" {
  name            = "docker-shop"
  subnets         = aws_subnet.public[*].id
  security_groups = [aws_security_group.balancer.id]
}

resource "aws_lb_target_group" "api" {
  name                 = "docker-shop-api"
  port                 = 8080
  protocol             = "HTTP"
  target_type          = "ip"
  vpc_id               = aws_vpc.shop.id
  deregistration_delay = 10
  health_check {
    path              = "/health"
    interval          = 10
    healthy_threshold = 2
  }
}

resource "aws_lb_listener" "http" {
  load_balancer_arn = aws_lb.shop.arn
  port              = 80
  default_action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.api.arn
  }
}

resource "aws_ecs_service" "api" {
  name                              = "api"
  cluster                           = aws_ecs_cluster.shop.id
  task_definition                   = aws_ecs_task_definition.api.arn
  desired_count                     = var.copies
  launch_type                       = "FARGATE"
  health_check_grace_period_seconds = 90
  wait_for_steady_state             = true

  # If the new version does not get healthy, ECS goes back to the old one by itself.
  deployment_circuit_breaker {
    enable   = true
    rollback = true
  }
  network_configuration {
    subnets          = aws_subnet.public[*].id
    security_groups  = [aws_security_group.api.id]
    assign_public_ip = true
  }
  load_balancer {
    target_group_arn = aws_lb_target_group.api.arn
    container_name   = "api"
    container_port   = 8080
  }
  depends_on = [aws_lb_listener.http, aws_route_table_association.public]
}
