# 📧 Almacenamiento del mensaje original {#original-message-storage}

[← Volver al índice de documentación](index.md)

## 📋 Descripción general {#overview}

Por defecto, el Archivo conserva las **partes analizadas** de un correo electrónico: encabezados, cuerpos de texto y HTML, y Adjuntos. Un `.eml` exportado se reconstruye a partir de esos campos.

Eso es suficiente para leer un correo electrónico, pero no es el mensaje **tal como se recibió**. Las codificaciones de transferencia, los límites MIME y el plegado de encabezados difieren del original, por lo que un mensaje reconstruido ya no verifica su firma DKIM y los escáneres de spam le asignan una puntuación diferente.

Con el almacenamiento del mensaje original habilitado, el Archivo conserva el mensaje completo tal como llegó, junto con los campos analizados. El original almacenado es lo que el Archivo puede demostrar que fue entregado.

| | Solo campos analizados | Con el original almacenado |
| --- | --- | --- |
| Encabezados, cuerpo, Adjuntos | ✅ | ✅ |
| Mensaje exacto en bytes | ❌ | ✅ |
| La firma DKIM se verifica | ❌ | ✅ |
| Uso forense (tribunal, auditoría) | limitado | ✅ |

## 🎯 Dónde se sirve el original {#where-the-original-is-served}

Una vez almacenado, el original se devuelve dondequiera que se espere un mensaje completo:

