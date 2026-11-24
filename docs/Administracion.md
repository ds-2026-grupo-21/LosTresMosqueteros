# Administración de la despensa

En Gestión de identidad de ABP (`/identity/users` y `/identity/roles`) el administrador puede listar usuarios, cambiar sus roles y deshabilitar cuentas.

| Pantalla | API | Permiso |
| --- | --- | --- |
| Productos internos (`/internal-products`) | `GET /api/app/producto` | `LosTresMosqueteros.Administration.Products` |
| Auditoría (`/audit`) | `GET /api/app/audit-entry` | `LosTresMosqueteros.Administration.Audit` |
| Métricas (`/integration-metrics`) | `GET /api/app/integration-metrics` | `LosTresMosqueteros.Administration.IntegrationMetrics` |

La API, la ruta y el menú exigen el mismo permiso. DbMigrator siembra los permisos iniciales para el rol `admin`.

## Auditoría

La consulta lista fecha, operación y resultado. Se ordena del registro más reciente al más antiguo y omite usuarios, URLs, tokens, notas privadas, parámetros, excepciones y cuerpos de respuesta.

- `fromDate` y `toDate` son fechas inclusivas (`AAAA-MM-DD`) en UTC, la misma zona que muestra la pantalla. Si se omite `toDate`, se usa hoy. Si se omite `fromDate`, se incluyen siete días hasta la fecha final. El máximo es de 90 días. Si ABP guarda los registros en hora local, se convierten a UTC con la zona del servidor.
- `operation` admite coincidencias parciales. `result` acepta `1` (correcto), `2` (fallido) o `0` (sin resultado). Una excepción o un estado HTTP desde 400 cuenta como fallo.
- `skipCount` y `maxResultCount` controlan la paginación.

Para comprobar el acceso, comparar las respuestas de la API con administrador (200), cuenta sin permiso (403) y sin sesión (401). Para generar una acción de prueba se puede editar un ítem propio y filtrar por `PantryAppService.Update`.
