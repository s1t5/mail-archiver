# 📋 Journal d'audit {#access-log}

[← Retour à l'index de la documentation](index.md)

## 📋 Aperçu {#overview}

Ce guide explique la fonctionnalité du journal d'audit dans l'application Mail Archiver, qui permet la journalisation et la consultation des activités des utilisateurs au sein du système. Cette fonctionnalité est cruciale à des fins de surveillance, de sécurité et de débogage.

## 📊 Ce qui est journalisé {#what-is-logged}

L'application journalise divers types d'activités utilisateur, notamment :

1. **Connexion et déconnexion** - Journalisation des opérations de connexion et de déconnexion
2. **Opérations de recherche** - Journalisation des demandes de recherche d'e-mails au sein du système
3. **Ouverture d'e-mails** - Journalisation lorsque les utilisateurs ouvrent le contenu d'un e-mail
4. **Téléchargement d'e-mails** - Journalisation lorsque les utilisateurs téléchargent des e-mails
5. **Restauration d'e-mails** - Journalisation lorsque les utilisateurs restaurent des e-mails archivés
6. **Gestion de Compte** - Journalisation des actions liées au Compte
7. **Opérations de suppression** - Journalisation des actions de suppression
8. **Exportation de données d'audit** - Journalisation des exécutions d'exportation de données d'audit (début et résultat, voir [Audit Data Export](AuditExport.md))

## 📝 Types d'actions et descriptions {#action-types-and-descriptions}

Les actions journalisées sont classées dans les types suivants :

### Login {#login}
- **Description** : Journalise lorsqu'un utilisateur se connecte au système
- **Détails** : Nom d'utilisateur, horodatage

### Logout {#logout}
- **Description** : Journalise lorsqu'un utilisateur se déconnecte du système
- **Détails** : Nom d'utilisateur, horodatage

### Search {#search}
- **Description** : Journalise les demandes de recherche au sein du système d'e-mails
- **Détails** : Nom d'utilisateur, horodatage, paramètres de recherche

### Open {#open}
- **Description** : Journalise lorsqu'un utilisateur ouvre un e-mail
- **Détails** : Nom d'utilisateur, horodatage, ID de l'e-mail, expéditeur, objet

### Download {#download}
- **Description** : Journalise lorsque les utilisateurs téléchargent des e-mails
- **Détails** : Nom d'utilisateur, horodatage, ID de l'e-mail, expéditeur, objet

### Restore {#restore}
- **Description** : Journalise lorsque les utilisateurs restaurent des e-mails archivés
- **Détails** : Nom d'utilisateur, horodatage, ID de l'e-mail, expéditeur, objet

### Account {#account}
- **Description** : Journalise les actions liées au Compte (création, modification, etc.)
- **Détails** : Nom d'utilisateur, horodatage, ID du Compte

### Deletion {#deletion}
- **Description** : Journalise les opérations de suppression sur les e-mails ou d'autres ressources
- **Détails** : Nom d'utilisateur, horodatage, ressource affectée
- **Raison de la suppression** : Avec `DeletionPolicy:RequireReason=true`, chaque suppression manuelle nécessite une raison, qui est affichée sous l'entrée et stockée dans le journal d'audit
- **Note de conformité** : Les opérations de suppression sont journalisées à des fins d'audit de conformité

## 🔍 Options de filtrage {#filter-options}

La page de journal propose les options de filtrage suivantes :

1. **Date** - Filtrer par plage de dates (De-À)
2. **Username** - Filtrer par utilisateur spécifique (Admin uniquement)
3. **Action Type** - Filtrer par type d'action spécifique

## 🖥️ Affichage du journal {#log-display}

Les journaux sont affichés sous forme de tableau avec les colonnes suivantes :

- **Timestamp** : Date et heure de l'action
- **Username** : Nom de l'utilisateur impliqué
- **Type** : Type d'action avec un code couleur
- **Information** : Détails supplémentaires sur l'action

Pour les appareils mobiles, les journaux sont affichés sous forme de cartes.

## 🔐 Autorisations d'accès {#access-permissions}

- **Utilisateurs non-admin** : Peuvent uniquement consulter leurs propres journaux
- **Utilisateurs admin** : Peuvent consulter les journaux de tous les utilisateurs et filtrer par utilisateur

## 🔌 REST API {#rest-api}

Les administrateurs peuvent lire les mêmes entrées via la REST API avec une clé API admin :

```
GET /api/v1/logs
```

Le point de terminaison prend en charge les mêmes filtres que la page (`from`, `to`, `username`, `type`) plus la pagination, et renvoie la raison de la suppression en tant que `deletionReason`. Voir la documentation [REST API](API.md#access-logs) pour plus de détails.

## 📤 Audit Data Export {#audit-data-export}

Les administrateurs peuvent ouvrir la page dédiée [Audit Data Export](AuditExport.md) directement depuis la page des Journaux. Elle crée des paquets de données de masse tabulaires (INDEX.XML + CSV) à partir de l'Archive pour les outils d'audit externes. Chaque exécution d'exportation écrit deux entrées de journal d'audit de type **Audit Data Export** (début et résultat), qui sont listées et filtrables sur la page des Journaux comme toutes les autres entrées.

Pour plus de détails, voir le [guide Audit Data Export](AuditExport.md).
