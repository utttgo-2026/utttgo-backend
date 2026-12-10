# =============================================================================
# UTTT-GO Backend — main.tf (AWS Free Tier, constitución v2.6 / DEC-018/020/021)
# Alcance: hasta dos EC2 t3.micro (primaria con EIP, secundaria en otra AZ; DEC-025), SG 80/443 (22 cerrado), S3 privado con CORS
# estricto, Instance Profile con CloudWatch Logs y SSM, log group, alarms/SNS y Budget $0.
# Sin ALB/ASG/ElastiCache/RDS a propósito. Sin secretos en este código.
# =============================================================================

terraform {
  required_version = ">= 1.9.0"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.7"
    }
  }

  # Bucket, key, region, DynamoDB table and encryption are supplied with
  # -backend-config. No environment-specific or sensitive values belong here.
  backend "s3" {}
}

provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project     = var.project_name
      Environment = var.environment
      ManagedBy   = "terraform"
    }
  }
}

# -----------------------------------------------------------------------------
# Data sources
# -----------------------------------------------------------------------------

# Canonical publishes the Ubuntu 24.04 LTS (noble) server AMI. Both the
# ssd-gp3 and legacy ssd naming variants are accepted to survive image revamps.
data "aws_ami" "ubuntu_2404" {
  most_recent = true
  owners      = ["099720109477"]

  filter {
    name = "name"
    values = [
      "ubuntu/images/hvm-ssd-gp3/ubuntu-noble-24.04-amd64-server-*",
      "ubuntu/images/hvm-ssd/ubuntu-noble-24.04-amd64-server-*",
    ]
  }

  filter {
    name   = "virtualization-type"
    values = ["hvm"]
  }
}

data "aws_vpc" "default" {
  default = true
}

data "aws_caller_identity" "current" {}

# -----------------------------------------------------------------------------
# Network: security group restricted to HTTP/HTTPS.
# SSH (22) queda CERRADO: la administracion de la instancia y el despliegue CD-1
# se hacen por AWS Systems Manager (Session Manager / send-command), sin claves
# SSH en la instancia ni en los secretos del repositorio (DEC-020).
#
# El `description` NO se modifica: en el proveedor de AWS es ForceNew y cambiarlo
# destruiria y recrearia el SG, lo que a su vez obliga a recrear la instancia
# (vpc_security_group_ids es ForceNew) y perderia el .env del servidor. El estado
# real de la exposicion queda en la etiqueta Ingress y en la documentacion.
# La correccion del texto queda pendiente para el proximo reemplazo consciente
# de la instancia (actualizacion de AMI).
# -----------------------------------------------------------------------------

resource "aws_security_group" "api" {
  name_prefix = "${var.project_name}-api-${var.environment}-"
  description = "UTTT-GO API ingress: SSH 22, HTTP 80, HTTPS 443"
  vpc_id      = data.aws_vpc.default.id

  tags = {
    Ingress = "80,443 (SSH cerrado; administracion por SSM Session Manager)"
  }

  ingress {
    description = "HTTPS"
    from_port   = 443
    to_port     = 443
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  ingress {
    description = "HTTP"
    from_port   = 80
    to_port     = 80
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  # Tráfico interno entre nodos API (DEC-025, pendiente de aprobación):
  # Redis de la instancia primaria y la API directa de la secundaria. Solo el
  # propio Security Group puede alcanzar estos puertos; ninguno sale a Internet.
  ingress {
    description = "Redis compartido entre nodos API (self)"
    from_port   = 6379
    to_port     = 6379
    protocol    = "tcp"
    self        = true
  }

  ingress {
    description = "API privada: Nginx de la primaria hacia la secundaria (self)"
    from_port   = 8080
    to_port     = 8080
    protocol    = "tcp"
    self        = true
  }

  egress {
    description = "All outbound"
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }
}

# -----------------------------------------------------------------------------
# IAM: instance profile with CloudWatch Logs (and optional SSM)
# -----------------------------------------------------------------------------

resource "aws_iam_role" "ec2" {
  name = "${var.project_name}-${var.environment}-ec2-role"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Action = "sts:AssumeRole"
        Effect = "Allow"
        Principal = {
          Service = "ec2.amazonaws.com"
        }
      }
    ]
  })
}

