# 📬 SMTP Ingest {#smtp-ingest}

[← Volver al índice de documentación](index.md)

## 📋 Descripción general {#overview}

La ingesta SMTP permite que un servidor de correo ascendente (Postfix, Mailcow, Exchange, ...) **envíe**
correo a Mail Archiver a través de SMTP en lugar de que Mail Archiver consulte los Buzones mediante
IMAP. Es un escuchador SMTP integrado que acepta mensajes, mapea los destinatarios del sobre
a las Cuentas de archivo y archiva el mensaje a través de la misma ruta que utilizan la
Sincronización de IMAP y Microsoft Graph.

El escuchador **nunca envía correo**. No tiene cola de salida ni relay. Los mensajes
sin una Cuenta coincidente y los mensajes que no se pueden analizar se aceptan con
`250` y se descartan, de modo que una copia en BCC nunca puede rebotar al remitente original o
iniciar un bucle de correo. Solo un fallo temporal de la base de datos se responde con `451`, lo
que hace que el servidor ascendente reintente más tarde.

La ingesta SMTP está **desactivada por defecto**.

## ⚙️ Configuración {#configuration}

Añada la sección a `appsettings.json` o establezca las variables de entorno en su archivo compose. Los endpoints son una lista; repita las claves `Endpoints__N__...` para tener más de un socket de escucha.

```yaml
services:
  mailarchiver:
    environment:
      SmtpIngest__Enabled: "true"
      SmtpIngest__Endpoints__0__Address: "0.0.0.0"
      SmtpIngest__Endpoints__0__Port: "2525"
    ports:
      - "2525:2525"
```

