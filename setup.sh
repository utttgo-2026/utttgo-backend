#!/usr/bin/env bash
# =============================================================================
# UTTT-GO Backend — setup de despliegue en EC2 (Ubuntu 24.04)
#
# Instala Docker + Docker Compose + Certbot, despliega la API en 2 replicas,
# Redis y Nginx, y emite obligatoriamente el certificado TLS (Let's Encrypt).
#
# Uso:
#   sudo bash setup.sh                      # TLS por defecto: ${PUBLIC_IP}.nip.io (gratis)
#   sudo bash setup.sh --domain api.tudominio.mx --email tu@correo.com
#
# En la EC2 el despliegue normal lo ejecuta CD-1 por AWS Systems Manager
# (documento SSM utttgo-dev-deploy); este script queda para el arranque manual
# y la emisión del certificado TLS. El mismo flujo (scripts/tls/provision-tls.sh)
# lo ejecuta CD-1 en cada despliegue.
#
# Requisitos: con --domain, un registro A apuntando a la IP pública de la
# instancia; sin --domain se usa ${PUBLIC_IP}.nip.io (nip.io resuelve gratis a
# la EIP y Let's Encrypt emite el certificado sin configurar DNS).
# =============================================================================
set -euo pipefail

DOMAIN=""
EMAIL=""
PUBLIC_IP="${PUBLIC_IP:-3.129.142.54}"
REPO_URL="${REPO_URL:-}"
DEPLOY_USER="${DEPLOY_USER:-ubuntu}"
PROD_LOGS=1

log()  { printf '\n\033[1;34m==> %s\033[0m\n' "$*"; }
warn() { printf '\033[1;33m[aviso] %s\033[0m\n' "$*" >&2; }
die()  { printf '\033[1;31m[error] %s\033[0m\n' "$*" >&2; exit 1; }

usage() {
    sed -n '2,23p' "$0"
    exit 0
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --domain)  DOMAIN="${2:-}"; shift 2 ;;
        --email)   EMAIL="${2:-}"; shift 2 ;;
        --ip)      PUBLIC_IP="${2:-}"; shift 2 ;;
        --repo)    REPO_URL="${2:-}"; shift 2 ;;
        --no-prod-logs) PROD_LOGS=0; shift ;;
        -h|--help) usage ;;
        *) die "Argumento desconocido: $1" ;;
    esac
done

if [[ $EUID -ne 0 ]]; then
    exec sudo -E bash "$0" ${DOMAIN:+--domain "$DOMAIN"} ${EMAIL:+--email "$EMAIL"} --ip "$PUBLIC_IP" ${REPO_URL:+--repo "$REPO_URL"} $([[ $PROD_LOGS -eq 0 ]] && echo --no-prod-logs)
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

TLS_DOMAIN="${DOMAIN:-${PUBLIC_IP}.nip.io}"
TLS_EMAIL="$EMAIL"

export DEBIAN_FRONTEND=noninteractive

# -----------------------------------------------------------------------------
# 1. Paquetes base y Docker
# -----------------------------------------------------------------------------
log "1/7 Instalando Docker, Docker Compose y Certbot"
apt-get update -y
apt-get install -y ca-certificates curl gnupg git certbot

if ! command -v docker >/dev/null 2>&1; then
    log "Instalando Docker Engine desde el repositorio oficial"
    install -m 0755 -d /etc/apt/keyrings
    curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
    chmod a+r /etc/apt/keyrings/docker.asc
    . /etc/os-release
    echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu ${UBUNTU_CODENAME:-${VERSION_CODENAME}} stable" > /etc/apt/sources.list.d/docker.list
    apt-get update -y
    if ! apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin; then
        warn "Repositorio oficial no disponible; usando los paquetes de Ubuntu"
        apt-get install -y docker.io docker-compose-v2
    fi
else
    log "Docker ya instalado; se instala el plugin Compose si falta"
    if ! apt-get install -y docker-compose-plugin; then
        apt-get install -y docker-compose-v2
    fi
fi

systemctl enable --now docker
if ! usermod -aG docker "$DEPLOY_USER" 2>/dev/null; then
    warn "No se pudo agregar $DEPLOY_USER al grupo docker."
fi

docker --version
docker compose version

# -----------------------------------------------------------------------------
# 2. Código fuente
# -----------------------------------------------------------------------------
log "2/7 Verificando el código fuente"
if [[ ! -f docker-compose.yml ]]; then
    [[ -n "$REPO_URL" ]] || die "No se encuentra docker-compose.yml. Clona el repositorio o usa --repo <url>."
    git clone "$REPO_URL" utttgo-backend
    cd utttgo-backend
fi

