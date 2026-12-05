# Diseño técnico de Despensa Inteligente

## Arquitectura

Angular muestra el catálogo, la despensa y las opciones de administración. Sus servicios llaman a la API .NET. ABP gestiona la identidad y los permisos, y Entity Framework Core persiste los datos en SQL Server.

Los servicios de aplicación coordinan cada caso de uso con el dominio y con los repositorios. Para consultar Open Food Facts usan `IExternalProductCatalogClient` e `IExternalProductSearchClient`. El host implementa esos contratos con Product Opener API v3 para el detalle por código y Search-a-licious para la búsqueda paginada por texto. Los adaptadores traducen los datos al contrato de la aplicación y distinguen una respuesta ausente, un límite de consultas y un fallo. [Catálogo y contratos](TP11-Catalogo.md)

## Diagrama de dominio

El diagrama muestra las relaciones del dominio. El servicio controla la existencia del producto y la titularidad del ítem. EF Core vincula cada aviso con su ítem y cada término vigilado con sus preferencias.

```mermaid
classDiagram
    direction LR
    class IdentityUser {
        Guid Id
    }
    class Producto {
        Guid Id
        string CodigoBarras
        string Nombre opcional
        string Ingredientes opcional
        string Alergenos opcional
    }
    class PantryItem {
        Guid Id
        Guid OwnerId
        Guid ProductId
        decimal Quantity opcional
        string Unit opcional
        DateOnly ExpirationDate opcional
        string PrivateNote opcional
        PantryItemStatus Status
    }
    class UserPreference {
        Guid Id
        Guid UserId
        bool ShowAlerts
        string PhotoDataUrl opcional
    }
    class WatchedItem {
        Guid Id
        Guid UserPreferenceId
        string Name
        string NormalizedName
    }
    class ExpirationWarning {
        Guid PantryItemId
        WarningType Type
        int DaysRemaining
        bool IsActive
    }
    class ExternalApiCall {
        ExternalApiOperation Operation
        ExternalApiOutcome Outcome
        int DurationMs
        DateTime OccurredAt
    }
    IdentityUser "1" --> "0..*" PantryItem : OwnerId
    IdentityUser "1" --> "0..1" UserPreference : UserId
    Producto "1" <-- "0..*" PantryItem : ProductId
    UserPreference "1" *-- "0..*" WatchedItem
    PantryItem "1" *-- "0..*" ExpirationWarning
```

- **Catálogo compartido.** `Producto` tiene un índice único por código. Guardar dos veces el mismo código reutiliza la fila. Cada `PantryItem` referencia un producto existente y pertenece al usuario de la sesión. Los ítems consumidos siguen en la despensa hasta su eliminación explícita.
- **Preferencias.** `UserPreference` contiene la foto opcional, la opción de mostrar alertas y los términos vigilados. Cada `WatchedItem` se compara tanto con ingredientes como con alérgenos. Un resultado puede incluir una coincidencia y un campo no verificable. La evaluación es informativa. [Comportamiento de las advertencias](Catalogo-y-advertencias.md)
- **Vencimientos.** Una misma regla de dominio calcula los estados con fecha UTC y un umbral inclusivo de tres días. El proceso periódico corre cada minuto. Actualiza el aviso existente al cambiar la fecha y lo desactiva al consumir el ítem. El índice único por ítem y tipo impide avisos duplicados.
- **Métricas y privacidad.** `ExternalApiCall` registra operación, resultado, duración y momento en UTC. Los productos internos, la auditoría y las métricas exigen sus respectivos permisos de ABP. El panel de auditoría muestra fecha, operación y resultado. Los parámetros sensibles del perfil y las notas se excluyen de la auditoría. [Métricas](Metricas-de-integracion.md) · [Administración](Administracion.md)

## Comprobaciones reproducibles

Desde la raíz del repositorio, ejecutá `dotnet test LosTresMosqueteros.slnx -c Release`. Incluye pruebas de dominio, servicios, persistencia y HTTP. Las pruebas de los adaptadores usan respuestas controladas. En `angular`, ejecutá `yarn lint`, `yarn test --watch=false` y `yarn build:prod`.

La resolución de Yarn limita a `22.1.9` el Angular CLI que usa `@abp/ng.schematics`. Esa versión queda fuera del rango menor declarado por ABP, conserva la utilidad que usa el generador y elimina la dependencia de `pacote` que incorporaba `tar` y `glob`. El CLI principal de la aplicación sigue en `22.3.0`. Para retirar la resolución cuando ABP actualice su dependencia, verificá el lock congelado, la regeneración de proxies y las pruebas de Angular.

Para una prueba integrada, usá una base de prueba y dos cuentas. Guardá un producto dos veces con el mismo código y agregalo a la despensa de una cuenta. Iniciá sesión con la otra y verificá que sólo vea sus ítems. Al consultar o guardar un producto con datos incompletos, comprobá que se indiquen los campos no verificables. Para revisar el proceso periódico, agregá un ítem con vencimiento a tres días UTC, dejá correr dos ciclos y comprobá que se mantenga un solo aviso.
