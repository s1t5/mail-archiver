# 📧 Mail Archiver Documentation {#mail-archiver-documentation}

<div class="docs-lead" markdown>
**Archivo de correo electrónico auto-alojado — archiva, busca y exporta correo de cualquier proveedor.**
Configúralo una vez, conserva cada mensaje y encuéntralo de nuevo años después.
</div>

<div class="grid cards" markdown>

-   :material-rocket-launch:{ .lg .middle } __Primeros pasos__

    ---

    Instala Mail Archiver con Docker Compose y conecta tu primer Buzón.

    [:octicons-arrow-right-24: Setup and parameters](Setup.md)

-   :material-magnify:{ .lg .middle } __Encuentra cualquier cosa__

    ---

    Búsqueda de texto completo en cada Cuenta, con filtros, ordenación y acciones en lote.

    [:octicons-arrow-right-24: Mail search](Search.md)

-   :material-api:{ .lg .middle } __Automatízalo__

    ---

    Lee tu Archivo desde scripts y agentes de IA — claves de API de solo lectura y con alcance limitado.

    [:octicons-arrow-right-24: REST API](API.md) · [:octicons-arrow-right-24: MCP server](MCP.md)

-   :material-shield-lock:{ .lg .middle } __Asegúralo__

    ---

    Autenticación de dos factores, SSO, registro de acceso y políticas de Retención.

    [:octicons-arrow-right-24: Two-factor auth](TwoFactor.md) · [:octicons-arrow-right-24: OIDC / SSO](OIDC_Implementation.md)

</div>

## 🛠️ Instalación y Mantenimiento {#installation-maintenance}

<div class="grid cards" markdown>

-   :material-cog:{ .lg .middle } __Setup and parameters__

    ---

    Cada variable de entorno, Kestrel HTTPS y gestión de secretos.

    [:octicons-arrow-right-24: Read](Setup.md)

-   :material-server-network:{ .lg .middle } __Reverse proxy__

    ---

    Coloca Mail Archiver detrás de nginx o Caddy con terminación TLS.

    [:octicons-arrow-right-24: Read](ReverseProxy.md)

-   :material-database-arrow-up:{ .lg .middle } __PostgreSQL upgrade__

    ---

    Pasa a una nueva versión principal de PostgreSQL sin perder datos.

    [:octicons-arrow-right-24: Read](PostgreSQLUpgrade.md)

-   :material-database-cog:{ .lg .middle } __Database maintenance__

    ---

    VACUUM, ANALYZE y mantener el Archivo con capacidad de respuesta a lo largo del tiempo.

    [:octicons-arrow-right-24: Read](DatabaseMaintenance.md)

-   :material-backup-restore:{ .lg .middle } __Backup and restore__

    ---

    Realiza una Copia de seguridad de la base de datos y su Restauración — incluyendo configuraciones de Proxmox.

    [:octicons-arrow-right-24: Read](BackupRestore.md)

-   :material-flask:{ .lg .middle } __Local test environment__

    ---

    Ejecuta una instancia temporal localmente antes de tocar producción.

    [:octicons-arrow-right-24: Read](LocalTestEnvironment.md)

</div>

## 📥 Entrada de Correo {#getting-mail-in}

<div class="grid cards" markdown>

-   :material-account-plus:{ .lg .middle } __Account import__

    ---

    Añade muchas Cuentas a la vez desde un archivo CSV.

    [:octicons-arrow-right-24: Read](Account-Import.md)

-   :material-email-sync:{ .lg .middle } __Sincronización__

    ---

    Sincronización rápida vs. completa, puntos de control y qué sucede cuando una Sincronización falla.

    [:octicons-arrow-right-24: Read](Synchronization.md)

-   :material-console:{ .lg .middle } __CLI commands__

    ---

    Importa Archivos existentes desde la línea de comandos y mueve mensajes originales almacenados entre la base de datos y el sistema de archivos.

    [:octicons-arrow-right-24: Read](CLI.md)

-   :material-upload:{ .lg .middle } __Web import (EML / MBox)__

    ---

    Sube un archivo MBox o un ZIP de archivos EML a través del navegador.

    [:octicons-arrow-right-24: Read](Import-EML-MBox.md)

