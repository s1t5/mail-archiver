# 📋 Registro de acceso {#access-log}

[← Volver al índice de la documentación](index.md)

## 📋 Resumen {#overview}

Esta guía explica la funcionalidad del registro de acceso en la aplicación Mail Archiver, la cual permite el registro y la visualización de las actividades de los usuarios dentro del sistema. Esta funcionalidad es crucial para fines de monitoreo, seguridad y depuración.

## 📊 Qué se registra {#what-is-logged}

La aplicación registra varios tipos de actividades de usuario, incluyendo:

1. **Inicio y cierre de sesión** - Registro de las operaciones de inicio y cierre de sesión
2. **Operaciones de búsqueda** - Registro de las solicitudes de búsqueda de correo electrónico dentro del sistema
3. **Apertura de correo electrónico** - Registro de cuando los usuarios abren el contenido de un correo electrónico
4. **Descarga de correo electrónico** - Registro de cuando los usuarios descargan correos electrónicos
5. **Restauración de correo electrónico** - Registro de cuando los usuarios restauran correos electrónicos archivados
6. **Gestión de Cuenta** - Registro de acciones relacionadas con la Cuenta
7. **Operaciones de eliminación** - Registro de acciones de eliminación
8. **Exportación de datos de auditoría** - Registro de las ejecuciones de exportación de datos de auditoría (inicio y resultado, ver [Exportación de datos de auditoría](AuditExport.md))

## 📝 Tipos de acción y descripciones {#action-types-and-descriptions}

Las acciones registradas se categorizan en los siguientes tipos:

### Login {#login}
- **Descripción**: Registra cuando un usuario inicia sesión en el sistema
- **Detalles**: Nombre de usuario, marca de tiempo

### Logout {#logout}
- **Descripción**: Registra cuando un usuario cierra sesión en el sistema
- **Detalles**: Nombre de usuario, marca de tiempo

### Search {#search}
- **Descripción**: Registra las solicitudes de búsqueda dentro del sistema de correo electrónico
- **Detalles**: Nombre de usuario, marca de tiempo, parámetros de búsqueda

### Open {#open}
- **Descripción**: Registra cuando un usuario abre un correo electrónico
- **Detalles**: Nombre de usuario, marca de tiempo, ID de correo electrónico, remitente, asunto

### Download {#download}
- **Descripción**: Registra cuando los usuarios descargan correos electrónicos
- **Detalles**: Nombre de usuario, marca de tiempo, ID de correo electrónico, remitente, asunto

### Restore {#restore}
- **Descripción**: Registra cuando los usuarios restauran correos electrónicos archivados
- **Detalles**: Nombre de usuario, marca de tiempo, ID de correo electrónico, remitente, asunto

### Account {#account}
- **Descripción**: Registra acciones relacionadas con la Cuenta (creación, modificación, etc.)
- **Detalles**: Nombre de usuario, marca de tiempo, ID de Cuenta

### Deletion {#deletion}
- **Descripción**: Registra las operaciones de eliminación en correos electrónicos u otros recursos
- **Detalles**: Nombre de usuario, marca de tiempo, recurso afectado
- **Motivo de eliminación**: Con `DeletionPolicy:RequireReason=true` cada eliminación manual requiere un motivo, el cual se muestra debajo de la entrada y se almacena en el registro de acceso
- **Nota de cumplimiento**: Las operaciones de eliminación se registran para fines de auditoría de cumplimiento

## 🔍 Opciones de filtro {#filter-options}

La página de registro ofrece las siguientes opciones de filtro:

1. **Fecha** - Filtrar por rango de fechas (Desde-Hasta)
2. **Nombre de usuario** - Filtrar por un usuario específico (Solo Admin)
3. **Tipo de acción** - Filtrar por un tipo de acción específico

## 🖥️ Visualización del registro {#log-display}

Los registros se muestran en formato de tabla con las siguientes columnas:

- **Marca de tiempo**: Fecha y hora de la acción
- **Nombre de usuario**: Nombre del usuario involucrado
- **Tipo**: Tipo de acción con codificación por colores
- **Información**: Detalles adicionales sobre la acción

Para dispositivos móviles, los registros se muestran en formato de tarjeta.

## 🔐 Permisos de acceso {#access-permissions}

- **Usuarios que no son administradores**: Solo pueden ver sus propios registros
- **Usuarios administradores**: Pueden ver los registros de todos los usuarios y filtrar por usuario

## 🔌 REST API {#rest-api}

Los administradores pueden leer las mismas entradas a través de la REST API con una clave de API de administrador:

```
GET /api/v1/logs
```

El endpoint admite los mismos filtros que la página (`from`, `to`, `username`, `type`) además de paginación, y devuelve el motivo de eliminación como `deletionReason`. Consulte la documentación de la [REST API](API.md#access-logs) para obtener más detalles.

## 📤 Exportación de datos de auditoría {#audit-data-export}

Los administradores pueden abrir la página dedicada de [Exportación de datos de auditoría](AuditExport.md) directamente desde la página de Registros. Esta crea paquetes de datos masivos tabulares (INDEX.XML + CSV) desde el Archivo para herramientas de auditoría externas. Cada ejecución de exportación escribe dos entradas en el registro de acceso del tipo **Exportación de datos de auditoría** (inicio y resultado), las cuales se enumeran y se pueden filtrar en la página de Registros como todas las demás entradas.

Para más detalles, consulte la [guía de Exportación de datos de auditoría](AuditExport.md).
