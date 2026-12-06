# Sesión móvil renovable — Identity

Estado de aprobación: APROBADA. Excepción limitada a DEC-024; no hay ruta de recuperación nueva.

`POST /api/v1/auth/login` y `POST /api/v1/auth/refresh` entregan por HTTPS, con `Cache-Control: no-store`, accessToken, refreshToken vigente, expiresIn (segundos del JWT), tokenType, sessionId y perfil local. Refresh recibe solo refreshToken; mantiene 400/401/403/429/503. Expo guarda la credencial renovable en almacenamiento seguro, serializa renovaciones y reemplaza el par tras cada éxito. No registrar tokens ni cuerpos.

El login inicia 30 días absolutos; cada renovación confirmada extiende la inactividad hasta 7 días sin superar el plazo original. Redis conserva huellas, no credenciales. Una reserva se consume antes de contactar al proveedor; una respuesta tardía no puede restablecer una familia reemplazada o cerrada. Un fallo incierto requiere login nuevo. El JWT tiene su propia expiración.

`POST /api/v1/auth/logout` recibe el bearer vigente, cierra la familia local y solicita logout Supabase de esa sesión. Solo confirma 204 si ambos cierres se confirman; fallo de dependencia 503, token inválido/reemplazado 401. Expo borra credenciales incluso si no hay confirmación remota.
