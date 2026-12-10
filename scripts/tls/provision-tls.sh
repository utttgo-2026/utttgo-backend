#!/usr/bin/env bash
# =============================================================================
# UTTT-GO — aprovisionamiento TLS (Let's Encrypt) en la instancia EC2.
#
# Emite (o valida) el certificado por desafio ACME webroot para TLS_DOMAIN
# (por defecto ${PUBLIC_IP}.nip.io, DNS gratuito), renderiza
# nginx/conf.d/tls.conf desde la plantilla, recarga Nginx y deja el hook de
# renovacion con la ruta absoluta del checkout.
#
# Uso:
#   bash scripts/tls/provision-tls.sh provision    # emision + render + reload + hook
#   bash scripts/tls/provision-tls.sh print-domain # dominio efectivo
#
# Entradas (variables de entorno):
#   PUBLIC_IP   IP elastica (default 3.129.142.54)
#   TLS_DOMAIN  dominio a certificar (default ${PUBLIC_IP}.nip.io)
#   TLS_EMAIL   correo ACME (opcional; si falta, registro sin correo)
#   REPO_PATH   checkout (default: raiz del repositorio)
#
# Codigos de salida de `provision`:
#   0  tls.conf presente y certificado vigente
#   1  fallo de emision/render; el invocador debe detener el stack
# =============================================================================
set -euo pipefail

PUBLIC_IP="${PUBLIC_IP:-3.129.142.54}"
TLS_DOMAIN="${TLS_DOMAIN:-${PUBLIC_IP}.nip.io}"
TLS_EMAIL="${TLS_EMAIL:-}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_PATH="${REPO_PATH:-$(cd "$SCRIPT_DIR/../.." && pwd)}"

MODE="${1:-provision}"

case "$MODE" in
    provision|print-domain) ;;
    -h|--help) sed -n '2,26p' "$0"; exit 0 ;;
    *) echo "Modo desconocido: $MODE (use provision|print-domain)" >&2; exit 1 ;;
esac

if [ "$MODE" = "print-domain" ]; then
    echo "$TLS_DOMAIN"
    exit 0
fi

cd "$REPO_PATH"
TLS_CONF="nginx/conf.d/tls.conf"
CERT_FULLCHAIN="/etc/letsencrypt/live/${TLS_DOMAIN}/fullchain.pem"
CERT_PRIVKEY="/etc/letsencrypt/live/${TLS_DOMAIN}/privkey.pem"

cert_valid() {
    command -v openssl >/dev/null 2>&1 &&
    [ -f "$CERT_FULLCHAIN" ] && [ -f "$CERT_PRIVKEY" ] &&
        openssl x509 -in "$CERT_FULLCHAIN" -noout -checkend 2592000 >/dev/null 2>&1
}

if ! command -v openssl >/dev/null 2>&1; then
    echo "openssl no esta instalado; instalando."
    export DEBIAN_FRONTEND=noninteractive
    apt-get update -y
    apt-get install -y openssl
fi

if ! cert_valid; then
    mkdir -p certbot/www/.well-known/acme-challenge
    chmod -R 755 certbot/www

    resolved=""
    if resolved="$(getent hosts "$TLS_DOMAIN" 2>/dev/null | awk '{print $1}' | head -n 1)"; then
        :
    fi
    if [ -n "$resolved" ] && [ "$resolved" != "$PUBLIC_IP" ]; then
        echo "[aviso] ${TLS_DOMAIN} resuelve a ${resolved}, no a ${PUBLIC_IP}. Corrige el registro DNS antes de emitir."
    fi

    if ! command -v certbot >/dev/null 2>&1; then
        echo "certbot no esta instalado; instalando."
        export DEBIAN_FRONTEND=noninteractive
        apt-get update -y
        apt-get install -y certbot
    fi

    email_args=(--register-unsafely-without-email)
    if [ -n "$TLS_EMAIL" ]; then
        email_args=(--email "$TLS_EMAIL")
    fi

    if ! certbot certonly \
        --webroot \
        --webroot-path "$REPO_PATH/certbot/www" \
        --domain "$TLS_DOMAIN" \
        --agree-tos \
        --non-interactive \
        "${email_args[@]}"; then
        echo "La emision del certificado para ${TLS_DOMAIN} fallo; el despliegue debe detener el stack." >&2
        exit 1
    fi
fi

if ! cert_valid; then
    echo "Certificado ausente o por vencer tras la emision; no se habilita Nginx TLS." >&2
    exit 1
fi

# DEC-025: upstream hacia la EC2 secundaria (IP privada:8080). Vacío = sin secundaria.
secondary_line=""
if [ -n "${SECONDARY_API_UPSTREAM:-}" ]; then
    secondary_line="server ${SECONDARY_API_UPSTREAM};"
fi
sed -e "s/__DOMAIN__/${TLS_DOMAIN}/g" -e "s|__SECONDARY_UPSTREAM__|${secondary_line}|g" \
    nginx/conf.d/tls.conf.template > "$TLS_CONF"

install -d /etc/letsencrypt/renewal-hooks/deploy
rm -f /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
cat > /etc/letsencrypt/renewal-hooks/deploy/utttgo-reload-nginx.sh <<HOOK
#!/usr/bin/env bash
set -euo pipefail
cd "${REPO_PATH}"
docker compose exec -T nginx nginx -s reload
HOOK
chmod 755 /etc/letsencrypt/renewal-hooks/deploy/utttgo-reload-nginx.sh

nginx_container="$(docker compose ps -q nginx)"
if [ -z "$nginx_container" ]; then
    echo "Nginx no esta corriendo; no se puede validar TLS." >&2
    exit 1
fi
if ! docker compose exec -T nginx nginx -t; then
    echo "nginx -t rechazo la configuracion TLS." >&2
    exit 1
fi
docker compose exec -T nginx nginx -s reload

echo "TLS habilitado: https://${TLS_DOMAIN}"
exit 0