| Lugar | Qué sucede |
| --- | --- |
| Botón **Export EML** en la página de detalles del email | Sirve el original almacenado cuando existe, recurre a la reconstrucción para los correos archivados sin uno. |
| **Restauración a un Buzón** | Añade el original almacenado cuando existe, recurre a la reconstrucción para los correos archivados sin uno. |
| `GET /api/v1/emails/{id}/raw` | Descarga de REST API, ver la [guía de REST API](API.md#download-original-message). |
| `get_email_raw` | Herramienta MCP, ver la [guía de MCP](MCP.md#get_email_raw). |

La respuesta le indica qué forma obtuvo, por lo que un llamador puede distinguir un original genuino de una reconstrucción sin inspeccionar los bytes:

| Señal | Significado |
| --- | --- |
| `X-Raw-Message-Source: imap` | Copia exacta del servidor IMAP (`BODY[]` tal como se entregó). |
| `X-Raw-Message-Source: graph` | Copia exacta, el Exchange de contenido MIME devuelto. |
| `X-Raw-Message-Source: eml-file` | Copia exacta, el contenido del archivo `.eml` importado. |
| `X-Raw-Message-Source: smtp` | Copia exacta de los bytes `DATA` de SMTP recibidos por el oyente de [SMTP ingest](SmtpIngest.md). |
| `X-Raw-Message-Source: serialized` | Mensaje analizado y vuelto a escribir. Idéntico excepto que los finales de línea son CRLF (importación de MBox, recuperación de fetch de IMAP). |
| `X-Raw-Message-Sha256` | SHA-256 del original almacenado. |
| `X-Raw-Message-Reconstructed: true` | No hay original almacenado; el mensaje fue reconstruido. Sin encabezado de checksum. |
| `X-Raw-Message-Storage` | Backend del cual se leyó el original (`postgres` o `filesystem`). |

El nombre del archivo también lo dice: `email-{id}-original-...eml` para un original almacenado, `email-{id}-...eml` para una reconstrucción.

Cuando un original almacenado **falla su checksum**, la exportación y la restauración son rechazadas con un mensaje de error. Devolver la reconstrucción en su lugar ocultaría que la copia archivada fue alterada, que es exactamente lo que un archivo nunca debe hacer.

Una restauración lee el original almacenado y lo añade a través del cliente del proveedor, de modo que el Buzón recibe los encabezados originales y la estructura MIME. En IMAP, el cliente serializa el mensaje nuevamente, por lo que no se garantiza el flujo de bytes exacto en el cable. En Microsoft 365, los bytes archivados viajan sin cambios, porque Graph acepta el mensaje en forma MIME. La copia archivada en sí misma nunca se modifica.

## ⚙️ Configuración {#settings}

Todos los ajustes residen en la sección `RawMessages`, o como variables de entorno con el prefijo `RawMessages__`.

| Ajuste | Valor predeterminado | Descripción |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Almacena el mensaje original de cada correo electrónico recién archivado. Los correos archivados antes de activar esta opción no tienen original. |
| `RawMessages:MaxMessageSizeMb` | `50` | Los mensajes de mayor tamaño que este se archivan sin su original. `0` = sin límite. |
| `RawMessages:IncludeGraph` | `true` | También almacena el original para las Cuentas de Microsoft 365 (Graph). Cuesta una solicitud Graph adicional por mensaje, lo que cuenta contra el presupuesto de limitación (throttling). |
| `RawMessages:Storage` | `postgres` | Dónde se guardan los bytes del mensaje: `postgres` (en la base de datos) o `filesystem` (archivo gzip junto al Archivo). Consulte [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Directorio donde se escriben los archivos de mensajes, relativo a la raíz de contenido de la aplicación. Apunte esto a un volumen montado en Docker. |
| `RawMessages:FileSystem:ShardDepth` | `2` | Número de niveles de directorio de dos caracteres en los que se distribuye el id del correo electrónico. `2` genera 10,000 directorios, `0` es plano. Mantiene bajo el recuento de archivos por directorio en Archivos grandes. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Vuelve a calcular el SHA-256 del archivo en cada descarga y lo compara con la suma de verificación registrada en el momento del archivo. Un desajuste hace que la descarga falle con HTTP 500 en lugar de servir bytes alterados. |

### Dimensionamiento {#sizing}

El almacenamiento crece aproximadamente con el tamaño de cada correo, incluyendo sus Adjuntos, comprimidos con gzip. Los Adjuntos **no** se someten a Deduplicación dentro del original almacenado, por lo que un correo electrónico con un Adjunto grande cuesta ese Adjunto dos veces: una vez en el almacén de Adjuntos con Deduplicación y otra vez dentro del original. Planifique para aproximadamente el **doble** del tamaño de la base de datos de un Archivo sin originales.

Habilitar el ajuste no rellena el correo existente. Solo los correos electrónicos recién archivados obtienen un original.

## 💾 Backend de almacenamiento {#storage-backend}

La configuración `Storage` decide dónde residen los bytes. La **fila de metadatos siempre permanece en
la base de datos**, independientemente del backend configurado, y contiene el SHA-256, el tamaño, la
fuente de captura y (para archivos) la ruta relativa. Esa fila es lo que permite al Archivo probar lo que un
mensaje almacenado debe contener.

### postgres (por defecto) {#postgres-default}

El mensaje comprimido se encuentra en la columna `Content` de `mail_archiver."RawMessages"`.
Este es el comportamiento que el Archivo siempre ha tenido y no requiere un volumen adicional.

Elija esto cuando la base de datos ya sea su unidad de Copia de seguridad y desee tener una sola cosa para
respaldar y realizar la Restauración.

### filesystem {#filesystem}

El mensaje se escribe en `{BasePath}/{xx}/{yy}/{id}.eml.gz`, donde `xx`/`yy` se derivan
del id del correo electrónico. La fila de la base de datos conserva solo los metadatos.

Elija esto cuando el Archivo sea lo suficientemente grande como para que los originales dominen el tamaño de la base de datos, o cuando desee colocar los archivos de mensajes en un almacenamiento más barato o separado.

!!! danger "Montar un volumen en Docker"
    El `BasePath` predeterminado (`RawMessages`) se resuelve en `/app/RawMessages` **dentro del
    contenedor**. Sin un bind mount, ese directorio pertenece a la capa escribible del contenedor, por lo que cada contenedor recreado - incluyendo `docker compose down && docker compose
    up -d`, una actualización de imagen, o un reinicio del host con una capa efímera - se lleva consigo cada original almacenado mientras que las filas de la base de datos sobreviven.

    Siempre monte el directorio en el host cuando use el backend de filesystem:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    La ruta del host (`./raw-messages` aquí) es lo que usted realiza la Copia de seguridad. La ruta del contenedor debe
    coincidir con `RawMessages:FileSystem:BasePath`, o establecer `RawMessages:FileSystem:BasePath` en
    el punto de montaje que eligió. Si mueve el montaje, mantenga `BasePath` apuntando a él: los valores
    de `StoragePath` almacenados son relativos, por lo que siguen resolviéndose.

### Cambio de backends {#switching-backends}

Las lecturas siguen el almacenamiento registrado en cada fila, no la configuración establecida. Después de que
cambie `Storage`, los mensajes archivados anteriormente siguen estando disponibles para su descarga desde dondequiera que se encuentren.
La configuración solo afecta al correo **recién** archivado.

Para mover lo que ya está almacenado, ejecute la migración de almacenamiento. Consulte los
[comandos CLI](CLI.md#moving-stored-original-messages) para la referencia completa:

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Lo que la migración garantiza:

- Cada mensaje es verificado contra su checksum registrado antes de ser copiado. Un mensaje
  que falla se deja donde está y se reporta: un original corrupto nunca se propaga y
  su única copia restante nunca se elimina.
- Un archivo se elimina solo después de que la transacción de la base de datos que lo movió se haya confirmado, por lo que una ejecución
  interrumpida no puede perder la única copia.
- La ejecución se puede reanudar. El trabajo se selecciona mediante la columna `StorageType`, por lo que iniciar la
  orden de nuevo continúa con lo que aún está pendiente.
- El código de salida es `1` si algún mensaje falló, `0` de lo contrario.

No se requiere una migración para que el Archivo funcione. Solo es necesaria para mover los bytes existentes
al otro backend.

## 🛟 Copia de seguridad y restauración {#backup-and-restore}

=== "postgres backend"
    Nada extra. Los originales son parte de la base de datos y están cubiertos por el
    dump normal, ver [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Realice una Copia de seguridad del directorio `BasePath` **junto con** el dump de la base de datos.

    Una restauración de la base de datos sin los archivos deja el Archivo con filas cuyo contenido
    no se puede servir. La descarga entonces responde HTTP 404 en lugar de devolver algo
    incorrecto, y los correos electrónicos en sí mismos permanecen legibles desde sus campos analizados.

## 🗑️ Deleting an email {#deleting-an-email}

Eliminar un correo electrónico elimina también su original: las reglas de Retención, la eliminación manual individual y masiva, y la eliminación de una Cuenta de correo completa, eliminan el archivo como parte de la misma operación. Con el backend `postgres` no hay nada extra que hacer, porque los bytes viajan dentro de la fila que la cascada ya elimina.

El archivo se elimina **después** de que se confirma la fila del correo electrónico, nunca antes. Los dos pasos no pueden ser una sola transacción, porque un archivo no es parte de la transacción de la base de datos, por lo que uno de ellos tiene que ser el segundo. Este orden es el seguro: una eliminación que falla o se revierte, por ejemplo, en un registro bloqueado, deja el original intacto, y un fallo entre los dos pasos deja un archivo sin una fila, el cual el barrido de abajo reclama. El otro orden destruiría el original de un correo electrónico que aún existe.

**Los archivos huérfanos son recolectados.** Cualquier cosa que se haya escapado, incluidos los archivos dejados por eliminaciones de antes de que existiera esta limpieza, es eliminado por un barrido periódico de `BasePath` que compara cada archivo con las filas y elimina aquellos a los que ningún correo electrónico hace referencia:

| Setting | Default | Meaning |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Turn the sweep on or off |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | How often it runs |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Files younger than this are never touched |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Delay before the first run, so a pending storage migration finishes first |

El periodo de gracia es lo que hace que el barrido sea seguro: una importación escribe un archivo antes de confirmar la fila que apunta a él, y un archivo escrito hace unos momentos no debe confundirse con un huérfano. Los archivos `.tmp` escritos a medias debido a una escritura interrumpida se recolectan bajo la misma regla. Con el backend `postgres` el barrido no hace nada y ni siquiera recorre el directorio.

## 🔍 Verificando un Archivo {#verifying-an-archive}

La suma de comprobación (checksum) registrada en el momento del Archivo es lo que hace posible la verificación.

- **Al descargar** (`VerifyChecksumOnRead=true`, el predeterminado) el archivo se procesa mediante hash y se compara. Un desajuste rechaza la descarga con HTTP 500.
- **En la migración de almacenamiento** cada mensaje se verifica antes de ser copiado, en ambas direcciones.
- **Mediante un programa** (`RawMessages:IntegrityCheck:Enabled`, desactivado por defecto) una pasada en segundo plano recorre todo el Archivo: cada original almacenado se procesa mediante hash y se compara con la suma de comprobación registrada en el momento del Archivo, en ambos backends. La pasada se realiza por lotes y es segura ante reinicios: el cursor sobre los ids de mensaje y los contadores de la pasada en curso residen en una única fila de estado, por lo que un reinicio de la aplicación continúa exactamente donde se detuvo la ejecución anterior, y una pasada completada comienza de nuevo tras `IntegrityCheck:IntervalHours`. Cada desajuste, cada archivo faltante y cada original que no se puede leer o descomprimir se registra con un nivel de error con el id de correo electrónico y el motivo.

| Configuración | Predeterminado | Significado |
| --- | --- | --- |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Activa o desactiva el barrido programado |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Con qué frecuencia se ejecuta una pasada completa |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Filas verificadas por lote; el punto de control avanza por lote |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Retraso antes de la primera pasada, para que el inicio finalice primero |

Debido a que la fila de metadatos está en la base de datos y los bytes pueden estar en el disco, una comparación de suma de comprobación es la única forma de notar que un archivo fue cambiado fuera de la aplicación.

## ⚠️ Cosas que debe saber {#things-to-know}

- **La activación no realiza un backfill.** Solo el correo archivado después del cambio obtiene un original.
- **La falta de un original se registra como un error.** Cuando la captura es rechazada (mensaje arriba `MaxMessageSizeMb`, sin captura utilizable) o la escritura en el backend configurado falla, el registro contiene un error con el id del email y el motivo. El email permanece en el Archivo sin su original; no hay backfill automático ni reintentos.
- **La página de detalles señala un original faltante.** Con `RawMessages:Enabled`, la página de detalles muestra un aviso sobre los encabezados. Consulta al backend de almacenamiento, por lo que también se señala un archivo de sistema de archivos que haya desaparecido. La lista de emails no tiene una insignia por fila; ocuparía demasiado espacio en la columna de estado.
- **La reconstrucción no es el mensaje.** Para los correos electrónicos sin un original almacenado, cada ruta de descarga devuelve un mensaje reconstruido y lo indica a través de `X-Raw-Message-Reconstructed: true`.
- **Filesystem significa dos unidades de Copia de seguridad.** La base de datos y el directorio de mensajes deben ser restaurados juntos; de lo contrario, las filas sobreviven sin su contenido.
- **`VerifyChecksumOnRead` consume CPU.** Cada descarga de un mensaje grande es descomprimida y procesada mediante hash. Déjelo activado a menos que haya medido un problema; es la única protección contra la alteración silenciosa en el disco.
- **El original almacenado no tiene Deduplicación.** Un Adjunto que aparece en muchos correos electrónicos se almacena una vez en el almacén de Adjuntos, pero una vez por cada email dentro del original.
- **Eliminar también elimina el original.** Un email eliminado por Retención o manualmente se lleva consigo su original almacenado, tanto el archivo como la fila. Nada se conserva si el Archivo ya no lo enumera.

## 🔗 Ver también {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - la migración de almacenamiento completa
- [Setup and Parameters](Setup.md) - todos los parámetros de configuración
- [REST API](API.md#download-original-message) - el endpoint `/raw`
- [MCP Server](MCP.md#get_email_raw) - la herramienta `get_email_raw`
- [Backup and Restore](BackupRestore.md) - qué realizar en la Copia de seguridad y Restauración
- [Attachment Deduplication](AttachmentDeduplication.md) - cómo se almacenan los Adjuntos mediante Deduplicación
