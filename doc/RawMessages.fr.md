# 📧 Stockage du message d'origine {#original-message-storage}

[← Retour à l'index de la documentation](index.md)

## 📋 Aperçu {#overview}

Par défaut, l'Archive conserve les **parties analysées** d'un e-mail : en-têtes, corps de texte et HTML, pièces jointes. Un `.eml` exporté est reconstruit à partir de ces champs.

Cela est suffisant pour lire un e-mail, mais ce n'est pas le message **tel que reçu**. Les encodages de transfert, les délimitations MIME et le pliage d'en-têtes diffèrent de l'original, de sorte qu'un message reconstruit ne vérifie plus sa signature DKIM et les scanners de spam le notent différemment.

Lorsque le stockage du message d'origine est activé, l'Archive conserve le message complet tel qu'il est arrivé, aux côtés des champs analysés. L'original stocké est ce que l'Archive peut prouver avoir été livré.

| | Champs analysés uniquement | Avec l'original stocké |
| --- | --- | --- |
| En-têtes, corps, pièces jointes | ✅ | ✅ |
| Message octet par octet exact | ❌ | ✅ |
| Vérification de la signature DKIM | ❌ | ✅ |
| Utilisation forensique (tribunal, audit) | limitée | ✅ |

## 🎯 Où l'original est servi {#where-the-original-is-served}

Une fois stocké, l'original est renvoyé partout où un message complet est attendu :

| Emplacement | Ce qui se passe |
| --- | --- |
| Bouton **Export EML** sur la page de détails de l'e-mail | Sert l'original stocké lorsqu'il existe, sinon utilise la reconstruction pour les e-mails archivés sans original. |
| **Restore to a mailbox** | Ajoute l'original stocké lorsqu'il existe, sinon utilise la reconstruction pour les e-mails archivés sans original. |
| `GET /api/v1/emails/{id}/raw` | Téléchargement via l'API REST, voir le [guide de l'API REST](API.md#download-original-message). |
| `get_email_raw` | Outil MCP, voir le [guide MCP](MCP.md#get_email_raw). |

La réponse vous indique quelle forme vous avez reçue, de sorte qu'un appelant peut distinguer un véritable original d'une reconstruction sans inspecter les octets :

| Signal | Signification |
| --- | --- |
| `X-Raw-Message-Source: imap` | Copie exacte du serveur IMAP (`BODY[]` tel que livré). |
| `X-Raw-Message-Source: graph` | Copie exacte, le contenu MIME renvoyé par Exchange. |
| `X-Raw-Message-Source: eml-file` | Copie exacte, le contenu du fichier `.eml` importé. |
| `X-Raw-Message-Source: smtp` | Copie exacte des octets SMTP `DATA` reçus par l'écouteur [SMTP ingest](SmtpIngest.md). |
| `X-Raw-Message-Source: serialized` | Message analysé et réécrit. Identique sauf que les fins de ligne sont CRLF (import MBox, récupération IMAP). |
| `X-Raw-Message-Sha256` | SHA-256 de l'original stocké. |
| `X-Raw-Message-Reconstructed: true` | Aucun original stocké ; le message a été reconstruit. Pas d'en-tête de checksum. |
| `X-Raw-Message-Storage` | Backend duquel l'original a été lu (`postgres` ou `filesystem`). |

Le nom de fichier l'indique également : `email-{id}-original-...eml` pour un original stocké, `email-{id}-...eml` pour une reconstruction.

Lorsqu'un original stocké **échoue à son checksum**, l'export et la restauration sont refusés avec un message d'erreur. Retourner la reconstruction à la place masquerait le fait que la copie archivée a été altérée, ce qui est précisément ce qu'une Archive ne doit jamais faire.

Une restauration lit l'original stocké et l'ajoute via le client du fournisseur, de sorte que la Boîte aux lettres reçoit les en-têtes et la structure MIME originaux. Sur IMAP, le client sérialise à nouveau le message, le flux d'octets exact n'est donc pas garanti sur le réseau. Sur Microsoft 365, les octets archivés circulent sans modification, car Graph accepte le message sous forme MIME. La copie archivée elle-même n'est jamais modifiée.

## ⚙️ Paramètres {#settings}

Tous les paramètres se trouvent dans la section `RawMessages`, ou sous forme de variables d'environnement avec le préfixe `RawMessages__`.

| Paramètre | Valeur par défaut | Description |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Stocke le message original de chaque e-mail nouvellement archivé. Les e-mails archivés avant l'activation de cette option n'ont pas d'original. |
| `RawMessages:MaxMessageSizeMb` | `50` | Les messages plus grands que cette taille sont archivés sans leur original. `0` = pas de limite. |
| `RawMessages:IncludeGraph` | `true` | Stocke également l'original pour les Compte Microsoft 365 (Graph). Coûte une requête Graph supplémentaire par message, ce qui compte dans le budget de limitation de débit. |
| `RawMessages:Storage` | `postgres` | Lieu où les octets du message sont conservés : `postgres` (dans la base de données) ou `filesystem` (fichier gzip à côté de l'Archive). Voir [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Répertoire dans lequel les fichiers de messages sont écrits, par rapport à la racine du contenu de l'application. Pointez ceci vers un volume monté dans Docker. |
| `RawMessages:FileSystem:ShardDepth` | `2` | Nombre de niveaux de répertoires à deux caractères sur lesquels l'identifiant de l'e-mail est réparti. `2` donne 10 000 répertoires, `0` est plat. Permet de maintenir un nombre de fichiers par répertoire faible sur les grandes Archives. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Recalcule le SHA-256 du fichier à chaque téléchargement et le compare avec la somme de contrôle enregistrée lors de l'Archive. Une discordance fait échouer le téléchargement avec une erreur HTTP 500 au lieu de servir des octets altérés. |

### Dimensionnement {#sizing}

Le stockage augmente d'environ la taille de chaque e-mail, y compris ses Pièce jointe, compressé en gzip. Les Pièce jointe ne sont **pas** soumises à la Déduplication à l'intérieur de l'original stocké, donc un e-mail avec une grande Pièce jointe coûte cette Pièce jointe deux fois : une fois dans le magasin de Pièce jointe dédupliqué et une fois à l'intérieur de l'original. Prévoyez environ **deux fois** la taille de la base de données d'une Archive sans originaux.

L'activation du paramètre ne traite pas rétroactivement les e-mails existants. Seuls les e-mails nouvellement archivés reçoivent un original.

## 💾 Backend de stockage {#storage-backend}

Le paramètre `Storage` décide de l'endroit où les octets résident. La **ligne de métadonnées reste toujours dans la base de données**, quel que soit le backend configuré, et contient le SHA-256, la taille, la source de capture et (pour les fichiers) le chemin relatif. Cette ligne est ce qui permet à l'Archive de prouver ce qu'un message stocké doit contenir.

### postgres (par défaut) {#postgres-default}

Le message compressé se trouve dans la colonne `Content` de `mail_archiver."RawMessages"`.
C'est le comportement que l'Archive a toujours eu et qui ne nécessite pas de volume supplémentaire.

Choisissez cette option lorsque la base de données est déjà votre unité de Sauvegarde et que vous voulez une seule chose à sauvegarder et à Restaurer.

### filesystem {#filesystem}

Le message est écrit dans `{BasePath}/{xx}/{yy}/{id}.eml.gz`, où `xx`/`yy` sont dérivés de l'ID de l'e-mail. La ligne de la base de données ne conserve que les métadonnées.

Choisissez cette option lorsque l'Archive est suffisamment grande pour que les originaux dominent la taille de la base de données, ou lorsque vous souhaitez placer les fichiers de messages sur un stockage moins coûteux ou séparé.

!!! danger "Monter un volume dans Docker"
    Le `BasePath` par défaut (`RawMessages`) se résout en `/app/RawMessages` **à l'intérieur du conteneur**. Sans un montage de liaison (bind mount), ce répertoire appartient à la couche d'écriture du conteneur, de sorte que chaque recréation de conteneur - y compris `docker compose down && docker compose up -d`, une mise à jour d'image, ou un redémarrage de l'hôte avec une couche éphémère - emporte avec elle chaque original stocké alors que les lignes de la base de données survivent.

    Montez toujours le répertoire sur l'hôte lors de l'utilisation du backend filesystem :

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    Le chemin de l'hôte (`./raw-messages` ici) est ce que vous sauvegardez. Le chemin du conteneur doit correspondre à `RawMessages:FileSystem:BasePath`, ou configurez `RawMessages:FileSystem:BasePath` sur le point de montage que vous avez choisi. Si vous déplacez le montage, gardez `BasePath` pointant vers lui : les valeurs `StoragePath` stockées sont relatives, elles continuent donc de se résoudre.

### Changement de backend {#switching-backends}

La lecture suit le stockage enregistré sur chaque ligne, et non le paramètre configuré. Après avoir modifié `Storage`, les messages archivés précédemment restent téléchargeables partout où ils se trouvent. Le paramètre n'affecte que le courrier **nouvellement** archivé.

Pour déplacer ce qui est déjà stocké, lancez la migration de stockage. Voir les [commandes CLI](CLI.md#moving-stored-original-messages) pour la référence complète :

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Ce que la migration garantit :

- Chaque message est vérifié par rapport à sa somme de contrôle (checksum) enregistrée avant d'être copié. Un message qui échoue est laissé là où il est et signalé : un original corrompu n'est jamais propagé et sa seule copie restante n'est jamais supprimée.
- Un fichier est supprimé uniquement après que la transaction de la base de données qui l'a déplacé a été validée, de sorte qu'une exécution interrompue ne peut pas perdre l'unique copie.
- L'exécution est reprise possible. Le travail est sélectionné par la colonne `StorageType`, donc relancer la commande continue avec ce qui est encore en attente.
- Le code de sortie est `1` si un message a échoué, `0` sinon.

Une migration n'est pas requise pour que l'Archive fonctionne. Elle est seulement nécessaire pour déplacer les octets existants vers l'autre backend.

## 🛟 Sauvegarde et restauration {#backup-and-restore}

=== "postgres backend"
    Rien de plus. Les originaux font partie de la base de données et sont couverts par le
    dump normal, voir [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Sauvegardez le répertoire `BasePath` **en même temps que** le dump de la base de données.

    Une restauration de base de données sans les fichiers laisse l'Archive avec des lignes dont le contenu
    ne peut pas être servi. Le téléchargement répond alors par une erreur HTTP 404 plutôt que de renvoyer quelque chose
    d'erroné, et les e-mails eux-mêmes restent lisibles via leurs champs analysés.

## 🗑️ Supprimer un e-mail {#deleting-an-email}

La suppression d'un e-mail supprime son original avec lui : les règles de Conservation, la suppression manuelle (individuelle ou groupée) et la suppression d'un Compte de messagerie complet suppriment le fichier dans le cadre de la même opération. Avec le backend `postgres`, il n'y a rien de plus à faire, car les octets voyagent à l'intérieur de la ligne que la cascade supprime déjà.

Le fichier est supprimé **après** que la ligne de l'e-mail a été validée, jamais avant. Les deux étapes ne peuvent pas faire partie d'une seule transaction, car un fichier ne fait pas partie de la transaction de la base de données, l'une d'elles doit donc intervenir en second lieu. Cet ordre est le plus sûr : une suppression qui échoue ou qui est annulée, par exemple sur un enregistrement verrouillé, laisse l'original intact, et un plantage entre les deux étapes laisse un fichier sans ligne, que le balayage ci-dessous récupère. L'autre ordre détruirait l'original d'un e-mail qui existe encore.

**Les fichiers orphelins sont collectés.** Tout ce qui a échappé au processus, y compris les fichiers laissés par des suppressions antérieures à l'existence de ce nettoyage, est supprimé par un balayage périodique de `BasePath` qui compare chaque fichier aux lignes et supprime ceux auxquels aucun e-mail ne se réfère :

| Paramètre | Par défaut | Signification |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Activer ou désactiver le balayage |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Fréquence d'exécution |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Les fichiers plus récents que cette durée ne sont jamais touchés |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Délai avant la première exécution, pour qu'une migration de stockage en attente se termine d'abord |

La période de grâce est ce qui rend le balayage sûr : un import écrit un fichier avant de valider la ligne qui pointe vers lui, et un fichier écrit il y a quelques instants ne doit pas être confondu avec un orphelin. Les fichiers `.tmp` à moitié écrits suite à une écriture interrompue sont collectés selon la même règle. Avec le backend `postgres`, le balayage ne fait rien et ne parcourt même pas le répertoire.

## 🔍 Vérification d'une Archive {#verifying-an-archive}

La somme de contrôle enregistrée au moment de l'Archive rend la vérification possible.

- **Lors du téléchargement** (`VerifyChecksumOnRead=true`, par défaut) le fichier est haché et comparé. Une non-correspondance refuse le téléchargement avec une erreur HTTP 500.
- **Lors de la migration du stockage** chaque message est vérifié avant d'être copié, dans les deux sens.
- **Selon un calendrier** (`RawMessages:IntegrityCheck:Enabled`, désactivé par défaut) un passage en arrière-plan balaie toute l'Archive : chaque original stocké est haché et comparé à la somme de contrôle enregistrée au moment de l'Archive, sur les deux backends. Le passage est traité par lots et résistant au redémarrage : le curseur sur les ids de messages et les compteurs du passage en cours vivent dans une seule ligne d'état, de sorte qu'un redémarrage de l'application reprend exactement là où l'exécution précédente s'est arrêtée, et qu'un passage terminé recommence après `IntegrityCheck:IntervalHours`. Chaque non-correspondance, chaque fichier manquant et chaque original qui ne peut être lu ou décompressé est consigné au niveau d'erreur avec l'id de l'e-mail et la raison.

| Paramètre | Par défaut | Signification |
| --- | --- | --- |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Activer ou désactiver le balayage planifié |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Fréquence de passage d'un cycle complet |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Lignes vérifiées par lot ; le point de contrôle avance par lot |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Délai avant le premier passage, pour que le démarrage se termine d'abord |

Comme la ligne de métadonnées est dans la base de données et que les octets peuvent être sur le disque, une comparaison de somme de contrôle est le seul moyen de remarquer qu'un fichier a été modifié en dehors de l'application.

## ⚠️ Choses à savoir {#things-to-know}

- **L'activation ne permet pas de rétroactivité.** Seuls les e-mails archivés après le basculement reçoivent un original.
- **L'absence d'un original est enregistrée comme une erreur.** Lorsque la capture est refusée (message au-dessus de `MaxMessageSizeMb`, aucune capture utilisable) ou que l'écriture dans le backend configuré échoue, le journal contient une erreur avec l'id de l'e-mail et la raison. L'e-mail reste dans l'Archive sans son original ; il n'y a pas de rétroactivité automatique ni de nouvelle tentative.
- **La page de détails signale un original manquant.** Avec `RawMessages:Enabled`, la page de détails affiche un avis au-dessus des en-têtes. Elle interroge le backend de stockage, de sorte qu'un fichier de système de fichiers ayant disparu est également signalé. La liste des e-mails ne possède pas de badge par ligne ; cela prendrait trop de place dans la colonne de statut.
- **La reconstruction n'est pas le message.** Pour les e-mails sans original stocké, chaque chemin de téléchargement renvoie un message reconstruit et l'indique via `X-Raw-Message-Reconstructed: true`.
- **Le système de fichiers signifie deux unités de Sauvegarde.** La base de données et le répertoire des messages doivent être restaurés ensemble, sinon les lignes survivent sans leur contenu.
- **`VerifyChecksumOnRead` coûte du CPU.** Chaque téléchargement d'un message volumineux est décompressé et haché. Laissez cette option activée à moins d'avoir mesuré un problème ; c'est la seule protection contre l'altération silencieuse sur le disque.
- **L'original stocké n'est pas dédupliqué.** Une Pièce jointe qui apparaît dans de nombreux e-mails est stockée une fois dans le magasin de Pièces jointes, mais une fois par e-mail à l'intérieur de l'original.
- **La suppression supprime aussi l'original.** Un e-mail supprimé par la Conservation ou manuellement emporte son original stocké, le fichier et la ligne. Rien n'est conservé si l'Archive ne le liste plus.

## 🔗 Voir aussi {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - la migration de stockage complète
- [Setup and Parameters](Setup.md) - tous les paramètres de configuration
- [REST API](API.md#download-original-message) - le point de terminaison `/raw`
- [MCP Server](MCP.md#get_email_raw) - l'outil `get_email_raw`
- [Backup and Restore](BackupRestore.md) - ce qu'il faut sauvegarder
- [Attachment Deduplication](AttachmentDeduplication.md) - comment les pièces jointes sont stockées
