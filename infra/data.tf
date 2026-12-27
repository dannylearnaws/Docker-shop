resource "random_password" "database" {
  length  = 32
  special = false
}

resource "aws_db_subnet_group" "shop" {
  name       = "docker-shop"
  subnet_ids = aws_subnet.private[*].id
}

resource "aws_db_instance" "shop" {
  identifier             = "docker-shop"
  engine                 = "postgres"
  engine_version         = "17"
  instance_class         = "db.t4g.micro"
  allocated_storage      = 20
  db_name                = "shop"
  username               = "shop"
  password               = random_password.database.result
  db_subnet_group_name   = aws_db_subnet_group.shop.name
  vpc_security_group_ids = [aws_security_group.database.id]
  publicly_accessible    = false
  storage_encrypted      = true

  # Fine for a lesson. In production, keep backups and a final snapshot.
  backup_retention_period = 0
  skip_final_snapshot     = true
}

resource "aws_secretsmanager_secret" "connection" {
  name                    = "docker-shop/connection"
  recovery_window_in_days = 0
}

resource "aws_secretsmanager_secret_version" "connection" {
  secret_id     = aws_secretsmanager_secret.connection.id
  secret_string = "Host=${aws_db_instance.shop.address};Database=shop;Username=shop;Password=${random_password.database.result};SSL Mode=Require"
}
