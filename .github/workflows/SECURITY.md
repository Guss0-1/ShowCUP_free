# Política de Seguridad

## Controles de Seguridad Implementados

CupSHOW Libre está diseñado para operar de forma 100% local sin cuentas remotas ni telemetría:

- **Servidor QR Wi-Fi local (`src/LocalUploadServer.cs`):**
  - Token criptográfico aleatorio por sesión (`RNGCryptoServiceProvider`), rotativo desde la interfaz y verificado en tiempo constante.
  - Validación estricta de imágenes mediante *magic bytes* (JPEG, PNG, GIF, BMP) y límite máximo de `10 MB`.
  - Re-codificación limpia a PNG con límite de dimensiones (elimina metadatos EXIF y posibles cargas embebidas) y nombres generados con UUID (prevención de *path traversal*).
  - Limitación de tasa (*rate limiting*) por IP (máximo 20 subidas por minuto).
  - Cabeceras de endurecimiento (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`).
- **Configuración e Integración de Hardware:**
  - Lectura XML con `DtdProcessing.Prohibit` y `XmlResolver = null` (protección contra XXE).
  - Validación estricta de puertos COM (`^COM\d{1,3}$`), lista blanca de impresoras instaladas en Windows y límites numéricos físicos en milímetros.
  - El instalador bloquea rutas del sistema (`C:\`, `C:\Windows`) y caracteres especiales de shell.
- **Sin auto-actualizador remoto:** Las actualizaciones se descargan explícitamente desde GitHub Releases con verificación SHA-256.

## Reporte de Vulnerabilidades

Si encontrás una vulnerabilidad de seguridad, por favor reportala abriendo un **Security Advisory** privado en GitHub (pestaña *Security → Advisories*) o contactando al mantenedor del repositorio antes de divulgarla públicamente.
