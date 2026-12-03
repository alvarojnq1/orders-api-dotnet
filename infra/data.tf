# ---- PostgreSQL (RDS) ----

resource "random_password" "db" {
  length  = 32
  special = false # evita escapar caracteres na connection string
}

resource "aws_db_subnet_group" "main" {
  name       = var.project
  subnet_ids = aws_subnet.private[*].id
}

resource "aws_db_instance" "postgres" {
  identifier             = var.project
  engine                 = "postgres"
  engine_version         = "17"
  instance_class         = "db.t4g.micro"
  allocated_storage      = 20
  storage_type           = "gp3"
  storage_encrypted      = true
  db_name                = "orders"
  username               = "orders"
  password               = random_password.db.result
  db_subnet_group_name   = aws_db_subnet_group.main.name
  vpc_security_group_ids = [aws_security_group.data.id]
  publicly_accessible    = false

  # Ambiente de portfólio: destrói rápido e sem snapshot final.
  # Em produção: multi_az = true, backup_retention_period >= 7, deletion_protection = true.
  backup_retention_period = 1
  skip_final_snapshot     = true
  apply_immediately       = true
}

# ---- Redis (ElastiCache, engine Valkey: compatível com Redis e ~20% mais barato) ----

resource "aws_elasticache_subnet_group" "main" {
  name       = var.project
  subnet_ids = aws_subnet.private[*].id
}

resource "aws_elasticache_replication_group" "redis" {
  replication_group_id       = var.project
  description                = "Payment queue (Streams) and order cache"
  engine                     = "valkey"
  engine_version             = "8.0"
  node_type                  = "cache.t4g.micro"
  num_cache_clusters         = 1 # um nó só; em produção, 2+ com failover automático
  subnet_group_name          = aws_elasticache_subnet_group.main.name
  security_group_ids         = [aws_security_group.data.id]
  at_rest_encryption_enabled = true
  transit_encryption_enabled = true
}

# ---- Segredos: injetados como variáveis de ambiente nas tasks, nunca no código ----

resource "random_password" "jwt" {
  length  = 64
  special = false
}

resource "aws_secretsmanager_secret" "app" {
  name                    = "${var.project}/app"
  recovery_window_in_days = 0 # permite recriar com o mesmo nome logo após um destroy
}

resource "aws_secretsmanager_secret_version" "app" {
  secret_id = aws_secretsmanager_secret.app.id
  secret_string = jsonencode({
    ConnectionStrings__Orders = "Host=${aws_db_instance.postgres.address};Database=orders;Username=orders;Password=${random_password.db.result};SSL Mode=Require"
    ConnectionStrings__Redis  = "${aws_elasticache_replication_group.redis.primary_endpoint_address}:6379,ssl=true"
    Jwt__Key                  = random_password.jwt.result
  })
}