resource "aws_iam_role_policy" "cloudwatch_logs" {
  name = "cloudwatch-logs"
  role = aws_iam_role.ec2.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:CreateLogStream",
          "logs:DescribeLogStreams",
          "logs:PutLogEvents"
        ]
        Resource = [
          aws_cloudwatch_log_group.app.arn,
          "${aws_cloudwatch_log_group.app.arn}:*",
        ]
      }
    ]
  })
}

resource "aws_iam_role_policy" "media_objects" {
  name = "media-s3-objects"
  role = aws_iam_role.ec2.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "s3:PutObject",
          "s3:GetObject",
          "s3:DeleteObject"
        ]
        Resource = "${aws_s3_bucket.images.arn}/staging/*"
      },
      {
        Effect = "Allow"
        Action = [
          "s3:GetObject",
          "s3:PutObject",
          "s3:DeleteObject"
        ]
        Resource = "${aws_s3_bucket.images.arn}/approved/*"
      }
    ]
  })
}

resource "aws_iam_role_policy" "rekognition_moderation" {
  name = "media-rekognition-moderation"
  role = aws_iam_role.ec2.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["rekognition:DetectModerationLabels"]
        Resource = "*"
      }
    ]
  })
}

# Product-description suggestions invoke only the configured Amazon Nova Lite
# cross-region profile (us.amazon.nova-lite-v1:0) from us-east-2. Amazon-native
# models do not require a third-party use-case form. Credentials come from this
# instance profile, never from code.
resource "aws_iam_role_policy" "bedrock_product_description" {
  name = "catalog-bedrock-description"
  role = aws_iam_role.ec2.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = ["bedrock:InvokeModel"]
        Resource = [
          # Cross-region profiles route to foundation models in several regions.
          "arn:aws:bedrock:*::foundation-model/amazon.nova-lite-v1:0",
          "arn:aws:bedrock:*:*:inference-profile/us.amazon.nova-lite-v1:0",
        ]
      }
    ]
  })
}


# -----------------------------------------------------------------------------
# Text moderation (Amazon Bedrock Guardrails, ApplyGuardrail).
# Checks product names, descriptions, ingredients, store profile text and the
# AI-generated suggestion before they are stored or returned. Credentials come
# from the instance profile. The word list is a starting point for owner review;
# the managed PROFANITY list is English-focused, so the Spanish terms below
# carry the Mexican Spanish coverage. Food names such as pollo, huevos, chile,
# chorizo and tacos de lengua must never be listed here.
# -----------------------------------------------------------------------------
resource "aws_bedrock_guardrail" "text_moderation" {
  name                      = "utttgo-text-moderation"
  description               = "Moderación de texto del catálogo, establecimientos y descripciones con IA."
  blocked_input_messaging   = "El contenido no cumple las normas de la comunidad. Revisa el texto e intenta de nuevo."
  blocked_outputs_messaging = "La descripción sugerida no se puede usar. Escribe la tuya manualmente."

  content_policy_config {
    filters_config {
      type            = "HATE"
      input_strength  = "HIGH"
      output_strength = "HIGH"
    }
    filters_config {
      type            = "INSULTS"
      input_strength  = "MEDIUM"
      output_strength = "MEDIUM"
    }
    filters_config {
      type            = "SEXUAL"
      input_strength  = "HIGH"
      output_strength = "HIGH"
    }
    filters_config {
      type            = "VIOLENCE"
      input_strength  = "MEDIUM"
      output_strength = "MEDIUM"
    }
  }

  word_policy_config {
    managed_word_lists_config {
      type = "PROFANITY"
    }

    words_config {
      text = "pendejo"
    }
    words_config {
      text = "pendeja"
    }
    words_config {
      text = "chingar"
    }
    words_config {
      text = "chingada"
    }
    words_config {
      text = "culero"
    }
    words_config {
      text = "cabron"
    }
    words_config {
      text = "puta"
    }
    words_config {
      text = "puto"
    }
    words_config {
      text = "mierda"
    }
    words_config {
      text = "verga"
    }
    words_config {
      text = "marica"
    }
    words_config {
      text = "pinche"
    }
  }
}