# -----------------------------------------------------------------------------
# 3. Configuración de entorno (sin secretos en Git)
# -----------------------------------------------------------------------------
log "3/7 Preparando el archivo .env"
if [[ ! -f .env ]]; then
    cp .env.example .env
    warn "Se creó .env a partir de .env.example: completa MONGODB_URI (Atlas), SUPABASE_*, S3_BUCKET_IMAGES y el resto de valores."
else
    log ".env ya existe; no se modifica"
fi
for required in MONGODB_URI SUPABASE_URL SUPABASE_ANON_KEY; do
    if ! grep -qE "^${required}=.+" .env; then
        warn "Falta el valor de ${required} en .env: la API responderá 503 en las rutas que dependan de ese servicio."
    fi
done

mkdir -p certbot/www/.well-known/acme-challenge
chmod -R 755 certbot/www

# -----------------------------------------------------------------------------
# 4. Imágenes y despliegue
# -----------------------------------------------------------------------------
# En la EC2 los contenedores publican sus logs en CloudWatch Logs con el driver
# `awslogs` (override docker-compose.prod.yml) usando el Instance Profile. El
# driver requiere credenciales de AWS: solo se activa si la instancia tiene
# Instance Profile y el override existe.
COMPOSE=(docker compose)
if [[ $PROD_LOGS -eq 1 ]] && [[ -f docker-compose.prod.yml ]] && curl -sf --max-time 2 http://169.254.169.254/latest/meta-data/iam/security-credentials/ >/dev/null; then
    COMPOSE=(docker compose -f docker-compose.yml -f docker-compose.prod.yml)
    log "Publicación de logs habilitada (driver awslogs -> /utttgo/api/dev)"
else
    log "Publicación de logs con el driver local (json-file)"
fi

log "4/7 Construyendo la imagen de la API y descargando las imágenes base"
"${COMPOSE[@]}" pull --ignore-buildable redis nginx
"${COMPOSE[@]}" build --pull api

log "5/7 Levantando el stack (2 replicas de la API, Redis y Nginx)"
"${COMPOSE[@]}" up -d --scale api=2
"${COMPOSE[@]}" ps

log "Esperando a que las réplicas de la API estén sanas"
for attempt in $(seq 1 30); do
    healthy=$("${COMPOSE[@]}" ps --format json api 2>/dev/null | awk '/"Health":"healthy"/ { count++ } END { print count + 0 }')
    if [[ "${healthy:-0}" -ge 2 ]]; then
        break
    fi
    sleep 5
done
"${COMPOSE[@]}" ps
if [[ "${healthy:-0}" -lt 2 ]]; then
    "${COMPOSE[@]}" down --remove-orphans
    die "Las dos replicas de la API no quedaron sanas."
fi

# -----------------------------------------------------------------------------
# 5. TLS obligatorio con Let's Encrypt (scripts/tls/provision-tls.sh)
# -----------------------------------------------------------------------------
if [[ -z "$DOMAIN" ]]; then
    log "6/7 Aprovisionando TLS con el dominio gratuito por defecto ${TLS_DOMAIN}"
else
    log "6/7 Emitiendo certificado TLS para ${TLS_DOMAIN}"
fi
if ! TLS_DOMAIN="$TLS_DOMAIN" TLS_EMAIL="$TLS_EMAIL" PUBLIC_IP="$PUBLIC_IP" \
    bash scripts/tls/provision-tls.sh provision; then
    "${COMPOSE[@]}" down --remove-orphans
    die "No se pudo aprovisionar TLS. El stack no queda disponible por HTTP."
fi
log "TLS habilitado: https://${TLS_DOMAIN}"

# -----------------------------------------------------------------------------
# 6. Firewall
# -----------------------------------------------------------------------------
log "7/7 Ajustando el firewall local"
if command -v ufw >/dev/null 2>&1 && ufw status | grep -q "Status: active"; then
    ufw allow 80/tcp
    ufw allow 443/tcp
    log "Reglas 80/TCP y 443/TCP permitidas en ufw"
else
    log "ufw inactivo o ausente; el Security Group de AWS ya expone 80/443"
fi

# -----------------------------------------------------------------------------
# 7. Verificación HTTPS
# -----------------------------------------------------------------------------
log "Verificación final"
if ! https_code="$(curl -fsS -o /dev/null -w '%{http_code}' --max-time 15 "https://${TLS_DOMAIN}/health")"; then
    "${COMPOSE[@]}" down --remove-orphans
    die "La sonda HTTPS /health no responde."
fi
printf 'API por HTTPS: %s\n' "$https_code"
if [[ "$https_code" != "200" ]]; then
    "${COMPOSE[@]}" down --remove-orphans
    die "La sonda HTTPS /health no devolvio 200."
fi

docker compose ps
log "API desplegada. Comandos útiles: aws logs tail /utttgo/api/dev --follow | docker compose ps | docker compose up -d --scale api=2"
warn "El bucket S3, MongoDB Atlas y Supabase siguen siendo externos: revisa que .env tenga los valores reales."
