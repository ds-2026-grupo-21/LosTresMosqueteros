# Despensa Inteligente

Consultá productos de Open Food Facts, organizá tu despensa y revisá qué vence próximamente. Tu cuenta guarda tus ítems, tus notas y los términos que elegís vigilar.

## Usar la aplicación

1. Abrí la dirección que te dio quien administra la instalación e **iniciá sesión**.
2. En **Catálogo**, buscá por código de barras o escribí un nombre, una marca o una categoría. Abrí la ficha y elegí **Agregar a mi despensa**. La cantidad, la unidad y la fecha de vencimiento son opcionales.
3. En **Mi despensa**, editá tus ítems, agregá una nota privada o marcalos como consumidos. Los consumidos siguen en el historial hasta que los elimines.
4. En **Mis preferencias**, cargá los términos que querés vigilar y elegí si querés **Mostrar alertas**. Las advertencias son informativas. «No verificable» indica que los datos disponibles no alcanzan para evaluar ese campo.

Encontrá los pasos de cada pantalla en la [guía de uso](https://github.com/ds-2026-grupo-21/LosTresMosqueteros/wiki).

## Ejecutar en tu computadora

Necesitás .NET SDK 10, SQL Server Developer o Express en ejecución, Node.js 24.15 o posterior dentro de la versión 24, Yarn Classic 1.22 y la CLI de ABP. Para `abp install-libs` en Windows usamos el paquete `Volo.Abp.Cli` 10.6.1. Tu usuario de Windows necesita permiso para crear o actualizar la base. Ejecutá los comandos desde la raíz de la carpeta del proyecto en PowerShell.

**1. Prepará las dependencias y el certificado local.**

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

**2. Prepará la base y la cuenta inicial.** Para SQL Server Express, usá `localhost\SQLEXPRESS` en el valor de `Server`. El comando de abajo te pide una contraseña privada y el migrador lee `InitialAdmin__Password` para crear la cuenta `admin`. Si la cuenta ya existe, omití la línea que define esa variable. Conservá la contraseña de forma privada.

```powershell
$env:ConnectionStrings__Default = 'Server=localhost;Database=LosTresMosqueteros;Trusted_Connection=True;TrustServerCertificate=True'
$env:InitialAdmin__Password = [System.Net.NetworkCredential]::new('', (Read-Host 'Contraseña inicial de admin' -AsSecureString)).Password
Push-Location src/LosTresMosqueteros.DbMigrator
try {
    dotnet run
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la base de datos.' }
} finally {
    Pop-Location
    Remove-Item Env:InitialAdmin__Password -ErrorAction SilentlyContinue
}
```

**3. Iniciá el servidor** en la misma terminal, una vez que el migrador termine correctamente. Si es una instalación nueva, usá una frase de cifrado aleatoria y guardala en un lugar privado. En una instalación existente, usá la misma frase para mantener legibles los datos cifrados.

```powershell
$env:StringEncryption__DefaultPassPhrase = [System.Net.NetworkCredential]::new('', (Read-Host 'Frase de cifrado de esta instalación' -AsSecureString)).Password
Push-Location src/LosTresMosqueteros.HttpApi.Host
dotnet run --launch-profile LosTresMosqueteros.HttpApi.Host
```

**4. Abrí la aplicación.** En otra terminal, abrí la carpeta del proyecto y ejecutá los siguientes comandos.

```powershell
cd angular
yarn start
```

Ingresá en `http://localhost:4200` con `admin` y la contraseña de esa instalación. Para cargar tu primer ítem, abrí el catálogo, consultá un producto y agregalo a **Mi despensa**.

### Configuración

| Variable | Para qué se usa |
| --- | --- |
| `ConnectionStrings__Default` | Conecta el migrador y el servidor con la misma base SQL Server. |
| `InitialAdmin__Password` | Se usa al crear el primer administrador. |
| `StringEncryption__DefaultPassPhrase` | Configura el cifrado del servidor. Conservá el mismo valor en cada arranque de una instalación existente. |

Las direcciones y el certificado para una instalación publicada están en la [guía de despliegue](docs/Despliegue.md).

## Comprobar el catálogo externo

El 3 de diciembre de 2026, desde la aplicación, Product Opener API v3 devolvió la ficha de `3017620422003` y la imagen se cargó. Search-a-licious devolvió diez productos por página en las dos primeras páginas de «nutella» y se pudo abrir una ficha desde la segunda página. En otra comprobación, dos guardados simultáneos del mismo código devolvieron el mismo identificador interno y dejaron una fila en SQL Server.

Para repetirlo, iniciá sesión, abrí **Catálogo**, consultá el código y después buscá «nutella». Los productos, el orden y los datos disponibles pueden variar. [Contratos de integración](docs/TP11-Catalogo.md) · [Diseño técnico y diagrama de dominio](docs/Diseno-tecnico.md)

## Ejecutar las pruebas

Desde la raíz del proyecto en PowerShell:

```powershell
dotnet test LosTresMosqueteros.slnx -c Release
Push-Location angular
yarn lint
yarn test --watch=false
yarn build:prod
Pop-Location
```

Las pruebas del proveedor usan respuestas controladas. El apartado anterior explica cómo repetir la consulta real.
