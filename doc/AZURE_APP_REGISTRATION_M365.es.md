# ☁️ Guía de Registro de Aplicación de Azure y Política de Retención para Mail Archiver {#azure-app-registration-and-retention-policy-guide-for-mail-archiver}

[← Volver al Índice de Documentación](index.md)

## 📋 Descripción general {#overview}

Esta guía proporciona instrucciones detalladas para configurar el Registro de Aplicación de Azure para la recuperación de correos electrónicos y configurar las políticas de retención en la aplicación Mail Archiver.

## 📚 Tabla de contenidos {#table-of-contents}

1. [Descripción general](#overview)
2. [Registro de Aplicación de Azure para la recuperación de correos electrónicos](#azure-app-registration-for-email-retrieval)
   - [Requisitos previos](#prerequisites)
   - [Crear el registro de la aplicación](#create-app-registration)
   - [Establecer los permisos de API requeridos](#set-required-api-permissions)
   - [Generar el secreto de cliente](#generate-client-secret)
3. [Configurar la Cuenta de M365 de Mail Archiver](#configure-mail-archiver-m365-account)
4. [Configuración de la Política de Retención](#retention-policy-setup)
   - [Configurar la Política de Retención](#configure-retention-policy)

## 🌐 Descripción general {#overview}

La aplicación Mail Archiver es compatible con cuentas de Microsoft 365 (M365) utilizando el flujo de credenciales de cliente OAuth2 para la recuperación de correos electrónicos. Además, proporciona la funcionalidad de política de retención para eliminar automáticamente los correos electrónicos del servidor de correo después de un período especificado, ayudando a gestionar el espacio de almacenamiento mientras se mantiene un archivo completo.

## ☁️ Registro de Aplicación de Azure para la recuperación de correos electrónicos {#azure-app-registration-for-email-retrieval}

### 🛠️ Requisitos previos {#prerequisites}

- Acceso administrativo a Microsoft Entra ID (Azure AD)
- Un inquilino (tenant) de Microsoft 365 con licencias de Exchange Online

### 🚀 Crear el registro de la aplicación {#create-app-registration}

1. Navegue al [Microsoft Entra Admin Center](https://entra.microsoft.com)
2. Inicie sesión con su Cuenta de administrador
3. En el panel de navegación izquierdo, seleccione **App registrations**
4. Haga clic en **+ New registration** en la parte superior de la página de App registrations
5. Complete los siguientes detalles:
   - **Name**: Ingrese un nombre descriptivo (por ejemplo, "Mail Archiver M365 Provider")
   - **Supported account types**: Seleccione **Accounts in this organizational directory only** (Single tenant)
     - Esto es necesario para el flujo de credenciales de cliente utilizado por Mail Archiver
   - **Redirect URI**: Deje este campo en blanco (no es necesario para el flujo de credenciales de cliente)
6. Haga clic en **Register**

**Importante**: Anote los siguientes valores de la página **Overview**:
- **Application (client) ID** - Necesitará esto como `ClientId` en Mail Archiver
- **Directory (tenant) ID** - Necesitará esto como `TenantId` en Mail Archiver

### 🔐 Establecer los permisos de API requeridos {#set-required-api-permissions}

1. Navegue a **API permissions** en el menú izquierdo
2. Haga clic en **+ Add a permission**
3. Seleccione **Microsoft Graph**
4. Elija **Application permissions** (requerido para el flujo de credenciales de cliente de Mail Archiver)
5. Agregue los siguientes permisos:
   - **Mail.Read** - Leer correo en todos los Buzones
   - **Mail.ReadWrite** - Leer y escribir correo en todos los Buzones (para la función de Restauración, así como para la eliminación)
   - **User.Read.All** - Leer los perfiles completos de todos los usuarios (requerido para la importación de Buzones de inquilinos de Microsoft 365; también proporciona `assignedPlans` para el filtrado de licencias de Exchange)

6. Haga clic en **Add permissions**
7. **CRÍTICO**: Haga clic en **Grant admin consent for [Your Organization]**
8. Confirme haciendo clic en **Yes**

**Nota**: Los permisos de aplicación son necesarios porque Mail Archiver utiliza el flujo de credenciales de cliente para acceder a los Buzones sin interacción del usuario.

**Nota sobre el alcance del Buzón**: debido a que el secreto de cliente almacenado es para todo el inquilino, el Buzón que una Cuenta de M365 lee no es libre de cambiar para cada usuario. Solo un administrador puede cambiar el `EmailAddress` de una Cuenta de M365 que porta un secreto almacenado, o crear una nueva cuenta copiando ese secreto (`CopyCredentialsFromAccountId`). Un autogestor mantiene el Buzón al que fue asignado.

### 🔑 Generar el secreto de cliente {#generate-client-secret}

1. Navegue a **Certificates & secrets** en el menú izquierdo
2. En **Client secrets**, haga clic en **+ New client secret**
3. Proporcione una descripción (por ejemplo, "Mail Archiver Secret")
4. Seleccione un período de expiración
5. Haga clic en **Add**
6. **Importante**: Copie el **Value** inmediatamente y guárdelo de forma segura. Este secreto no se mostrará de nuevo.

## 📧 Configurar la Cuenta de M365 de Mail Archiver {#configure-mail-archiver-m365-account}

Después de completar el registro de la aplicación, debe configurar una cuenta de correo de M365 en Mail Archiver con los siguientes valores:

### 📋 Valores requeridos del Registro de la Aplicación: {#required-values-from-app-registration}

1. **Client ID**: Copie el **Application (client) ID** de la página **Overview** del registro de la aplicación
2. **Client Secret**: Copie el **Value** que guardó al crear el secreto de cliente
3. **Tenant ID**: Copie el **Directory (tenant) ID** de la página **Overview** del registro de la aplicación

### 🚀 Creación de Cuenta de M365 en Mail Archiver: {#creating-m365-account-in-mail-archiver}

1. Inicie sesión en su aplicación Mail Archiver
2. Navegue a **Mail Accounts** > **Create**
3. Complete los siguientes campos:
   - **Name**: Nombre descriptivo para la Cuenta (por ejemplo, "Sales Team M365")
   - **Email Address**: La dirección de correo del Buzón de destino para archivar
   - **Provider**: Seleccione **M365**
   - **Client ID**: Ingrese el Application (client) ID de su registro de aplicación
   - **Client Secret**: Ingrese el valor del secreto de cliente que guardó
   - **Tenant ID**: Ingrese el Directory (tenant) ID de su registro de aplicación

4. Haga clic en **Create**

### ⚠️ Notas importantes: {#important-notes}

- El campo **Email Address** debe contener el Buzón real que desea archivar al crear una única Cuenta de M365.
- El registro de la aplicación debe tener permisos para acceder al Buzón especificado.
- Para crear Cuentas para todos o para Buzones seleccionados en el inquilino a la vez, utilice la guía de [Microsoft 365 Tenant Mailbox Import](M365TenantImport.md).


## 🗑️ Configuración de la Política de Retención {#retention-policy-setup}

La aplicación Mail Archiver proporciona la funcionalidad de política de retención para eliminar automáticamente los correos electrónicos del servidor IMAP después de haber sido archivados con éxito, ayudando a gestionar el espacio de almacenamiento en el servidor IMAP mientras se mantiene un archivo completo.

### 🛠️ Configurar la Política de Retención {#configure-retention-policy}

1. Navegue a **Mail Accounts** en la aplicación Mail Archiver
2. Cree una nueva Cuenta de M365 o edite una existente
3. En el formulario de configuración de la cuenta, localice el campo **Delete After Days**
4. Ingrese el número de días después de los cuales los correos electrónicos archivados deben eliminarse del servidor:
   - Por ejemplo, ingrese `30` para eliminar correos después de 30 días
   - Deje vacío para desactivar la eliminación automática
5. Guarde la configuración de la cuenta


## ℹ️ Información sobre Buzones Migrados {#ℹ-information-regarding-migrated-mailboxes}

### 📁 Carpetas no visibles tras la migración {#folders-not-visible-after-migration}

Si ha migrado su Buzón desde otro proveedor de correo electrónico a Microsoft 365, es posible que algunas carpetas no aparezcan en la lista de carpetas.

#### 🔍 Antecedentes {#background}

Mail Archiver recupera la información de las carpetas de los Buzones de M365 a través de la API de Microsoft Graph. La aplicación solicita correctamente todas las carpetas disponibles (incluidas las carpetas ocultas) y recorre la jerarquía completa de carpetas.

Sin embargo, la API de Microsoft Graph solo devuelve las carpetas con `PR_CONTAINER_CLASS` establecido en `IPF.Note`. Durante las migraciones de Buzones desde otros sistemas de correo, las carpetas pueden tener asignada una clase de contenedor diferente, como `IPF.Imap`. Estas carpetas no se exponen a través de los puntos de acceso de listado de carpetas de la API de Graph.

Este comportamiento afecta a todas las aplicaciones que utilizan esta API para la recuperación de carpetas.

#### 🔧 Opciones de solución temporal {#workaround-options}

**Opción 1: Usar la herramienta MFCMAPI (Recomendado)**

1. Descargue [MFCMAPI](https://github.com/Microsoft/mfcmapi/) desde el repositorio oficial de Microsoft
2. Inicie MFCMAPI y conéctese a su Buzón
3. Navegue a cada carpeta faltante
4. Cambie la propiedad `PR_CONTAINER_CLASS` de `IPF.Imap` a `IPF.Note`
5. Reinicie Outlook y recargue las carpetas en Mail Archiver

**Opción 2: Recrear carpetas en Outlook**

1. Cree nuevas carpetas directamente en Outlook (estas tendrán la clase `IPF.Note` correcta)
2. Mueva todos los correos electrónicos de las carpetas migradas a las nuevas carpetas
3. Elimine las carpetas migradas antiguas si lo desea

**Opción 3: Script de PowerShell (Para cambios masivos)**

Para Buzones con muchas carpetas migradas, puede usar PowerShell con el módulo de Exchange Online para cambiar la clase de contenedor para múltiples carpetas a la vez. Contacte a su administrador de Exchange para recibir asistencia con este enfoque.


---

**Nota**: Esta guía está actualizada a 2025. Microsoft actualiza sus servicios regularmente, por lo que algunos elementos de la interfaz de usuario pueden variar. Consulte siempre la documentación más reciente de Microsoft para obtener la información más actualizada.