resource "aws_bedrock_guardrail_version" "text_moderation" {
  guardrail_arn = aws_bedrock_guardrail.text_moderation.guardrail_arn
  description   = "Versión publicada para la API de UTTT-Go."
}

# Only ApplyGuardrail on this exact guardrail. Pin the version through
# BEDROCK_GUARDRAIL_VERSION; DRAFT is for local testing only.
resource "aws_iam_role_policy" "bedrock_text_moderation" {
  name = "catalog-bedrock-text-moderation"
  role = aws_iam_role.ec2.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["bedrock:ApplyGuardrail"]
        Resource = [aws_bedrock_guardrail.text_moderation.guardrail_arn]
      }
    ]
  })
}

output "text_moderation_guardrail_id" {
  description = "Identificador del guardrail para BEDROCK_GUARDRAIL_ID."
  value       = aws_bedrock_guardrail.text_moderation.guardrail_id
}

output "text_moderation_guardrail_version" {
  description = "Versión publicada del guardrail para BEDROCK_GUARDRAIL_VERSION."
  value       = aws_bedrock_guardrail_version.text_moderation.version
}

# -----------------------------------------------------------------------------
# GitHub Actions OIDC deployment role.
# The legacy IAM user below remains managed until OIDC is validated in
# production; the workflow no longer uses its access keys.
# -----------------------------------------------------------------------------

resource "aws_iam_openid_connect_provider" "github_actions" {
  url             = "https://token.actions.githubusercontent.com"
  client_id_list  = ["sts.amazonaws.com"]
  thumbprint_list = ["6938fd4d98bab03faadb97b34396831e3780aea1"]
}

resource "aws_iam_role" "github_actions_deploy" {
  name = "${var.project_name}-${var.environment}-github-actions-oidc"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Federated = aws_iam_openid_connect_provider.github_actions.arn
      }
      Action = "sts:AssumeRoleWithWebIdentity"
      Condition = {
        StringEquals = {
          "token.actions.githubusercontent.com:aud"        = "sts.amazonaws.com"
          "token.actions.githubusercontent.com:repository" = var.github_repository
        }
        StringLike = {
          "token.actions.githubusercontent.com:sub" = "repo:${var.github_repository}:environment:${var.github_environment}"
        }
      }
    }]
  })
}

resource "aws_iam_role_policy" "github_actions_deploy" {
  name = "ssm-deploy-oidc"
  role = aws_iam_role.github_actions_deploy.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect   = "Allow"
        Action   = ["ssm:SendCommand"]
        Resource = "arn:aws:ssm:${var.aws_region}::document/AWS-RunShellScript"
      },
      {
        Effect   = "Allow"
        Action   = ["ssm:SendCommand"]
        Resource = "arn:aws:ec2:${var.aws_region}:${data.aws_caller_identity.current.account_id}:instance/*"
        Condition = {
          StringEquals = {
            "ssm:resourceTag/Project"     = var.project_name
            "ssm:resourceTag/Environment" = var.environment
          }
        }
      },
      {
        Effect   = "Allow"
        Action   = ["ssm:GetCommandInvocation"]
        Resource = "arn:aws:ssm:${var.aws_region}:${data.aws_caller_identity.current.account_id}:command/*"
      },
      {
        Effect   = "Allow"
        Action   = ["ec2:DescribeInstances"]
        Resource = "*"
      },
      {
        Effect = "Allow"
        Action = [
          "logs:DescribeLogStreams",
          "logs:FilterLogEvents",
          "logs:GetLogEvents"
        ]
        Resource = [
          aws_cloudwatch_log_group.app.arn,
          "${aws_cloudwatch_log_group.app.arn}:*"
        ]
      }
    ]
  })
}

# Publicacion de logs: el driver `awslogs` de Docker escribe directamente en
# CloudWatch Logs usando el Instance Profile (IMDSv2). La politica anterior
# `cloudwatch-logs` cubre CreateLogStream y PutLogEvents; el driver no necesita
# el agente de CloudWatch instalado en la instancia (DEC-021). Las métricas de
# memoria/disco del agente quedan pendientes hasta instalarlo y configurarlo.
resource "aws_iam_role_policy_attachment" "ssm" {
  count      = var.enable_ssm ? 1 : 0
  role       = aws_iam_role.ec2.name
  policy_arn = "arn:aws:iam::aws:policy/AmazonSSMManagedInstanceCore"
}

