# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Volver al índice de la documentación](index.md)

## 📋 Descripción general {#overview}

Un offload añade correos archivados más recientes que un punto de corte en otro Buzón, y deja todo lo
más antiguo en el Archivo. Existe para migraciones donde el nuevo Buzón debe contener solo correo reciente
mientras que el historial completo permanece accesible a través de Mail Archiver.

Se diferencia de [Copy All Emails to Another Mailbox](MailboxMigration.md) en cinco aspectos:

| | Copy All Emails | Offload |
|---|---|---|
| Filtro de fecha | ninguno, todo o nada | punto de corte, con un límite superior opcional |
| Repetible | no, añade todo de nuevo | sí, omite lo que el destino ya contiene |
| Exclusiones de Carpeta | no | sí, configurable |
| Renombrado de Carpeta | no | sí, configurable |
| Vista previa | no | informe de prueba en seco (dry run) por Carpeta sin escribir |

El offload solo añade al destino. Nunca elimina del Archivo y nunca toca el Buzón de origen.

## 🔁 Repetir una ejecución es seguro {#repeating-a-run-is-safe}

Antes del primer añadido, todo el Buzón de destino se indexa y cada mensaje se comprueba contra
él. Por lo tanto, una ejecución repetida no añade nada que ya haya llegado, y lo informa como ya
presente en su lugar. Eso tiene tres consecuencias prácticas:

- Una ejecución interrumpida se recupera simplemente ejecutándola de nuevo.
- Una ejecución finalizada puede repetirse como una pasada de verificación. Un resultado correcto es que no se añada nada y
  que todo esté ya presente.
- Los mensajes eliminados en el destino vuelven en la siguiente ejecución, porque ya no están en el
  índice.

Dos criterios deciden si un mensaje ya está presente, en este orden:

1. **Message-ID**, normalizado, junto con el asunto y la fecha de envío. La fecha tiene que coincidir dentro de un día; si alguno de los lados no tiene una fecha utilizable, solo se compara el asunto. Esto hace casi todo el trabajo. Al igual que en la Sincronización, un remitente que reutiliza un `MessageId` para un asunto sin cambios más de una vez al día puede seguir siendo contado como presente, en cuyo caso el correo no se añade al Buzón de destino.
2. **Una huella digital (fingerprint)** sobre el remitente, destinatarios, asunto y hora de envío dentro de dos segundos. Solo se utiliza cuando la fila archivada o el mensaje de destino no tienen un Message-ID utilizable. Tales mensajes
   no pueden ser restaurados con su Message-ID original en absoluto, por lo que sin este segundo criterio
   se duplicarían en cada ejecución. Dos Message-IDs reales pero diferentes nunca se emparejan
   mediante la huella digital.

El trabajo informa cuántas coincidencias provinieron de la huella digital por separado, porque es el
criterio que podría fallar silenciosamente.

## ⚙️ Configuración {#configuration}

Una nueva sección `Offload`, con valores predeterminados que reproducen el comportamiento anterior:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Clave | Predeterminado | Propósito |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Cuántos trabajos de Restauración o offload pueden ejecutarse a la vez. Uno mantiene el comportamiento estrictamente serial que la cola de trabajos siempre tuvo. Como máximo, se ejecuta un trabajo por cada Buzón de destino independientemente de este valor. |
| `PrefetchMaxMessages` | `500000` | Límite superior de cuántos mensajes se indexan de un Buzón de destino. Por encima de este, la comprobación de duplicados se reduce a una sola Carpeta y registra que lo ha hecho. |
| `ExcludedSourceFolders` | vacío | Carpetas de origen que nunca se pasan por offload. Se comprueban antes del renombrado y cubren subcarpetas. |
| `FolderRenameMap` | vacío | Reescribe los segmentos iniciales de la ruta de una Carpeta de origen. |
| `MarkAsSeen` | `true` | Si el correo añadido se marca como leído. |

Ambos ajustes de Carpeta se envían vacíos a propósito. Reescribir o descartar Carpetas sin que se solicite
sorprendería a cualquiera que ya esté utilizando la ruta de Restauración, por lo que una ejecución sin configuración migra
todo, incluyendo carpetas de spam, y crea un segundo conjunto de carpetas especiales junto a las
propias del destino.

### Exclusiones y renombrado de Carpetas {#folder-exclusions-and-renaming}

Para una migración de Exchange a Dovecot, los dos ajustes suelen ser así:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Sin el mapa de renombrado, cada Buzón migrado termina con `Sent` y `Sent Items`, porque
Dovecot pre-crea sus propias carpetas de uso especial.

Vale la pena conocer cuatro cosas sobre cómo se aplican estos ajustes, porque cada una es una forma de
sorprenderse:

