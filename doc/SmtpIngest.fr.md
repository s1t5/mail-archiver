# 📬 SMTP Ingest {#smtp-ingest}

[← Retour à l'index de la documentation](index.md)

## 📋 Aperçu {#overview}

L'ingestion SMTP permet à un serveur de messagerie en amont (Postfix, Mailcow, Exchange, ...) de **pousser** le courrier vers Mail Archiver via SMTP au lieu que Mail Archiver ne vienne interroger les Boîtes aux lettres via IMAP. Il s'agit d'un écouteur SMTP intégré qui accepte les messages, fait correspondre les destinataires de l'enveloppe aux comptes d'archivage et archive le message via le même chemin que la Synchronisation IMAP et Microsoft Graph.

L'écouteur **n'envoie jamais de courrier**. Il n'a pas de file d'attente sortante ni de relais. Les messages sans compte correspondant et les messages qui ne peuvent pas être analysés sont acceptés avec `250` et rejetés, de sorte qu'une copie BCC ne puisse jamais être renvoyée à l'expéditeur d'origine ou créer une boucle de messagerie. Seul un échec temporaire de la base de données est répondu par `451`, ce qui oblige le serveur en amont à réessayer plus tard.

L'ingestion SMTP est **désactivée par défaut**.

## ⚙️ Configuration {#configuration}

Ajoutez la section à `appsettings.json` ou définissez les variables d'environnement dans votre fichier compose. Les points de terminaison sont une liste ; répétez les clés `Endpoints__N__...` pour avoir plus d'un socket d'écoute.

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
| `SmtpIngest__Enabled` | `false` | Active l'écouteur. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interface à lier. Utilisez `0.0.0.0` lorsque le MTA s'exécute dans un autre conteneur. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Port d'écoute. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` avec un certificat offre **STARTTLS** ; `true` attend du TLS dès le premier octet (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | Chemin vers un certificat PFX/PKCS#12. Sans cela, le port est en texte clair. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | Mot de passe du fichier PFX. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Plus grand message accepté. Les messages plus volumineux sont rejetés pendant la transaction SMTP. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Nom du Dossier stocké sur l'e-mail archivé. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true` : accepter et abandonner un destinataire non mappé avec `250`. `false` : le rejeter au niveau RCPT avec `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Nécessite AUTH avec les identifiants ci-dessous. **Nécessite un certificat sur chaque point de terminaison**, voir [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | Identifiant unique accepté lorsque l'authentification est requise. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Âge auquel les lignes du journal de livraison sont supprimées par la maintenance quotidienne de la base de données. `0` les conserve indéfiniment. |

Pour TLS, montez le certificat dans le conteneur et pointez `CertificatePath` vers celui-ci, par exemple `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
Le certificat est chargé une seule fois au démarrage de l'écouteur.

## 🧭 Page Admin {#admin-page}

Les administrateurs accèdent à la page via le bouton **SMTP Ingest** sur la page des comptes
(`/SmtpIngest`). Elle
affiche :

- **Status** : si le listener est en cours d'exécution, les endpoints configurés et les
  compteurs pour les livraisons acceptées, stockées, en double, non mappées et échouées, ainsi que
  l'heure de la dernière réception et la dernière erreur du listener.
- **Recipient mappings** : les règles décrites ci-dessous. Ajoutez, modifiez, désactivez ou supprimez-les
  ici.
- **Recent deliveries** : les 100 dernières transactions avec l'expéditeur de l'enveloppe,
  les destinataires, le résultat, le compte cible et le détail de l'erreur.

La page est en lecture seule concernant le listener lui-même ; l'activer ou le désactiver
nécessite un changement de configuration et un redémarrage.

## 🗺️ Recipient Mappings {#recipient-mappings}

Une règle de mapping associe un destinataire d'enveloppe à un ou plusieurs comptes d'Archive.
Les motifs sont insensibles à la casse et sont stockés de manière normalisée en minuscules.

| Kind | Pattern | What it does |
|------|---------|--------------|
| **Deliver to account** | exact address (`alice@example.org`) or `@domain` | Archives into the selected existing account. A `@domain` rule sends every address of that domain to the same account. |
| **Auto-provision account** | `@domain` only | For each recipient address, reuses the account with that email address or creates one (`Provider = IMPORT`) and optionally grants a user access to it. Only the envelope recipient triggers the creation; see resolution step 5 for header candidates. |
| **Route by headers** | exact address | Uses the message headers (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) as candidates, resolves each candidate again and archives one copy per resulting account. An optional fallback account receives the message when no candidate resolves. |

Ordre de résolution par destinataire :

1. Une règle d'adresse exacte l'emporte sur une règle `@domain`.
2. Les règles désactivées sont ignorées.
3. L'auto-provisionnement vérifie d'abord `lower("EmailAddress")` à travers tous les fournisseurs. Un
   Compte existant (par exemple un Compte IMAP de la même adresse) est réutilisé,
   jamais dupliqué. La recherche et l'insertion sont sérialisées avec un verrou
   advisory PostgreSQL, de sorte que deux livraisons simultanées vers une nouvelle adresse créent un seul
   Compte.
4. Plusieurs destinataires d'enveloppe qui se résolvent vers le même Compte sont dédupliqués ;
   le message est archivé une seule fois dans ce Compte.
5. L'auto-provisionnement ne crée des comptes que pour les destinataires d'enveloppe. Un candidat extrait
   des en-têtes de message par une règle **Route by headers** est fourni par l'expéditeur, donc une
   règle **Auto-provision account** livre vers le Compte correspondant lorsqu'il existe déjà
   et ne crée jamais de Compte pour une adresse présente dans un en-tête.

Les comptes auto-provisionnés n'ont pas d'identifiants IMAP, sont marqués **Import Only** et
sont ignorés par le planificateur et les actions de Synchronisation manuelles. Leur `LastSync` reste à
l'époque Unix. Si une règle possède un **Owner**, l'utilisateur est lié au Compte via
`UserMailAccount` ; sans propriétaire, seuls les administrateurs peuvent voir le nouveau Compte jusqu'à ce qu'il
soit assigné dans la gestion des utilisateurs.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow ne possède pas de fonction d'envoi d'Archive intégrée, donc la journalisation est construite à partir de deux de ses propres fonctionnalités : une **BCC map** copie chaque message vers une adresse de journal dédiée, et une **transport map** achemine cette adresse vers l'écouteur. Le domaine de journal n'a pas besoin d'une Boîte aux lettres ; il sert uniquement de cible de transfert. La procédure ci-dessous correspond à une configuration de test vérifiée : mailcow sur une IP brute sans DNS et sans TLS, domaine de journal `archive.mailcow.local`.

### Target scenario {#target-scenario}

Chaque message de l'instance mailcow, entrant et sortant, finit dans son propre Compte d'Archive dédié dans Mail Archiver, sans interruption :

- Chaque Boîte aux lettres d'un domaine journalisé reçoit ses propres règles BCC (une entrante, une sortante) vers `localpart@archive.mailcow.local`.
- La règle Auto-provision sur le domaine de journal transforme chaque adresse de journal distincte en son propre compte d'Archive (`Provider = IMPORT`), de sorte que l'Archive reflète la liste des Boîtes aux lettres de manière un pour un.
- Les copies sont aveugles et l'écouteur n'envoie jamais de courrier, donc aucune copie ne fait de rejet (bounce) et aucune boucle de courrier ne démarre ; un archiver injoignable signifie une tentative de réessai de la file d'attente, pas une perte.
- Un message qui atteint plusieurs comptes est stocké une fois par compte, et les doublons par compte sont reconnus par le Message-ID.

### Prerequisites {#prerequisites}

- Mailcow en cours d'exécution.
  `MAILCOW_HOSTNAME` doit être un FQDN non numérique même si aucun enregistrement DNS n'existe : postfix rejette un `myhostname` numérique et ne démarre pas.
- Mail Archiver avec `SmtpIngest__Enabled: "true"`, l'écouteur lié à `0.0.0.0` et le port publié (par exemple `2525:2525`). Le prochain saut (next hop) doit être joignable depuis le conteneur postfix : `127.0.0.1` à l'intérieur du conteneur est le conteneur lui-même, utilisez donc l'IP de l'hôte.

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, une entrée par installation mailcow :

- Destination: `archive.mailcow.local` (un domaine fictif de votre choix, non utilisé par une Boîte aux lettres)
- Next Hop: `[mail-archiver-host]:2525` (hôte et port de l'écouteur, hôte entre crochets)

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Par domaine que vous souhaitez journaliser, au maximum une règle entrante et une règle sortante :

- Local Destination: le domaine dans mailcow, ex. `your-domain.com`
- BCC Type: Recipient-dependent (courrier entrant)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Seconde règle avec BCC Type Sender-dependent pour le courrier sortant

Une seule règle entrante et une seule règle sortante existent par domaine ; ajustez les règles existantes au lieu d'en ajouter une seconde. Les copies sont aveugles, les destinataires originaux ne les voient pas.

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

Une seule adresse de journal place tous les courriers de journal dans un seul compte. Pour journaliser chaque Boîte aux lettres dans son propre compte, donnez à chaque Boîte aux lettres sa propre règle BCC avec Local Destination définie sur l'adresse de la Boîte aux lettres et BCC Destination définie sur `localpart@archive.mailcow.local`. Une règle avec une adresse spécifique comme Local Destination n'est acceptée que si cette adresse existe en tant que Boîte aux lettres ou alias dans mailcow. La règle de domaine de l'étape 4 reste en place.

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

Sur la page SMTP Ingest (liée depuis la page des comptes) créez une règle pour `@archive.mailcow.local` de type **Auto-provision account**. Chaque adresse de journal distincte provisionne alors son propre compte (`Provider = IMPORT`).

### 5. Verify {#5-verify}

Envoyez un courrier à une adresse du domaine et un depuis celui-ci, puis vérifiez le journal de livraison sur la page SMTP Ingest et la page des comptes pour les comptes auto-provisionnés. Depuis l'intérieur de la pile mailcow :

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Les compteurs sur la page SMTP Ingest sont en mémoire et sont réinitialisés lors d'un redémarrage ; le journal de livraison lui-même est stocké dans la base de données et survit au redémarrage.

### Notes {#notes}

- Si l'archiver est injoignable, Postfix conserve la copie BCC dans la file d'attente et réessaie ; la livraison normale n'est pas bloquée.
- L'écouteur répond `250` pour les copies non mappées ou impossibles à analyser, donc une copie de journal ne peut pas être renvoyée au destinataire original.
- Pour le chiffrement, utilisez un point de terminaison STARTTLS avec un certificat et définissez `smtp_tls_security_level = encrypt` pour le prochain saut, ou gardez le port derrière un pare-feu. Un point de terminaison TLS implicite nécessite le mode wrapper et n'est pas couvert par une simple entrée de transport.

## 📦 Ce qui est stocké {#what-gets-stored}

- Chaque Compte cible reçoit sa propre ligne `ArchivedEmail` avec le même
  Message-ID, le Dossier par défaut configuré et la gestion normale des doublons.
  Un message qui atteint deux comptes est stocké deux fois, une fois par compte.
- La détection des doublons se fait par compte. Si un compte est également synchronisé via IMAP et
  que la copie de l'Archive existe déjà, la prochaine Synchronisation IMAP reconnaît le Message-ID
  et ignore le message.
- Lorsque l'**Original Message Storage** est activé, les octets SMTP `DATA` exacts sont
  stockés avec la source `smtp`, de sorte que `X-Raw-Message-Source: smtp` les identifie.
  Les Pièces jointes participent à la Déduplication normale des Pièces jointes.
- Le journal de livraison enregistre une ligne par Compte cible, plus des lignes pour les messages
  non mappés et en échec. Un e-mail stocké dont l'original n'a pas pu être écrit est enregistré
  comme **Stored** avec un texte de détail. Les lignes plus anciennes que `DeliveryLogRetentionDays` sont supprimées par
  la maintenance de la base de données.

## 🔒 Notes de sécurité {#security-notes}

- Liez le listener à `127.0.0.1` ou à une interface interne. Le listener n'expose pas de liste blanche d'IP distantes, le réseau environnant constitue donc le contrôle d'accès.
- Ajoutez un pare-feu devant l'application comme seconde couche : restreignez le port d'écoute à l'adresse ou au réseau de l'MTA via un pare-feu d'hôte, une politique de réseau de conteneur ou une règle de pare-feu sur le chemin, afin qu'aucun autre hôte ne puisse l'atteindre.
- Utilisez un certificat (STARTTLS ou TLS implicite) et activez `RequireAuthentication` lorsque l'MTA se connecte via un réseau non fiable. L'authentification ne fonctionne que via TLS, voir [Authentication needs TLS](#authentication-needs-tls).
- Le listener n'accepte que le courrier. Il n'ouvre jamais de connexions sortantes et n'envoie jamais de notifications, de bounces ou de rapports d'état de livraison.

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` ne fonctionne que sur un endpoint avec un certificat (`CertificatePath`). La bibliothèque SMTP propose `AUTH` uniquement sur les sessions TLS, jamais sur une connexion en texte clair. Si vous configurez `RequireAuthentication` sans certificat, aucun client ne pourra s'authentifier, pourtant chaque `MAIL FROM` sera toujours rejeté avec `530 authentication required`.
Un `530` est une erreur permanente, l'MTA en amont rejette donc la copie du journal vers son expéditeur.
L'application n'affiche pas d'avertissement concernant cette combinaison au démarrage.

Pour utiliser l'authentification :

- Configurez `SmtpIngest__Endpoints__N__CertificatePath` (et `CertificatePassword`) pour **chaque** endpoint. `RequireAuthentication` s'applique à tous les endpoints, y compris ceux sans certificat.
- Configurez `SmtpIngest__ImplicitTls` sur `true` pour le TLS implicite, ou laissez l'MTA utiliser STARTTLS sur l'endpoint.
- Configurez l'MTA pour utiliser STARTTLS ou le TLS implicite pour ce prochain saut. Une connexion qui reste en texte clair ne peut pas s'authentifier et est rejetée.

## 🛠️ Dépannage {#troubleshooting}

- La carte de statut affiche **Not listening** et la dernière erreur lorsque le port est
  déjà utilisé ou que le certificat ne peut pas être chargé. L'écouteur réessaie toutes
  les 30 secondes ; corrigez la configuration et redémarrez ou attendez la prochaine tentative.
- Un message avec le résultat **Unmapped** a atteint l'écouteur mais aucune règle n'a correspondu.
  Ajoutez un mappage ou désactivez `AcceptUnknownRecipients` pour rejeter les destinataires inconnus
  au moment du RCPT.
- Le MTA rapporte `530 authentication required` pour chaque message bien que ses
  identifiants soient corrects : le point de terminaison n'a pas de certificat, donc `AUTH` n'est jamais proposé.
  Consultez [Authentication needs TLS](#authentication-needs-tls).
- Une ligne **Stored** avec le détail *Archived, but the original message could not be
  stored* correspond à un nouvel e-mail dont l'original n'a pas pu être écrit, par exemple parce que le
  disque est plein. L'e-mail lui-même est archivé.
- Une ligne **Failed** contient le message d'exception dans la colonne de détail. Une
  défaillance temporaire de la base de données renvoie `451` au MTA, qui conserve le message dans
  sa file d'attente et réessaie.
