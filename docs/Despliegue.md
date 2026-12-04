# Despliegue de Despensa Inteligente

## Angular

La compilación de producción carga `/dynamic-env.json` al iniciar. El archivo inicial contiene `{}` y conserva las direcciones locales. Usá las URL públicas de tu instalación.

| Clave de Angular | URL |
| --- | --- |
| `application.baseUrl` y `oAuthConfig.redirectUri` | Aplicación Angular |
| `oAuthConfig.issuer` | Backend HTTPS con barra final |
| `apis.default.url` y `apis.AbpAccountPublic.url` | Backend HTTPS |

Para construir la imagen del sitio, ejecutá `docker build -f angular/Dockerfile .` desde la raíz. Si ejecutás `yarn start`, las direcciones de desarrollo están en `angular/src/environments/environment.ts`.

## Servidor y migrador

- En el host, configurá `App__SelfUrl` y `AuthServer__Authority` con la URL HTTPS del backend. Usá la URL exacta de Angular en `App__AngularUrl`, `App__CorsOrigins` y `App__RedirectAllowedUrls`. Mantené habilitado `AuthServer__RequireHttpsMetadata`.
- Al ejecutar DbMigrator para ese entorno, indicá la URL de Angular en `OpenIddict__Applications__LosTresMosqueteros_App__RootUrl` y la del backend en `OpenIddict__Applications__LosTresMosqueteros_Swagger__RootUrl`. El migrador registra los retornos de Angular y de Swagger en OpenIddict.
- Colocá `openiddict.pfx` en el directorio de ejecución del host. Configurá `AuthServer__CertificatePassPhrase`, las credenciales de la instalación y `StringEncryption__DefaultPassPhrase` en el entorno privado. Conservá el valor de cifrado de las instalaciones existentes.

## Actualizar una instalación existente

Antes de actualizar, identificá la revisión instalada y asegurate de poder restaurar la base y la configuración privada desde un respaldo protegido. Registrá por instalación quién verificó cada punto, cuándo y con qué resultado, sin incluir contraseñas, frases de cifrado, certificados privados ni tokens.

| Qué revisar | Qué hacer y cómo comprobarlo |
| --- | --- |
| Cuenta administradora | El migrador exige `InitialAdmin__Password` al crear el administrador inicial. Si ya existe la cuenta prevista o hay un usuario con el rol administrador, el migrador conserva las cuentas y sus contraseñas. Revisá el registro de instalación y de cambios de contraseña para saber si se usó una credencial de ejemplo y si se cambió después. Si no podés acreditar que es privada, cambiala desde la administración autorizada. Confirmá en una sesión nueva que la misma cuenta conserva el acceso esperado a **Usuarios** y **Métricas de integración**. |
| Frase de cifrado de ABP | Conservá `StringEncryption__DefaultPassPhrase` al actualizar. Si un valor de ejemplo protegió datos existentes, prepará su migración en una copia aislada antes de cambiar la frase. Verificá que los ajustes cifrados sigan funcionando con la nueva configuración y que el respaldo permita volver al estado previo. Cambiar sólo la variable puede impedir leer datos cifrados con la frase anterior. |
| Certificado de OpenIddict | Si se reutilizó una contraseña de ejemplo con el PFX o no se puede confirmar su procedencia, planificá el reemplazo del certificado y de su clave privada. Prepará un PFX con contraseña exclusiva, guardalo junto con su configuración privada y probá el inicio y cierre de sesión con el certificado nuevo. El cambio de clave puede requerir un nuevo ingreso de los usuarios. |
| Logs y auditorías anteriores | Revisá quién puede acceder a los registros, exportaciones y respaldos previos. Aplicá la política de retención de la instalación y mantené esos registros fuera de la documentación compartida. Registrá si se verificó el acceso y si queda una acción de retención pendiente. |
