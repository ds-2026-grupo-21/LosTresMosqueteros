# Métricas de integración (HU-05)

En Administración → Métricas de integración (`/integration-metrics`) se muestran los totales de consultas por código de barras y búsquedas por texto. Se puede consultar el último día, los últimos 7 días o los últimos 30 días.

Cada llamada externa registra operación, resultado, duración en milisegundos y fecha UTC en `AppExternalApiCalls`. El registro omite usuarios, códigos, términos de búsqueda, tokens y respuestas del proveedor. La consulta del usuario sigue funcionando si falla su registro.

`GET /api/app/integration-metrics?days=7` acepta entre 1 y 90 días y exige el permiso `LosTresMosqueteros.Administration.IntegrationMetrics`. Devuelve totales por resultado, porcentaje de fallas, duración promedio y máxima, y fecha de la última llamada.

Para el porcentaje cuentan los límites de solicitudes (429), el servicio no disponible y los errores. El sistema señala un uso excesivo si hubo un 429 y muestra un aviso de fallas altas al llegar al 20 % real. El porcentaje se muestra con hasta dos decimales.

Las pruebas automatizadas usan proveedores simulados. [Administración y permisos](Administracion.md).
