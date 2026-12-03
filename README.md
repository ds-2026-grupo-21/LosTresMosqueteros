# Despensa Inteligente

Trabajo Práctico Final de Desarrollo de Software 2026 · UTN FRCU · Grupo LosTresMosqueteros.

Cada persona puede consultar productos en Open Food Facts, guardarlos en el catálogo y agregarlos a su despensa. La aplicación compara los ingredientes y alérgenos disponibles con las preferencias de la cuenta. También permite llevar notas privadas y consultar próximos vencimientos. Las advertencias son informativas.

## Recorrido de la aplicación

| Pantalla | Qué se puede comprobar |
| --- | --- |
| Perfil y preferencias | Editar nombre y correo, adjuntar una foto opcional, elegir qué ingredientes o alérgenos vigilar y activar «Mostrar alertas». |
| Catálogo | Buscar por código o texto, paginar, consultar el detalle y ver la fuente y los datos faltantes. Guardar dos veces el mismo código conserva un solo producto interno. |
| Mi despensa | Agregar un producto guardado, editar cantidad, unidad, fecha y nota, marcarlo consumido o eliminarlo. Cada cuenta ve sus propios ítems y avisos. |
| Administración | Gestionar usuarios y roles, consultar productos internos y ver auditoría y métricas según los permisos de la cuenta. |

## Ejecutar en desarrollo