resource "aws_iam_instance_profile" "ec2" {
  name = "${var.project_name}-${var.environment}-ec2-profile"
  role = aws_iam_role.ec2.name
}

# -----------------------------------------------------------------------------
# Fallback legacy de despliegue para CI (DEC-020, pendiente de retiro).
# El usuario IAM y su política se conservan para rollback hasta validar OIDC en
# producción. CD-1 ya no usa sus access keys.
# -----------------------------------------------------------------------------

resource "aws_iam_user" "github_deploy" {
  # LEGACY FALLBACK: eliminar después de validar OIDC en producción.
  name = "${var.project_name}-${var.environment}-github-actions-deploy"
  path = "/ci/"

  tags = {
    Purpose = "CD-1 despliegue por SSM con send-command"
  }
}

resource "aws_iam_user_policy" "github_deploy" {
  # LEGACY FALLBACK: eliminar junto con el usuario al cerrar el gate OIDC.
  name = "ssm-deploy"
  user = aws_iam_user.github_deploy.name

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect = "Allow"
        Action = [
          "ssm:SendCommand",
          "ssm:GetCommandInvocation",
          "ssm:ListCommandInvocations",
          "ssm:ListCommands",
          "ssm:DescribeInstanceInformation"
        ]
        Resource = "*"
      },
      {
        # Verificacion de sincronia en CD-1 (2026-11-12): leer el script
        # incrustado en el documento para difearlo contra infra/ssm/deploy.sh
        # y evitar desplegar con un script antiguo. Permiso concedido solo al
        # documento de despliegue.
        Effect   = "Allow"
        Action   = ["ssm:GetDocument"]
        Resource = aws_ssm_document.deploy.arn
      },
      {
        Effect = "Allow"
        Action = [
          "ec2:DescribeInstances",
          "ec2:DescribeTags"
        ]
        Resource = "*"
      },
      {
        # Evidencia de despliegue: ultimos eventos del grupo de logs de la API.
        Effect = "Allow"
        Action = [
          "logs:DescribeLogStreams",
          "logs:FilterLogEvents",
          "logs:GetLogEvents"
        ]
        Resource = [
          aws_cloudwatch_log_group.app.arn,
          "${aws_cloudwatch_log_group.app.arn}:*"
        ]
      }
    ]
  })
}

# -----------------------------------------------------------------------------
# Systems Manager: documento de despliegue.
# El script vive en el repositorio (infra/ssm/deploy.sh) y se inyecta como
# documento SSM: la instancia queda descrita por la IaC y CD-1 lo invoca con
# `aws ssm send-command` (sin SSH, puerto 22 cerrado).
# -----------------------------------------------------------------------------

resource "aws_ssm_document" "deploy" {
  name            = "${var.project_name}-${var.environment}-deploy"
  document_type   = "Command"
  document_format = "JSON"
  target_type     = "/"

  content = jsonencode({
    schemaVersion = "2.2"
    description   = "Despliega el SHA indicado en el stack Docker Compose de la instancia."
    parameters = {
      sha = {
        type    = "String"
        default = ""
      }
      REPOURL = {
        type    = "String"
        default = "https://github.com/${var.github_repository}.git"
      }
      DEPLOYPATH = {
        type    = "String"
        default = "/opt/utttgo"
      }
      GITHUBTOKEN = {
        type    = "String"
        default = ""
      }
    }
    mainSteps = [
      {
        action = "aws:runShellScript"
        name   = "deployStack"
        inputs = {
          runCommand = [file("${path.module}/../ssm/deploy.sh")]
        }
      }
    ]
  })
}

# -----------------------------------------------------------------------------
# Compute: t3.micro instances (primary with Elastic IP, secondary in another AZ; DEC-025), IMDSv2 and Docker bootstrap
# -----------------------------------------------------------------------------

resource "aws_cloudwatch_log_group" "app" {
  name              = "${var.app_log_group_name}/${var.environment}"
  retention_in_days = var.log_retention_days
}

