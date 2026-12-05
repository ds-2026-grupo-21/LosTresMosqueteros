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

## Regresión del TP16

Para repetir el recorrido, seguir el [README](../README.md#ejecutar-en-desarrollo) con una base SQL Server nueva, una cuenta administradora y dos cuentas comunes creadas por separado. Usar sesiones independientes. Crear un producto interno de prueba desde la API administrativa y buscar su código en Angular. Si se simula el detalle de catálogo, devolver ese mismo código como encontrado y conservar las llamadas reales de guardado y despensa.

| Requisito | Comprobación |
| --- | --- |
| RF-10, RF-11, RF-14, HU-03 y HU-06 | Ambas cuentas agregan el mismo producto guardado. Editar cantidad, unidad, vencimiento y nota en cada sesión. Comparar la lista y las notas de cada cuenta y comprobar que el acceso por ID al ítem de la otra devuelva 404. Con vencimiento a un día, esperar a que el worker guarde ambos avisos. Marcar un ítem consumido y confirmar su eliminación. En SQL Server desaparece su aviso y se conserva el aviso de la otra cuenta. |
| RF-04 | En Gestión de identidad, listar las cuentas y asignar un rol de prueba. Deshabilitar una de las cuentas y comprobar el siguiente ingreso desde una sesión nueva. En Productos internos, comprobar que aparece el producto creado. |
| RF-04 y HU-05 | Consultar auditoría y métricas con permiso (200), con una cuenta sin permiso (403) y sin sesión (401). Antes de editar, filtrar auditoría por `PantryAppService.UpdateAsync` y comprobar el estado vacío. Tras editar, comprobar las operaciones y las fechas UTC. Comparar las notas de prueba con el resultado y las tablas de auditoría. |
| HU-05 | Consultar un período vacío. Cargar en `AppExternalApiCalls` cuatro llamadas con hora UTC actual. Por código, registrar una encontrada de 100 ms y una limitada de 300 ms. Por texto, registrar una no encontrada de 80 ms y un error de 120 ms. La API y Angular muestran cuatro llamadas. Por código, el promedio es 200 ms, el máximo es 300 ms y aparecen los avisos de límite y de fallas altas. Por texto, el promedio es 100 ms y el máximo es 120 ms. |

Las [pruebas unitarias de auditoría](../test/LosTresMosqueteros.Application.Tests/Auditing/AuditEntryAppServiceUnitTests.cs) verifican los límites de fechas con reloj fijo. Las [pruebas unitarias de métricas](../test/LosTresMosqueteros.Application.Tests/Integrations/IntegrationMetricsAppServiceUnitTests.cs) comprueban que el aviso esté apagado con 399 fallas de 2.000 y encendido con 400. La [regresión del registrador](../test/LosTresMosqueteros.Domain.Tests/Integrations/ExternalApiCallRecorderTests.cs) comprueba que la advertencia de guardado conserve la operación, el resultado y el tipo de error, sin copiar el detalle de la excepción.

La comprobación local se realizó con Chrome en español a 1366 px y en inglés a 390 px. Se simuló el detalle del catálogo y se indujo un 503 en la primera edición de un ítem. El formulario conservó los cuatro datos y el reintento quedó guardado en SQL Server. En las tablas de auditoría no aparecieron las notas de prueba ni coincidencias con los patrones de tokens buscados. La tabla de métricas guardó solo identificador, operación, resultado, duración y fecha.

Durante la preparación, dos altas en paralelo produjeron un bloqueo mutuo de SQL Server (1205) en un intento. Las cuentas del recorrido se crearon sucesivamente y se usaron en sesiones independientes.

Pasaron 321 pruebas de .NET y 99 de Angular. El lint y la compilación de producción de Angular terminaron correctamente. La medición unitaria en Release cubrió 654 de 674 líneas válidas (97,03 %) en Domain y Application.

### Seguimiento del bloqueo de SQL Server

El 4/12/2026 se repitieron dos altas de usuarios distintos con sesiones administrativas independientes sobre una base de prueba nueva. Las solicitudes se solaparon aproximadamente 1,44 s. Ambas respondieron HTTP 200 y SQL Server registró una fila por usuario. Durante ese ensayo no apareció el 1205 en los logs de la aplicación ni en los eventos de bloqueo mutuo de la instancia. El incidente anterior sigue sin un gráfico que permita identificar la causa. Si vuelve a ocurrir, conservá la hora UTC, la instancia y el gráfico de interbloqueo en un registro privado para poder correlacionarlos.