Se necesitan .NET SDK 10, SQL Server Developer o Express, Node.js 24 (desde 24.15), Yarn Classic 1.22 y la [CLI de ABP](https://abp.io/docs/latest/cli). Los ejemplos parten de la raíz del repositorio y usan PowerShell 7. Los pasos del migrador y de la API también se pueden ejecutar en Windows PowerShell 5.1.

**1. Preparar dependencias y HTTPS.**

```powershell
dotnet restore LosTresMosqueteros.slnx
Push-Location src/LosTresMosqueteros.HttpApi.Host
abp install-libs
Pop-Location
dotnet dev-certs https --trust
Push-Location angular
yarn install --frozen-lockfile
Pop-Location
```

**2. Crear o actualizar la base.** Usar la misma conexión para el migrador y la API. En una base nueva, elegir la contraseña de la cuenta `admin` y conservarla de forma privada. Si la cuenta ya existe, omitir la línea que asigna `InitialAdmin__Password`. Para una instancia Express, reemplazar `localhost` por `localhost\SQLEXPRESS`.

```powershell
$env:ConnectionStrings__Default = 'Server=localhost;Database=LosTresMosqueteros;Trusted_Connection=True;TrustServerCertificate=True'
$env:InitialAdmin__Password = [System.Net.NetworkCredential]::new('', (Read-Host 'Contraseña inicial de admin' -AsSecureString)).Password
Push-Location src/LosTresMosqueteros.DbMigrator
dotnet run
Pop-Location
Remove-Item Env:InitialAdmin__Password -ErrorAction SilentlyContinue
```

Para reproducir los seis ítems de ejemplo del TP08 en una base de prueba, cargar antes un producto y ejecutar el migrador con `DataSeed__IncludeSamplePantry=true`. En la instalación normal los datos de ejemplo están desactivados.

Volver a ejecutar el migrador conserva la cuenta existente y sus datos. Si la instalación se creó con la contraseña de ejemplo anterior, quien administra esa instalación debe cambiarla desde **Mi cuenta**, cerrar sesión y comprobar el ingreso con la nueva. Registrar en el issue sólo el entorno y el resultado. Si una migración detecta códigos de barras duplicados, revisar esos productos antes de reintentar.

**3. Iniciar la API** en la misma terminal para conservar la conexión. En una instalación nueva, generar una frase de cifrado aleatoria y conservarla en el almacén privado del entorno. En una instalación existente, usar su valor vigente para mantener legibles los datos cifrados.

```powershell
$env:StringEncryption__DefaultPassPhrase = [System.Net.NetworkCredential]::new('', (Read-Host 'Frase de cifrado de esta instalación' -AsSecureString)).Password
Push-Location src/LosTresMosqueteros.HttpApi.Host
dotnet run
```

Swagger queda disponible en [localhost:44312/swagger](https://localhost:44312/swagger). Las operaciones privadas requieren iniciar sesión.

**4. Iniciar Angular** en otra terminal.

```powershell
cd angular
yarn start
```

Abrir [localhost:4200](http://localhost:4200). Para comprobar el acceso privado, ingresar a **Mi despensa**, cerrar sesión desde el menú de la cuenta y volver a abrir `/pantry`. La aplicación debe pedir el ingreso otra vez. Las instrucciones para regenerar los proxies están en el [README de Angular](angular/README.md). Para probar la privacidad de los ítems, ingresar con dos cuentas y agregar un producto a la despensa de una de ellas.

### Configuración de despliegue

El sitio Angular carga `dynamic-env.json` al iniciar. El archivo inicial contiene `{}` y usa las direcciones locales. Para desplegar, completar `application.baseUrl` y `oAuthConfig.redirectUri` con la URL pública de Angular, y `oAuthConfig.issuer`, `apis.default.url` y `apis.AbpAccountPublic.url` con las del backend. El host y los clientes de OpenIddict deben usar esas mismas direcciones en su configuración. Fuera de desarrollo, el host requiere el certificado de OpenIddict (`openiddict.pfx`) y su contraseña en `AuthServer__CertificatePassPhrase`. Proveer el certificado y las credenciales al desplegar. Para construir la imagen Angular, ejecutar `docker build -f angular/Dockerfile .` desde la raíz.

Para los demás entornos, configurar los orígenes exactos del frontend en `App__CorsOrigins` y `App__RedirectAllowedUrls`.

## Pruebas y cobertura

```powershell
dotnet test LosTresMosqueteros.slnx -c Release
Push-Location angular
yarn lint
yarn test --watch=false
yarn build:prod
Pop-Location
```

Las suites usan proveedores simulados y bases de prueba. Para la entrega también verificamos las migraciones en SQL Server y el recorrido de Angular con la API. El mínimo de la cátedra es **70 % de líneas del código propio de Dominio y Aplicación cubiertas por pruebas unitarias**. El grupo se propuso llegar al **90 %** en el cierre. El [issue de verificación final](https://github.com/ds-2026-grupo-21/LosTresMosqueteros/issues/40) reúne las comprobaciones pendientes. Los dos jobs de integración continua son `backend` y `frontend`. [GitHub Actions](https://github.com/ds-2026-grupo-21/LosTresMosqueteros/actions).

Para repetir la medición en una misma revisión, desde la raíz:

```powershell
$resultados = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
dotnet test test/LosTresMosqueteros.Domain.Tests -c Release --settings CodeCoverage.runsettings --collect:"Code Coverage;Format=Cobertura" --results-directory "$resultados/Domain"
dotnet test test/LosTresMosqueteros.Application.Tests -c Release --settings CodeCoverage.runsettings --collect:"Code Coverage;Format=Cobertura" --results-directory "$resultados/Application"
$dominio = Get-ChildItem "$resultados/Domain" -Recurse -Filter *.cobertura.xml
$aplicacion = Get-ChildItem "$resultados/Application" -Recurse -Filter *.cobertura.xml
./etc/scripts/medir-cobertura-unitaria.ps1 -DomainXml $dominio.FullName -ApplicationXml $aplicacion.FullName
```

## Comprobación de Open Food Facts

Desde el catálogo de Angular consultamos el código `3017620422003` y buscamos `nutella`. En la prueba del 30/11/2026 la API devolvió el detalle del código, y las páginas 1 y 2 de la búsqueda devolvieron cinco productos cada una. En Chrome a 390 px de ancho abrimos un resultado para ver su detalle. También obtuvimos resultados para la marca `Ferrero` y la categoría `cereales`. Guardar dos veces el código devolvió el mismo identificador interno. El contenido y la disponibilidad del proveedor pueden variar. [Contratos y ejemplos de respuestas](docs/TP11-Catalogo.md).

## Documentación

- [Modelo de dominio y diagrama](https://github.com/ds-2026-grupo-21/LosTresMosqueteros/wiki/Modelo-de-dominio) y [arquitectura y despliegue](https://github.com/ds-2026-grupo-21/LosTresMosqueteros/wiki/Arquitectura-y-despliegue).
- [Catálogo y prueba con el proveedor](docs/TP11-Catalogo.md), [guardado y preferencias](docs/TP11-Integracion.md) y [advertencias alimentarias](docs/Catalogo-y-advertencias.md).
- [Administración y auditoría](docs/Administracion.md) y [métricas de integración](docs/Metricas-de-integracion.md).
- [Flujo de contribución y entrega](CONTRIBUTING.md) e [índice de la Wiki](https://github.com/ds-2026-grupo-21/LosTresMosqueteros/wiki).

**Integrantes** · [Jesica Cassanego](https://github.com/jesyk-Daiana) · [Lara Villaverde](https://github.com/laravillaverde29) · [Marcos Tournoud](https://github.com/Hattingg)
