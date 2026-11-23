# Administración de la despensa

Para administrar usuarios y roles usamos Gestión de identidad de ABP en `/identity/users` y `/identity/roles`. Desde la edición de un usuario, el administrador puede asignar roles y cambiar el estado de la cuenta.

## Permisos del incremento

- `LosTresMosqueteros.Administration.Products` protege el CRUD en `/api/app/producto` y el listado paginado en Administración → Productos internos (`/internal-products`).
- `LosTresMosqueteros.Administration.Audit` protege Administración → Auditoría (`/audit`) y su API.
- `LosTresMosqueteros.Administration.IntegrationMetrics` protege `GET /api/app/integration-metrics` y la pantalla `/integration-metrics`. Detalle en [Métricas de integración](Metricas-de-integracion.md).

Al incorporar una pantalla administrativa, aplicar el mismo permiso al endpoint, la ruta y el menú. Ejecutar DbMigrator sobre la base de desarrollo para sembrar los permisos del incremento. El rol `admin` recibe los permisos iniciales mediante ABP.

## Consulta de auditoría

`GET /api/app/audit-entry` devuelve `totalCount` e `items`. Cada fila corresponde a una acción registrada por ABP y contiene fecha de ejecución, operación (servicio y método) y resultado. Los resultados se ordenan del más reciente al más antiguo. El filtro por operación admite coincidencias parciales sin distinguir mayúsculas. `fromDate` y `toDate` son fechas inclusivas en formato `AAAA-MM-DD`, según la fecha que registró ABP. `skipCount` y `maxResultCount` controlan la paginación en el servidor.

El filtro `result` acepta `1` para correcto, `2` para fallido y `0` para acciones sin resultado registrado. El resultado se toma de la solicitud que contiene la acción. Una excepción registrada o un estado HTTP desde 400 indica un fallo. Una respuesta HTTP de estado inferior indica una operación correcta si no hay excepciones. La proyección omite usuarios, URLs, tokens, notas privadas, parámetros, excepciones y cuerpos de respuesta.

## Verificación

- Con un administrador, listar usuarios, cambiar el rol de una cuenta de prueba y deshabilitarla. Volver a iniciar sesión con esa cuenta y comprobar el rechazo.
- Comparar `GET /api/identity/users`, `GET /api/app/producto` y `GET /api/app/audit-entry` con administrador, con usuario común y sin sesión. Las respuestas esperadas son 200, 403 y 401, respectivamente.
- Iniciar sesión con permiso de auditoría, realizar una operación que ABP registre, como editar un ítem de prueba de Mi despensa, y abrir Administración → Auditoría. Buscar `PantryAppService.Update`, filtrar por fecha y resultado, y paginar si hay suficientes registros. Probar un filtro sin coincidencias, y verificar el error y reintento interrumpiendo y restableciendo la conexión con el backend.
- Con un usuario sin el permiso de auditoría, comprobar que el menú se oculta y la navegación directa a `/audit` se bloquea.
- Verificar que el usuario común pueda seguir consultando el catálogo y usar Mi despensa.