-   :material-inbox:{ .lg .middle } __SMTP ingest__

    ---

    Permite que un MTA ascendente envíe correo a un receptor SMTP integrado y mapea los destinatarios a Cuentas existentes o aprovisionadas automáticamente.

    [:octicons-arrow-right-24: Read](SmtpIngest.md)

-   :material-timer-sand:{ .lg .middle } __Rate limit handling__

    ---

    Seguimiento de ancho de banda y cómo las Sincronizaciones pausadas se reanudan por sí solas.

    [:octicons-arrow-right-24: Read](RateLimitHandling.md)

</div>

## 🔍 Trabajando con el Archivo {#working-with-the-archive}

<div class="grid cards" markdown>

-   :material-magnify:{ .lg .middle } __Mail search__

    ---

    Sintaxis de consulta, filtros, ordenación, paginación y acciones en lote.

    [:octicons-arrow-right-24: Read](Search.md)

-   :material-progress-clock:{ .lg .middle } __Background jobs__

    ---

    Vigila las Sincronizaciones, importaciones, Restauraciones y exportaciones — y cancélalas de forma segura.

    [:octicons-arrow-right-24: Read](BackgroundJobs.md)

-   :material-swap-horizontal:{ .lg .middle } __Mailbox migration__

    ---

    Copia correo entre Buzones preservando la estructura de Carpetas.

    [:octicons-arrow-right-24: Read](MailboxMigration.md)

-   :material-download:{ .lg .middle } __Account export (EML / MBox)__

    ---

    Escribe toda una Cuenta de nuevo como un Archivo EML o MBox portable.

    [:octicons-arrow-right-24: Read](Export-Account.md)

-   :material-email-lock:{ .lg .middle } __Original message storage__

    ---

    Mantén el mensaje tal como se recibió, para que DKIM siga verificando y las exportaciones sean byte a byte exactas.

    [:octicons-arrow-right-24: Read](RawMessages.md)

-   :material-content-duplicate:{ .lg .middle } __Attachment deduplication__

    ---

    Cómo los Adjuntos idénticos se almacenan una vez en lugar de muchas veces.

    [:octicons-arrow-right-24: Read](AttachmentDeduplication.md)

-   :material-file-pdf-box:{ .lg .middle } __XRechnung invoice preview__

    ---

    Lee los Adjuntos XML de XRechnung como un PDF directamente en el Archivo.

    [:octicons-arrow-right-24: Read](EInvoicing.md)

-   :material-calendar-arrow-right:{ .lg .middle } __Date-windowed offload__

    ---

    Mueve el correo más antiguo a otra Cuenta, ventana por ventana.

    [:octicons-arrow-right-24: Read](Offload.md)

-   :material-harddisk:{ .lg .middle } __Per-account storage__

    ---

    Mira cuánto espacio ocupa cada Buzón.

    [:octicons-arrow-right-24: Read](AccountStorage.md)

</div>

## 🔐 Administración y Seguridad {#administration-security}

<div class="grid cards" markdown>

-   :material-account-group:{ .lg .middle } __User management__

    ---

    Crea usuarios, otorga derechos de administrador, asigna Permisos de Buzón y cambia tu propia contraseña.

    [:octicons-arrow-right-24: Read](UserManagement.md)

-   :material-two-factor-authentication:{ .lg .middle } __Two-factor authentication__

    ---

    Configuración de TOTP, códigos de respaldo y qué hacer cuando se pierde un dispositivo.

    [:octicons-arrow-right-24: Read](TwoFactor.md)

-   :material-key-chain:{ .lg .middle } __OIDC / SSO__

    ---

    Inicia sesión a través de Entra ID, Authelia u otro proveedor de identidad.

    [:octicons-arrow-right-24: Read](OIDC_Implementation.md)

-   :material-text-box-search:{ .lg .middle } __Access logging__

    ---

    Quién abrió, buscó, exportó o eliminó qué.

    [:octicons-arrow-right-24: Read](Logs.md)

