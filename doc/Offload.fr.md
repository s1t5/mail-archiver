# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Retour à l'index de la documentation](index.md)

## 📋 Aperçu {#overview}

Une application d'offload (déchargement) ajoute les mails archivés plus récents qu'une date de coupure dans une autre Boîte aux lettres, et laisse tout ce qui est plus ancien dans l'Archive. Elle existe pour les migrations où la nouvelle Boîte aux lettres ne doit contenir que les mails récents, tandis que l'historique complet reste accessible via Mail Archiver.

Elle diffère de [Copy All Emails to Another Mailbox](MailboxMigration.md) de cinq manières :

| | Copy All Emails | Offload |
|---|---|---|
| Filtre de date | aucun, tout ou rien | date de coupure, avec une limite supérieure optionnelle |
| Répétable | non, ajoute tout à nouveau | oui, ignore ce que la cible contient déjà |
| Exclusions de Dossier | non | oui, configurable |
| Renommage de Dossier | non | oui, configurable |
| Aperçu | non | rapport de simulation (dry run) par Dossier sans écriture |

L'offload ne fait que des ajouts vers la cible. Il ne supprime jamais rien de l'Archive et ne touche jamais à la Boîte aux lettres source.

## 🔁 Répéter un exécution est sûr {#repeating-a-run-is-safe}

Avant le premier ajout, toute la Boîte aux lettres cible est indexée et chaque message est vérifié par rapport à elle. Une exécution répétée n'ajoute donc rien qui soit déjà arrivé, et le signale comme déjà présent à la place. Cela a trois conséquences pratiques :

- Une exécution interrompue est récupérée en la relançant simplement.
- Une exécution terminée peut être répétée comme une passe de vérification. Un résultat correct est qu'aucun élément n'est ajouté et que tout est déjà présent.
- Les messages supprimés sur la cible reviennent lors de l'exécution suivante, car ils ne sont plus dans l'index.

Deux critères décident si un message est déjà présent, dans cet ordre :

1. **Message-ID**, normalisé, ainsi que l'objet et la date d'envoi. La date doit correspondre à un jour près ; si l'un des deux côtés n'a pas de date utilisable, seul l'objet est comparé. Cela fait presque tout le travail. Comme pour la synchronisation, un expéditeur qui réutilise un `MessageId` pour un objet inchangé plus d'une fois par jour peut toujours être considéré comme présent, auquel cas le mail n'est pas ajouté à la Boîte aux lettres cible.
2. **Une empreinte (fingerprint)** sur l'expéditeur, les destinataires, l'objet et l'heure d'envoi à deux secondes près. Cela couvre les messages dont le Message-ID stocké est manquant ou mal formé. De tels messages ne peuvent pas du tout être restaurés avec leur Message-ID original, donc sans ce second critère, ils seraient dupliqués à chaque exécution.

Le job rapporte combien de correspondances proviennent de l'empreinte séparément, car c'est le critère qui pourrait échouer silencieusement.

## ⚙️ Configuration {#configuration}

Une nouvelle section `Offload`, avec des valeurs par défaut qui reproduisent le comportement précédent :

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Clé | Valeur par défaut | Utilité |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Combien de jobs de Restauration ou d'offload peuvent s'exécuter en même temps. Une valeur de 1 maintient le comportement strictement séquentiel que la file d'attente des jobs a toujours eu. Au plus un job par Boîte aux lettres cible s'exécute, quelle que soit cette valeur. |
| `PrefetchMaxMessages` | `500000` | Limite supérieure sur le nombre de messages indexés d'une Boîte aux lettres cible. Au-delà, la vérification des doublons se restreint à un seul Dossier et le log en prend note. |
| `ExcludedSourceFolders` | vide | Dossiers sources qui ne sont jamais déchargés. Correspond avant le renommage, et couvre les sous-dossiers. |
| `FolderRenameMap` | vide | Réécrit les segments de tête d'un chemin de Dossier source. |
| `MarkAsSeen` | `true` | Si le mail ajouté est marqué comme lu. |

Les deux paramètres de Dossier sont volontairement vides. Réécrire ou supprimer des dossiers sans y être invité surprendrait n'importe quel utilisateur utilisant déjà le chemin de Restauration, donc une exécution sans configuration migre tout, dossiers spam inclus, et crée un second ensemble de dossiers spéciaux à côté de ceux de la cible.

### Exclusions et renommage de Dossier {#folder-exclusions-and-renaming}

Pour une migration Exchange vers Dovecot, les deux paramètres ressemblent généralement à ceci :

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Sans la table de renommage, chaque Boîte aux lettres migrée se retrouve avec `Sent` et `Sent Items`, car Dovecot pré-crée ses propres dossiers spéciaux.