locals {
  docker_bootstrap = <<-EOT
    #!/bin/bash
    set -euo pipefail
    apt-get update
    apt-get install -y docker.io docker-compose-v2
    systemctl enable --now docker
    usermod -aG docker ubuntu
    mkdir -p /opt/utttgo
  EOT
}

# Índice 0 = primaria (conserva la EC2 actual, EIP y .env). Índice 1 = secundaria
# en otra zona de disponibilidad. Ver bloques `moved` al final de este archivo.
resource "aws_instance" "api" {
  count = var.api_node_count

  ami                         = data.aws_ami.ubuntu_2404.id
  instance_type               = var.instance_type
  vpc_security_group_ids      = [aws_security_group.api.id]
  iam_instance_profile        = aws_iam_instance_profile.ec2.name
  associate_public_ip_address = true

  # null en la primaria: no forzar reemplazo de la instancia existente.
  availability_zone = count.index == 0 ? null : var.secondary_availability_zone

  metadata_options {
    http_tokens = "required"
    # Hop limit 2 permite que los contenedores del Compose alcancen IMDS
    # (Instance Profile) sin access keys dentro de la imagen.
    http_put_response_hop_limit = 2
  }

  root_block_device {
    volume_type           = "gp3"
    volume_size           = var.root_volume_size
    encrypted             = true
    delete_on_termination = true
  }

  user_data = var.install_docker ? local.docker_bootstrap : null

  tags = {
    Name = count.index == 0 ? "${var.project_name}-${var.environment}-api" : "${var.project_name}-${var.environment}-api-${count.index + 1}"
    Role = count.index == 0 ? "primary" : "secondary"
  }

  lifecycle {
    # La AMI no se actualiza en caliente: cambiarla obliga a recrear la instancia
    # y perderia el .env y el stack desplegados. El rollover de AMI se decide
    # explicitamente en una ventana de mantenimiento (DEC-020).
    # El user_data solo se aplica en el lanzamiento: el proveedor no puede
    # cambiarlo en una instancia en ejecucion sin reiniciarla.
    ignore_changes = [ami, user_data]
  }
}

# La EIP queda en la primaria (índice 0): la URL pública y el certificado TLS no cambian.
resource "aws_eip" "api" {
  instance = aws_instance.api[0].id
  domain   = "vpc"
}

# -----------------------------------------------------------------------------
# Storage: private images bucket with CORS for presigned traffic
# -----------------------------------------------------------------------------

resource "random_id" "images_suffix" {
  byte_length = 4
}

locals {
  images_bucket_name = coalesce(
    var.images_bucket_suffix != null ? "${var.project_name}-images-${var.images_bucket_suffix}" : null,
    "${var.project_name}-images-${random_id.images_suffix.hex}"
  )
}

resource "aws_s3_bucket" "images" {
  bucket        = local.images_bucket_name
  force_destroy = var.bucket_force_destroy
}

resource "aws_s3_bucket_ownership_controls" "images" {
  bucket = aws_s3_bucket.images.id

  rule {
    object_ownership = "BucketOwnerEnforced"
  }
}

