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