Quatre points sur la façon dont ceux-ci sont appliqués méritent d'être connus, car chacun est une source de surprise :

1. **Les exclusions sont vérifiées en premier**, par rapport au nom source. Si le renommage avait lieu en premier, une exclusion sur `Deleted Items` ne se déclencherait jamais une fois qu'elle serait devenue `Trash`.
2. **Le renommage réécrit le préfixe de chemin le plus long correspondant**, sur les limites de segments. `Sent Items` devenant `Sent` transforme aussi `Sent Items/2019` en `Sent/2019`, et laisse `Sent Items Archive` intact.
3. **La correspondance est insensible à la casse**, et `/` ainsi que `\` comptent tous deux comme séparateurs.
4. **Deux Dossiers sources peuvent fusionner vers une seule cible.** `Sent Items` et `Sent` devenant tous deux `Sent` est correct et n'ouvre pas le dossier cible deux fois.

Changer la table de renommage entre deux exécutions ne duplique rien, car la vérification des doublons couvre toute la Boîte aux lettres cible plutôt qu'un seul dossier résolu.

## 🖥️ Exécution depuis l'interface {#running-it-from-the-interface}

Sur la page de détails d'un Compte, **Offload to Another Mailbox** ouvre un formulaire avec la Boîte aux lettres cible, le Dossier racine cible, la conservation de la structure des dossiers, la fenêtre de date, un commutateur de simulation (dry run), et si les mails ajoutés doivent être marqués comme lus. Les exclusions et la table de renommage configurées sont affichées en lecture seule, de sorte qu'une exécution n'est jamais une surprise.

Le job est mis en file d'attente et sa progression ainsi que son rapport par dossier apparaissent sur la page de statut du job et sous **Jobs**. Le rapport par dossier nomme les Dossiers sources, il n'est donc affiché qu'à l'utilisateur qui a lancé le job et aux administrateurs.

La Boîte aux lettres cible peut être un Compte IMAP désactivé, par exemple pour provisionner une cible de migration avant sa mise en service ; l'exécution échoue bruyamment à la connexion si la cible est injoignable. Les comptes Microsoft 365 ne peuvent pas être des cibles d'offload ; le chemin de Restauration de Graph reste inchangé.

### Qui peut l'exécuter {#who-may-run-it}

Les administrateurs peuvent effectuer un offload entre n'importe quels deux comptes. Un self-manager peut effectuer un offload **uniquement entre les comptes qui lui sont assignés**, aux deux extrémités : la source, car la page du compte est déjà limitée de cette façon, et la cible, car la liste des cibles est restreinte au même ensemble et la requête est vérifiée à nouveau par rapport à celui-ci lors du lancement du job. Un self-manager avec un seul compte assigné n'a donc aucune cible éligible et en est informé.

Le périmètre provient de `IAccountAccessResolver`, le même résolveur que l'API REST et le serveur MCP utilisent, de sorte qu'il n'y a qu'une seule définition de qui peut utiliser quelle Boîte aux lettres. La décision elle-même réside dans `OffloadTargetEligibility`, que la liste des cibles et la vérification de la requête appellent tous deux, de sorte que ce que le formulaire propose et ce que le serveur accepte ne peuvent pas diverger.

## ⌨️ Exécution depuis la ligne de commande {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argument | Signification |
|---|---|
| `--source-account-id` | Compte à partir duquel lire les mails archivés. Requis. |
| `--target-account-id` | Compte IMAP dans lequel ajouter. Requis, et doit différer de la source. |
| `--since` | Limite inférieure inclusive sur la date d'envoi, `YYYY-MM-DD`. Requis. |
| `--until` | Limite supérieure inclusive optionnelle. |
| `--target-folder` | Dossier racine dans la Boîte aux lettres cible. Par défaut `INBOX`. |
| `--preserve-folders` | Recréer la structure de Dossiers source sous la racine. |
| `--dry-run` | Rapporter ce qui se passerait, sans rien ajouter. |
| `--no-mark-seen` | Ajouter sans le flag Seen. |

Codes de sortie :

| Code | Signification |
|---|---|
| `0` | Tout a été ajouté ou était déjà présent. |
| `1` | Au moins un message a échoué, ou l'exécution elle-même a échoué. |
| `2` | L'invocation était incorrecte : arguments erronés ou manquants, compte inconnu, cible n'étant pas IMAP, source égale à la cible. |

Une invocation gère une Boîte aux lettres, ce qui permet de scripter une flotte de Boîtes aux lettres à partir d'un CSV contenant la source, la cible et la date de coupure.

> **Exécuter plusieurs jobs à la fois.** La règle d'un job par cible n'existe qu'à l'intérieur d'un seul processus, donc deux invocations de ligne de commande simultanées sur la *même* Boîte aux lettres cible pourraient chacune prendre leur index de doublons avant que l'autre ne commence l'écriture, et pourraient alors toutes deux ajouter le même mail. Partitionnez le travail pour que chaque invocation simultanée ait une cible différente, ce qui est le cas normal lorsque chaque ligne d'un CSV est une Boîte aux lettres différente.

## 🗓️ Comment la date de coupure est interprétée {#how-the-cutoff-is-interpreted}

- Le filtre porte sur **la date d'envoi**, et non sur le moment où un message a été archivé. L'horodatage de l'archivage est l'heure de la passe d'archivage et n'a aucune signification pour une date de coupure.
- Une fenêtre relative telle que "les douze derniers mois" est **résolue en une date fixe lors de la création du job**. Un job peut s'exécuter pendant longtemps et être répété ensuite, et il doit sélectionner les mêmes mails à chaque fois ; une fenêtre relative stockée dériverait.
- Les dates de coupure sont interprétées dans le **fuseau horaire d'affichage configuré**, le même que celui affiché par l'écran de recherche, et la limite inférieure est inclusive à partir de 00:00 de ce jour. Une limite supérieure inclut l'intégralité de sa journée. Les fenêtres relatives ("les N derniers mois") sont également résolues dans ce fuseau horaire d'affichage, correspondant à la façon dont `SentDate` est stocké.

### Limitation connue {#known-limitation}

- Lorsque l'index des doublons atteint `Offload:PrefetchMaxMessages`, le périmètre est réduit et logué plutôt que d'être réessayé sur un seul Dossier. Le repli `restrictToFolder` que propose le constructeur d'index n'est actuellement pas utilisé par le chemin d'offload ; augmenter la limite est le remède supporté.

## 📋 Une migration, de bout en bout {#a-migration-end-to-end}

1. Créer les Boîtes aux lettres cibles. Pour un grand nombre, voir l'import CSV groupé dans [Account Import](Account-Import.md).
2. Configurer `Offload:ExcludedSourceFolders` et `Offload:FolderRenameMap`. Les deux sont vides par défaut, donc sauter cette étape migre les dossiers spam et crée des dossiers spéciaux dupliqués.
3. Confirmer que chaque Boîte aux lettres source est entièrement archivée avant de la décharger.
4. **Simuler tout avec un dry run.** Vérifier les comptes et les noms de Dossiers cibles résolus avant d'écrire quoi que ce soit.
5. Exécution réelle. Commencer avec `MaxConcurrentJobs` à 2 et l'augmenter seulement après avoir observé comment le serveur cible s'en sort ; Dovecot limite les connexions simultanées par utilisateur et par IP.
6. Répéter l'exécution pour vérifier. Attendre qu'aucun élément ne soit ajouté et que tout soit déjà présent.
7. Désactiver les comptes sources.

Le débit est limité par `BatchOperation:PauseBetweenEmailsMs`, qui est de 50 ms par défaut et permet donc au plus vingt ajouts par seconde avant que la latence du serveur ne soit comptabilisée.

## 🔍 Signification des compteurs {#what-the-counters-mean}

| Compteur | Signification |
|---|---|
| Appended | Écrit dans la cible. Lors d'un dry run, ce qui aurait été écrit. |
| Already present | La cible le contenait déjà, par l'un ou l'autre des critères. |
| of those by fingerprint | Combien ont été reconnus par le second critère plutôt que par Message-ID. |
| Excluded folder | Ignoré car le Dossier source est exclu. |
| Failed | Impossible d'ajouter. |

Un avertissement est rapporté si l'index des doublons ne couvait pas toute la Boîte aux lettres cible, ce qui arrive au-dessus de `PrefetchMaxMessages` ou lorsqu'un Dossier n'a pas pu être lu. Dans cet état, une exécution répétée peut ajouter des mails qui sont déjà présents dans les parties qui n'ont pas été indexées.

## ⚠️ Notes et limites {#notes-and-limits}

- Les mails restaurés portent désormais leur **heure de livraison originale** comme date interne IMAP, prise de la chaîne `Received` du message et avec un repli sur la date d'envoi. Ils portaient auparavant l'heure de la passe d'archivage, ce qui cassait le tri côté serveur par arrivée et toute règle basée sur l'âge sur la cible.
- Comme une exécution répétée ignore ce qui est déjà présent, une mauvaise date interne ne peut pas être corrigée en relançant : les messages sont reconnus et ignorés. Assurez-vous de cela avant une exécution de production, ou supprimez les messages affectés sur la cible et relancez.
- Microsoft 365 n'est pas supporté comme cible d'offload.
- La détection des doublons ne peut reconnaître que ce qu'elle peut voir dans la Boîte aux lettres cible. Les mails ayant atteint la cible par une autre voie ne sont capturés que dans la mesure où les deux critères correspondent par hasard.
