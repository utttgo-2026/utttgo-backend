# TLS Fail-Closed

## Regla

El despliegue de UTTT-GO no se considera exitoso si no existe un certificado
Let's Encrypt valido y `GET https://<dominio>/health` responde `200`.

El puerto HTTP solo se utiliza durante el desafio ACME en
`/.well-known/acme-challenge/`. Cualquier otra ruta HTTP responde `301` hacia
HTTPS. Si Certbot, la validacion de `nginx -t`, la recarga o la sonda HTTPS
fallan, el script SSM y `setup.sh` detienen el stack para no dejar el API
disponible unicamente por HTTP.

## Configuracion

- El dominio efectivo es `TLS_DOMAIN` del `.env` o `${PUBLIC_IP}.nip.io`.
- CD-1 recibe `PRODUCTION_BASE_URL` desde la variable del entorno `production`
  de GitHub; no existe un dominio productivo hardcodeado en el workflow.
- La sonda externa ejecuta `curl -fsS --max-time 15
  ${PRODUCTION_BASE_URL%/}/health` y exige codigo `200`.
- Nginx agrega `Strict-Transport-Security` con
  `max-age=31536000; includeSubDomains` en el virtual host HTTPS.

## Operacion

Una falla de TLS debe investigarse en la salida del comando SSM y CloudWatch.
No se debe habilitar `SKIP_TLS`, publicar una URL HTTP ni convertir el smoke
HTTPS en una advertencia no bloqueante.