resource "aws_s3_bucket_public_access_block" "images" {
  bucket = aws_s3_bucket.images.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "images" {
  bucket = aws_s3_bucket.images.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_cors_configuration" "images" {
  # Sin origenes no hay regla CORS: el bucket queda inaccesible desde navegadores
  # y el cliente movil nativo (sin cabecera Origin) sigue funcionando (DEC-020).
  count = length(var.allowed_origins) > 0 ? 1 : 0

  bucket = aws_s3_bucket.images.id

  dynamic "cors_rule" {
    for_each = length(var.allowed_origins) > 0 ? [1] : []
    content {
      allowed_headers = ["*"]
      allowed_methods = ["PUT", "GET", "HEAD"]
      allowed_origins = var.allowed_origins
      expose_headers  = ["ETag", "x-amz-request-id"]
      max_age_seconds = 3000
    }
  }
}

resource "aws_s3_bucket_lifecycle_configuration" "images" {
  bucket = aws_s3_bucket.images.id

  rule {
    id     = "expire-staging-uploads"
    status = "Enabled"

    filter {
      prefix = "staging/"
    }

    expiration {
      days = 30
    }

    abort_incomplete_multipart_upload {
      days_after_initiation = 1
    }
  }

  # Approved objects are retained indefinitely. This rule only cleans up
  # abandoned multipart uploads and never expires completed approved images.
  rule {
    id     = "retain-approved-objects"
    status = "Enabled"

    filter {
      prefix = "approved/"
    }

    abort_incomplete_multipart_upload {
      days_after_initiation = 7
    }
  }
}

# -----------------------------------------------------------------------------
# Cost guard: monthly budget alert that evidences the $0 objective.
# El presupuesto se crea SIEMPRE (la variable de correo es obligatoria): si el
# apply olvidara el valor, Terraform falla en vez de destruir silenciosamente la
# alerta. prevent_destroy impide borrarlo por accidente (DEC-020).
# -----------------------------------------------------------------------------

resource "aws_budgets_budget" "zero_cost_guard" {
  name         = "${var.project_name}-${var.environment}-zero-cost-guard"
  budget_type  = "COST"
  limit_amount = tostring(var.budget_limit_usd)
  limit_unit   = "USD"
  time_unit    = "MONTHLY"

  notification {
    comparison_operator = "GREATER_THAN"
    notification_type   = "ACTUAL"
    threshold           = 0
    threshold_type      = "PERCENTAGE"
    subscriber_email_addresses = [
      var.budget_alert_email,
    ]
  }

  lifecycle {
    prevent_destroy = true
  }
}

# -----------------------------------------------------------------------------
# Outputs (kept inline per approved ticket main.tf + variables.tf only)
# -----------------------------------------------------------------------------

output "instance_id" {
  description = "EC2 primaria (Redis y Nginx públicos)."
  value       = aws_instance.api[0].id
}

output "instance_ids" {
  description = "Todas las EC2 de la API (primaria primero)."
  value       = aws_instance.api[*].id
}

output "instance_private_ips" {
  description = "IP privadas de las EC2 de la API: REDIS_PRIVATE_HOST y SECONDARY_API_UPSTREAM."
  value       = aws_instance.api[*].private_ip
}

output "instance_public_ip" {
  description = "Temporary public IP of the primary instance."
  value       = aws_instance.api[0].public_ip
}

output "elastic_ip" {
  description = "Fixed public IP for the API endpoint."
  value       = aws_eip.api.public_ip
}

output "images_bucket_name" {
  description = "Private S3 bucket for presigned product images."
  value       = aws_s3_bucket.images.id
}

output "log_group_name" {
  description = "CloudWatch Logs group for the API lifecycle logs."
  value       = aws_cloudwatch_log_group.app.name
}

output "budget_name" {
  description = "AWS Budget que vigila el objetivo de costo $0."
  value       = aws_budgets_budget.zero_cost_guard.name
}

output "alerts_topic_arn" {
  description = "SNS topic ARN for CloudWatch operational alerts."
  value       = aws_sns_topic.alerts.arn
}

output "github_deploy_user" {
  description = "Usuario IAM legacy conservado para rollback hasta validar OIDC."
  value       = aws_iam_user.github_deploy.name
}

output "github_actions_oidc_role_arn" {
  description = "Role ARN configured for GitHub Actions OIDC deployment."
  value       = aws_iam_role.github_actions_deploy.arn
}

output "ssm_document_names" {
  description = "Documentos SSM gestionados (despliegue CD-1 por send-command)."
  value = {
    deploy = aws_ssm_document.deploy.name
  }
}

# -----------------------------------------------------------------------------
# Migración de direcciones: la instancia única pasa a ser el índice 0 sin
# recrearla. Sin estos bloques, el plan destruiría la primaria actual.
# -----------------------------------------------------------------------------

moved {
  from = aws_instance.api
  to   = aws_instance.api[0]
}

moved {
  from = aws_cloudwatch_metric_alarm.ec2_cpu_high
  to   = aws_cloudwatch_metric_alarm.ec2_cpu_high[0]
}

moved {
  from = aws_cloudwatch_metric_alarm.ec2_status_check_failed
  to   = aws_cloudwatch_metric_alarm.ec2_status_check_failed[0]
}