1. **Las exclusiones se comprueban primero**, contra el nombre de origen. Si el renombrado ocurriera primero, una
   exclusión en `Deleted Items` nunca se activaría una vez que ya se hubiera convertido en `Trash`.
2. **El renombrado reescribe el prefijo de ruta coincidente más largo**, en los límites de los segmentos. `Sent Items`
   convirtiéndose en `Sent` también convierte `Sent Items/2019` en `Sent/2019`, y deja
   `Sent Items Archive` intacta.
3. **La coincidencia no distingue entre mayúsculas y minúsculas**, y tanto `/` como `\` cuentan como separadores.
4. **Dos Carpetas de origen pueden colapsar en una de destino.** Que `Sent Items` y `Sent` se conviertan ambas en
   `Sent` está bien y no abre la Carpeta de destino dos veces.

Cambiar el mapa de renombrado entre dos ejecuciones no duplica nada, porque la comprobación de duplicados
cubre todo el Buzón de destino en lugar de una sola Carpeta resuelta.

## 🖥️ Ejecución desde la interfaz {#running-it-from-the-interface}

En la página de detalles de una Cuenta, **Offload to Another Mailbox** abre un formulario con el Buzón de destino,
la Carpeta raíz de destino, si se debe preservar la estructura de Carpetas, la ventana de fecha, un interruptor de
prueba en seco (dry run) y si se debe marcar el correo añadido como leído. Las exclusiones configuradas y el mapa de renombrado se
muestran de solo lectura, por lo que una ejecución nunca es una sorpresa.

El trabajo se pone en cola y su progreso y el informe por Carpeta aparecen en la página de estado del trabajo y bajo
**Jobs**. El informe por Carpeta nombra las Carpetas de origen, por lo que solo se muestra al usuario que inició
el trabajo y a los administradores.

El Buzón de destino puede ser una Cuenta IMAP deshabilitada, por ejemplo, para aprovisionar un destino de migración antes de que
entre en funcionamiento; la ejecución falla ruidosamente al conectar si el destino no es alcanzable. Las Cuentas de Microsoft 365
no pueden ser destinos de offload; la ruta de Restauración de Graph no cambia.

### Quién puede ejecutarlo {#who-may-run-it}

Los administradores pueden realizar offload entre cualquier par de Cuentas. Un autogestor puede realizar offload **solo entre
las Cuentas asignadas a él**, en ambos extremos: el origen, porque la página de la Cuenta ya está delimitada de esa manera, y el destino, porque la lista de destinos se reduce al mismo conjunto y la
solicitud se comprueba contra él de nuevo cuando se inicia el trabajo. Un autogestor con una única
Cuenta asignada, por lo tanto, no tiene un destino elegible y se le informa de ello.

La delimitación proviene de `IAccountAccessResolver`, el mismo resolvedor que la API REST y el servidor MCP
utilizan, por lo que hay una única definición de quién puede usar qué Buzón. La decisión en sí reside en
`OffloadTargetEligibility`, que tanto la lista de destinos como la comprobación de la solicitud llaman, por lo que lo que
el formulario ofrece y lo que el servidor acepta no pueden divergir.

## ⌨️ Ejecución desde la línea de comandos {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argumento | Significado |
|---|---|
| `--source-account-id` | Cuenta de la que se lee el correo archivado. Requerido. |
| `--target-account-id` | Cuenta IMAP a la que se añade. Requerido, y debe ser distinta a la de origen. |
| `--since` | Límite inferior inclusivo de la fecha de envío, `YYYY-MM-DD`. Requerido. |
| `--until` | Límite superior inclusivo opcional. |
| `--target-folder` | Carpeta raíz en el Buzón de destino. Por defecto es `INBOX`. |
| `--preserve-folders` | Recrear la estructura de Carpetas de origen debajo de la raíz. |
| `--dry-run` | Informar de lo que sucedería, sin añadir nada. |
| `--no-mark-seen` | Añadir sin la bandera Seen. |

Códigos de salida:

| Código | Significado |
|---|---|
| `0` | Todo se ha añadido o ya estaba presente. |
| `1` | Al menos un mensaje falló, o la ejecución misma falló. |
| `2` | La invocación fue incorrecta: argumentos erróneos o faltantes, cuenta desconocida, el destino no es IMAP, el origen es igual al destino. |

Una invocación maneja un Buzón, lo que permite que una flota de Buzones sea programable desde un CSV de
origen, destino y punto de corte.

> **Ejecutar varios a la vez.** La regla de un trabajo por destino solo existe dentro de un único proceso,
> por lo que dos invocaciones concurrentes de la línea de comandos contra el *mismo* Buzón de destino podrían cada una
> tomar su índice de duplicados antes de que la otra comience a escribir, y luego ambas podrían añadir el mismo
> correo. Particione el trabajo para que cada invocación concurrente tenga un destino diferente, lo cual es
> el caso normal cuando cada fila de un CSV es un Buzón diferente.

## 🗓️ Cómo se interpreta el punto de corte {#how-the-cutoff-is-interpreted}

- El filtro se aplica a **la fecha de envío**, no a cuándo se archivó un mensaje. La marca de tiempo de archivado
  es la hora de la ejecución de archivado y no tiene significado para un punto de corte.
- Una ventana relativa como "los últimos doce meses" se **resuelve a una fecha fija cuando se crea el trabajo**. Un trabajo puede ejecutarse durante mucho tiempo y repetirse después, y tiene que seleccionar
  el mismo correo cada vez; una ventana relativa almacenada se desfasaría.
- Los puntos de corte se interpretan en la **zona horaria de visualización configurada**, la misma que muestra la pantalla de búsqueda, y el límite inferior es inclusivo desde las 00:00 de ese día. Un límite superior incluye el
  día completo. Las ventanas relativas ("los últimos N meses") también se resuelven en esa zona horaria de visualización, coincidiendo con cómo se almacena `SentDate`.

### Limitación conocida {#known-limitation}

- Cuando el índice de duplicados alcanza `Offload:PrefetchMaxMessages`, el alcance se reduce y se registra
  en lugar de reintentar contra una sola Carpeta. El fallback `restrictToFolder` que ofrece el constructor de índices
  no se utiliza actualmente por la ruta de offload; aumentar el límite es la solución soportada.

## 📋 Una migración, de principio a fin {#a-migration-end-to-end}

1. Cree los Buzones de destino. Para muchos a la vez, consulte la importación masiva de CSV en
   [Account Import](Account-Import.md).
2. Configure `Offload:ExcludedSourceFolders` y `Offload:FolderRenameMap`. Ambos están vacíos por
   defecto, por lo que omitir esto migra las carpetas de spam y crea carpetas especiales duplicadas.
3. Confirme que cada Buzón de origen esté totalmente archivado antes de pasar por offload.
4. **Realice una prueba en seco de todo.** Compruebe los recuentos y los nombres de las Carpetas de destino resueltos antes de escribir nada.
5. Ejecución real. Comience con `MaxConcurrentJobs` en 2 y auméntelo solo después de observar cómo responde el servidor
   de destino; Dovecot limita las conexiones concurrentes por usuario y por IP.
6. Repita la ejecución para verificar. No espere que se añada nada y que todo esté ya presente.
7. Deshabilite las Cuentas de origen.

El rendimiento está limitado por `BatchOperation:PauseBetweenEmailsMs`, que es de 50 ms por defecto y, por tanto,
permite como máximo veinte añadidos por segundo antes de que se cuente la latencia del servidor.

## 🔍 Qué significan los contadores {#what-the-counters-mean}

| Contador | Significado |
|---|---|
| Appended | Escrito en el destino. En una prueba en seco, lo que se habría escrito. |
| Already present | El destino ya lo contenía, por cualquiera de los dos criterios. |
| of those by fingerprint | Cuántos fueron reconocidos por el segundo criterio en lugar de por Message-ID. |
| Excluded folder | Omitido porque la Carpeta de origen está excluida. |
| Failed | No se pudo añadir. |

Se informa de una advertencia si el índice de duplicados no cubrió todo el Buzón de destino, lo cual
sucede por encima de `PrefetchMaxMessages` o cuando no se pudo leer una Carpeta. En ese estado, una ejecución
repetida puede añadir correo que ya está presente en las partes que no se indexaron.

## ⚠️ Notas y límites {#notes-and-limits}

- El correo Restaurado ahora lleva su **hora de entrega original** como la fecha interna de IMAP, tomada de
  la cadena `Received` del mensaje y recurriendo a la fecha de envío. Anteriormente llevaba la
  hora de la ejecución de archivado, lo que rompía el ordenamiento del lado del servidor por llegada y cualquier regla basada en la antigüedad en
  el destino.
- Debido a que una ejecución repetida omite lo que ya está presente, una fecha interna incorrecta no puede corregirse
  volviendo a ejecutar: los mensajes se reconocen y se omiten. Asegúrese de que esto sea correcto antes de una ejecución de producción, o elimine los mensajes afectados en el destino y ejecute de nuevo.
- Microsoft 365 no es compatible como destino de offload.
- La detección de duplicados solo puede reconocer lo que puede ver en el Buzón de destino. El correo que llegó
  al destino por otra ruta solo se captura en la medida en que los dos criterios coincidan con él.
