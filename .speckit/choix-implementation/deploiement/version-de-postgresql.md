---
type: Choix d'implémentation
title: 'Version de PostgreSQL'
description: 'postgres 19 alpine, épinglé, identique en production et dans les tests.'
applies_to:
  - 'docker-compose.yml'
  - 'tests/Bdtheque.Testing/**'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-01T15:34:57Z }
---

# Version de PostgreSQL

Le moteur PostgreSQL est imposé ([Stack cible](../../contraintes-techniques/stack-cible.md)) ; sa version et sa variante d'image sont un choix : **`postgres` 19, variante `alpine`**, épinglée à sa version corrective et à sa version d'Alpine ([Images de base des conteneurs](images-de-base-des-conteneurs.md)), **la même en production et dans les tests**, pour que les tests vérifient le moteur qui sera déployé (un test en vérifie l'alignement).

- **Version 19** : version majeure courante (support jusqu'en novembre 2031, *Versioning Policy* de PostgreSQL). Changer de version majeure après la mise en production imposerait un dump/restore des données sur le NAS : l'image place ses données dans un dossier propre à sa version majeure (`/var/lib/postgresql/<majeure>/docker`, sous le même volume), et refuse de démarrer tant qu'une base d'une autre version majeure s'y trouve (procédure du `README.md`). Le faire avant le premier déploiement est le moins coûteux.
  - **Fournisseur Npgsql d'EF Core 10** : Npgsql vise la compatibilité avec toutes les versions de PostgreSQL encore supportées (documentation Npgsql, *Compatibility*), mais sa version 10 n'exécute ses propres tests que jusqu'à PostgreSQL 18, seule sa version 11, non LTS, les exécutant sur 19 ([Versions et bibliothèques](../versions-et-bibliotheques.md)). La prise en charge est donc établie par les tests du dépôt, qui exercent sur le moteur de production tout ce que l'application en emploie : migrations, collations ICU, verrous, `xmin`, contraintes différables, requêtes de l'API ([Outillage de développement](../outillage.md)).
    - **Alternative écartée (rester sur la version 18 jusqu'à ce que Npgsql 10 teste la 19)** : rien ne l'annonce, et la montée deviendrait plus coûteuse après le premier déploiement ; aucun changement de PostgreSQL 19 ne touche le protocole ni ce qu'emploie l'application (notes de version, *Migration to Version 19*).
  - **Version du serveur non déclarée au fournisseur** (`SetPostgresVersion`) : Npgsql suppose sinon PostgreSQL 14, et ne réserve aux versions suivantes que des traductions que l'application n'emploie pas (colonnes générées virtuelles, dont aucune ne peut porter la clé étrangère des colonnes générées du dépôt ; `uuidv7()` pour un identifiant créé dans une requête, quand le domaine crée les siens).
- **Variante alpine** : image plus légère. Son absence de locales glibc est sans conséquence, le tri linguistique reposant sur les collations ICU qu'elle embarque ([Collation des colonnes texte](../persistance/collation-des-colonnes-texte.md)).
  - La version d'Alpine fixe celle d'ICU : sa montée, revue comme toute autre ([Mises à jour des dépendances](../../gestion-projet/depot/mises-a-jour-des-dependances.md)), peut changer la définition des collations, ce que l'application rattrape à chaque démarrage ([Collation des colonnes texte](../persistance/collation-des-colonnes-texte.md), versions des collations).
  - L'image officielle ne publie que les deux dernières versions d'Alpine : une fois la sienne retirée, le tag épinglé ne reçoit plus de correctifs, et le relevé des versions signale la suivante.