| Setting | Default | Meaning |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Activa el listener. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interfaz a vincular. Use `0.0.0.0` cuando el MTA se ejecute en otro contenedor. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Puerto de escucha. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` con un certificado ofrece **STARTTLS**; `true` espera TLS desde el primer byte (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | Ruta a un certificado PFX/PKCS#12. Sin él, el puerto es texto plano. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | Contraseña del archivo PFX. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Mensaje más grande aceptado. Los mensajes más grandes son rechazados durante la transacción SMTP. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Nombre de la Carpeta almacenada en el correo archivado. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: aceptar y descartar un destinatario no mapeado con `250`. `false`: rechazarlo en RCPT con `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Requiere AUTH con las credenciales a continuación. **Necesita un certificado en cada endpoint**, consulte [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | Credencial única aceptada cuando se requiere autenticación. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Edad a la cual las filas en el registro de entrega son eliminadas por el mantenimiento diario de la base de datos. `0` las mantiene para siempre. |

Para TLS, monte el certificado en el contenedor y apunte `CertificatePath` hacia él, por ejemplo `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
El certificado se carga una vez cuando el listener se inicia.

## 🧭 Página de administración {#admin-page}

Los administradores acceden a la página a través del botón **SMTP Ingest** en la página de cuentas
(`/SmtpIngest`). Esta
muestra:

- **Status**: si el listener se está ejecutando, los endpoints configurados y
  los contadores de entregas aceptadas, almacenadas, duplicadas, no mapeadas y fallidas, además
  de la última hora de recepción y el último error del listener.
- **Recipient mappings**: las reglas descritas a continuación. Añádalas, edítelas, desactívelas o
  elimínelas aquí.
- **Recent deliveries**: las últimas 100 transacciones con el remitente del sobre,
  destinatarios, resultado, cuenta de destino y detalle del error.

La página es de solo lectura con respecto al listener en sí; habilitarlo o deshabilitarlo
requiere un cambio de configuración y un reinicio.

## 🗺️ Mapeos de destinatarios {#recipient-mappings}

Una regla de mapeo vincula un destinatario del sobre con una o más cuentas de Archivo.
Los patrones no distinguen entre mayúsculas y minúsculas y se almacenan normalizados en minúsculas.

| Tipo | Patrón | Qué hace |
|------|---------|--------------|
| **Deliver to account** | dirección exacta (`alice@example.org`) o `@domain` | Archiva en la Cuenta existente seleccionada. Una regla de `@domain` envía cada dirección de ese dominio a la misma Cuenta. |
| **Auto-provision account** | solo `@domain` | Para cada dirección de destinatario, reutiliza la Cuenta con esa dirección de correo electrónico o crea una (`Provider = IMPORT`) y opcionalmente otorga acceso a un usuario. Solo el destinatario del sobre activa la creación; consulte el paso de resolución 5 para los candidatos de encabezado. |
| **Route by headers** | dirección exacta | Utiliza los encabezados del mensaje (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) como candidatos, resuelve cada candidato nuevamente y archiva una copia por cada Cuenta resultante. Una Cuenta de respaldo opcional recibe el mensaje cuando ningún candidato se resuelve. |

Orden de resolución por destinatario:

1. Una regla de dirección exacta prevalece sobre una regla `@domain`.
2. Las reglas deshabilitadas se ignoran.
3. El aprovisionamiento automático comprueba `lower("EmailAddress")` en todos los proveedores primero. Se reutiliza una Cuenta existente (por ejemplo, una Cuenta IMAP de la misma dirección), nunca se duplica. La búsqueda y la inserción se serializan con un bloqueo de asesoría de PostgreSQL, por lo que dos entregas simultáneas a una nueva dirección crean una sola Cuenta.
4. Los múltiples destinatarios del sobre que se resuelven en la misma Cuenta se someten a Deduplicación; el mensaje se archiva una vez en esa Cuenta.
5. El aprovisionamiento automático solo crea Cuentas para los destinatarios del sobre. Un candidato tomado de los encabezados del mensaje por una regla de **Route by headers** es proporcionado por el remitente, por lo que una regla de **Auto-provision account** entrega a la Cuenta correspondiente cuando ya existe y nunca crea una para una dirección de encabezado.


Las Cuentas aprovisionadas automáticamente no tienen credenciales IMAP, están marcadas como **Import Only** y son omitidas por el programador y las acciones de Sincronización manual. Su `LastSync` permanece en la época Unix. Si una regla tiene un **Owner**, el usuario se vincula a la Cuenta a través de `UserMailAccount`; sin un propietario, solo los administradores pueden ver la nueva Cuenta hasta que se asigne en la gestión de usuarios.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow no tiene una función de envío de Archivo integrada, por lo que el journaling se construye a partir de dos de sus propias características: un **BCC map** copia cada mensaje a una dirección de journal dedicada, y un **transport map** enruta esa dirección al listener. El dominio de journal no necesita un Buzón; solo sirve como objetivo de reenvío. El siguiente tutorial coincide con una configuración de prueba verificada: mailcow en una IP sin DNS y sin TLS, dominio de journal `archive.mailcow.local`.

### Target scenario {#target-scenario}

Cada mensaje de la instancia de mailcow, entrante y saliente, termina en su propia Cuenta de Archivo dedicada en Mail Archiver, sin lagunas:

- Cada Buzón de un dominio con journal obtiene sus propias reglas de BCC (una entrante, una saliente) hacia `localpart@archive.mailcow.local`.
- La regla Auto-provision en el dominio de journal convierte cada dirección de journal distinta en su propia Cuenta de Archivo (`Provider = IMPORT`), de modo que el Archivo refleja la lista de Buzones uno a uno.
- Las copias son ciegas y el listener nunca envía correo, por lo que ninguna copia rebota y no se inicia ningún bucle de correo; un archiver inalcanzable significa un reintento de cola, no una pérdida.
- Un mensaje que llega a varias cuentas se almacena una vez por cuenta, y los duplicados por cuenta se reconocen mediante Message-ID.

### Prerequisites {#prerequisites}

- Mailcow en ejecución.
  `MAILCOW_HOSTNAME` debe ser un FQDN no numérico incluso cuando no existe un registro DNS: postfix rechaza un `myhostname` numérico y no se inicia.
- Mail Archiver con `SmtpIngest__Enabled: "true"`, listener vinculado a
  `0.0.0.0` y el puerto publicado (por ejemplo `2525:2525`). El siguiente salto
  debe ser alcanzable desde el contenedor postfix: `127.0.0.1` dentro del
  contenedor es el propio contenedor, así que use la IP del host.

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, una entrada por
instalación de mailcow:

- Destination: `archive.mailcow.local` (un dominio ficticio de su elección, no utilizado por ningún Buzón)
- Next Hop: `[mail-archiver-host]:2525` (host y puerto del listener, host entre corchetes)

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Por cada dominio que
desee registrar, como máximo una regla entrante y una saliente:

- Local Destination: el dominio en mailcow, ej. `your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Segunda regla con BCC Type Sender-dependent para correo saliente

Solo existe una regla entrante y una saliente por dominio; ajuste las reglas
existentes en lugar de añadir una segunda. Las copias son ciegas, los destinatarios
originales no las ven.

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

Una única dirección de journal pone todo el correo de journal en una sola cuenta. Para registrar
cada Buzón en su propia cuenta, asigne a cada Buzón su propia regla de BCC con
Local Destination configurado como la dirección del Buzón y BCC Destination configurado como
`localpart@archive.mailcow.local`. Una regla con una dirección específica como Local
Destination solo se acepta cuando esa dirección existe como un Buzón o alias en
mailcow. La regla de dominio del paso 4 permanece en su lugar.

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

En la página SMTP Ingest (enlazada desde la página de cuentas) cree una regla para
`@archive.mailcow.local` con kind **Auto-provision account**. Cada dirección de
journal distinta provisionará su propia cuenta (`Provider = IMPORT`).

### 5. Verify {#5-verify}

Envíe un correo a una dirección del dominio y uno desde él, luego compruebe el
registro de entrega en la página SMTP Ingest y la página de cuentas para las
cuentas auto-provisionadas. Desde dentro del stack de mailcow:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Los contadores en la página SMTP Ingest están en memoria y se reinician con un reinicio;
el registro de entrega en sí se almacena en la base de datos y sobrevive al mismo.

### Notes {#notes}

- Si el archiver es inalcanzable, Postfix mantiene la copia de BCC en la cola y
  reintenta; la entrega normal no se bloquea.
- El listener responde `250` para copias no mapeadas o no analizables, por lo que una copia de journal
  no puede rebotar al remitente original.
- Para cifrado, use un endpoint STARTTLS con un certificado y establezca
  `smtp_tls_security_level = encrypt` para el siguiente salto, o mantenga el puerto
  detrás de un firewall. Un endpoint TLS implícito necesita el modo wrapper y no está
  cubierto por una entrada de transporte simple.

## 📦 Qué se almacena {#what-gets-stored}

- Cada Cuenta de destino recibe su propia fila `ArchivedEmail` con el mismo
  Message-ID, la Carpeta predeterminada configurada y el manejo normal de duplicados.
  Un mensaje que llega a dos cuentas se almacena dos veces, una por cada Cuenta.
- La detección de duplicados es por Cuenta. Si una Cuenta también se sincroniza vía IMAP y
  la copia de Archivo ya existe, la siguiente Sincronización IMAP reconoce el Message-ID
  y omite el mensaje.
- Cuando **Original Message Storage** está habilitado, los bytes exactos de SMTP `DATA` se
  almacenan con la fuente `smtp`, de modo que `X-Raw-Message-Source: smtp` los identifica.
  Los Adjuntos participan en la Deduplicación normal de Adjuntos.
- El registro de entrega registra una fila por cada Cuenta de destino, además de filas para mensajes
  no mapeados y fallidos. Un correo electrónico almacenado cuyo original no pudo ser escrito se registra
  como **Stored** con un texto de detalle. Las filas más antiguas que `DeliveryLogRetentionDays` son eliminadas por
  el mantenimiento de la base de datos.

## 🔒 Notas de seguridad {#security-notes}

- Vincule el listener a `127.0.0.1` o a una interfaz interna. El listener no
  expone una lista de permitidos de IP remota, por lo que la red que lo rodea es el control de acceso.
- Añada un firewall delante de la aplicación como segunda capa: restrinja el
  puerto de escucha a la dirección o red del MTA con un firewall de host, una política de red de contenedor
  o una regla de firewall en la ruta, para que ningún otro host pueda alcanzarlo.
- Utilice un certificado (STARTTLS o TLS implícito) y habilite
  `RequireAuthentication` cuando el MTA se conecte a través de una red no confiable.
  La autenticación solo funciona sobre TLS, consulte [Authentication needs TLS](#authentication-needs-tls).
- El listener solo acepta correo. Nunca abre conexiones salientes y nunca
  envía notificaciones, rebotes o informes de estado de entrega.

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` solo funciona en un endpoint con un certificado
(`CertificatePath`). La biblioteca SMTP ofrece `AUTH` solo en sesiones TLS, nunca en una
conexión de texto plano. Si establece `RequireAuthentication` sin un certificado, ningún cliente podrá
autenticarse, pero cada `MAIL FROM` seguirá siendo rechazado con `530 authentication required`.
Un `530` es un error permanente, por lo que el MTA de origen rebota la copia del journal a su remitente.
La aplicación no advierte sobre esta combinación al iniciar.

Para usar la autenticación:

- Establezca `SmtpIngest__Endpoints__N__CertificatePath` (y `CertificatePassword`) para **cada**
  endpoint. `RequireAuthentication` se aplica a todos los endpoints, incluidos aquellos sin
  un certificado.
- Establezca `SmtpIngest__ImplicitTls` en `true` para TLS implícito, o permita que el MTA use STARTTLS
  en el endpoint.
- Configure el MTA para usar STARTTLS o TLS implícito para este siguiente salto. Una conexión que
  permanezca en texto plano no puede autenticarse y es rechazada.

## 🛠️ Resolución de problemas {#troubleshooting}

- La tarjeta de estado muestra **Not listening** y el último error cuando el puerto ya está en uso o el certificado no se puede cargar. El listener reintenta cada 30 segundos; corrija la configuración y reinicie o espere al siguiente intento.
- Un mensaje con el resultado **Unmapped** llegó al listener pero ninguna regla coincidió. Añada un mapeo o desactive `AcceptUnknownRecipients` para rechazar destinatarios desconocidos en el momento RCPT.
- El MTA informa `530 authentication required` para cada mensaje aunque sus credenciales sean correctas: el endpoint no tiene certificado, por lo que nunca se ofrece `AUTH`. Consulte [Authentication needs TLS](#authentication-needs-tls).
- Una fila **Stored** con el detalle *Archived, but the original message could not be stored* es un correo electrónico nuevo cuyo original no pudo escribirse, por ejemplo, porque el disco está lleno. El correo electrónico en sí queda archivado.
- Una fila **Failed** contiene el mensaje de la excepción en la columna de detalle. Un fallo temporal de la base de datos devuelve `451` al MTA, el cual mantiene el mensaje en su cola y reintenta.