-   :material-file-export:{ .lg .middle } __Audit data export__

    ---

    Exporta el rastro de auditoría para revisiones de cumplimiento.

    [:octicons-arrow-right-24: Read](AuditExport.md)

-   :material-lifebuoy:{ .lg .middle } __Emergency account recovery__

    ---

    Recupera el acceso cuando una Cuenta esté bloqueada.

    [:octicons-arrow-right-24: Read](EmergencyAccountRecovery.md)

-   :material-delete-sweep:{ .lg .middle } __Retention policies__

    ---

    Eliminación automática del servidor de correo o del Archivo local.

    [:octicons-arrow-right-24: Read](RetentionPolicies.md)

</div>

## ☁️ Guías de Proveedores {#provider-guides}

<div class="grid cards" markdown>

-   :material-microsoft:{ .lg .middle } __Azure app registration (M365)__

    ---

    Registra una aplicación y configura la Retención para Microsoft 365.

    [:octicons-arrow-right-24: Read](AZURE_APP_REGISTRATION_M365.md)

-   :material-domain:{ .lg .middle } __M365 tenant mailbox import__

    ---

    Importación masiva de cada Buzón de un tenant desde un único formulario.

    [:octicons-arrow-right-24: Read](M365TenantImport.md)

-   :material-email-multiple:{ .lg .middle } __Mailcow instances__

    ---

    Selecciona Buzones centralmente y provisiona contraseñas de aplicación IMAP dedicadas.

    [:octicons-arrow-right-24: Read](Mailcow.md)

-   :material-account-key:{ .lg .middle } __Personal Microsoft accounts__

    ---

    Outlook.com, Hotmail y M365 Family mediante el flujo de código de dispositivo.

    [:octicons-arrow-right-24: Read](MSA_Outlook_Setup.md)

-   :material-google:{ .lg .middle } __Gmail best practices__

    ---

    Contraseñas de aplicación, etiquetas, expunge y los límites de velocidad de Gmail.

    [:octicons-arrow-right-24: Read](GmailBestPractices.md)

-   :material-email-off:{ .lg .middle } __Yahoo mail limitations__

    ---

    Lo que los endpoints de IMAP y exportación de Yahoo no harán.

    [:octicons-arrow-right-24: Read](YahooMailExportLimitations.md)

</div>

## 🔌 Acceso Programático {#programmatic-access}

<div class="grid cards" markdown>

-   :material-api:{ .lg .middle } __REST API__

    ---

    Acceso de solo lectura al Archivo con claves de API con alcance limitado por usuario.

    [:octicons-arrow-right-24: Read](API.md)

-   :material-robot:{ .lg .middle } __MCP server__

    ---

    Expón el Archivo a agentes de IA como herramientas descubribles.

    [:octicons-arrow-right-24: Read](MCP.md)

</div>

## 🧰 Operaciones y Desarrollo {#operations-development}

<div class="grid cards" markdown>

-   :material-translate:{ .lg .middle } __Language and localization__

    ---

    Cambia el idioma de la interfaz y cómo añadir una traducción.

    [:octicons-arrow-right-24: Read](Localization.md)

-   :material-docker:{ .lg .middle } __Docker Compose logs__

    ---

    Lee los logs de los contenedores y cambia el nivel de log.

    [:octicons-arrow-right-24: Read](DockerComposeLogs.md)

-   :material-heart-pulse:{ .lg .middle } __Health and metrics__

    ---

    Vigila liveness, readiness y métricas del Archivo desde Prometheus u otro sistema de monitorización.

    [:octicons-arrow-right-24: Read](Monitoring.md)

-   :material-tag:{ .lg .middle } __Development versions__

    ---

    Cambia a una etiqueta de desarrollo para probar próximos cambios.

    [:octicons-arrow-right-24: Read](DevTag.md)

</div>

---

<div class="docs-footer-note" markdown>
:material-pencil: **Esta documentación se está expandiendo continuamente.**
Si detectas un error o tienes una sugerencia, por favor
[open an issue](https://github.com/s1t5/mail-archiver/issues) o envía un pull request.
</div>
