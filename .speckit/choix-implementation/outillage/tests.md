---
type: Choix d'implémentation
title: 'Tests'
description: 'Outillage commun des tests : xunit, PostgreSQL réel par Testcontainers, tâches de fond que l''hôte des tests n''exécute pas, règle d''un chantier d''écran (quels tests, quand), couverture sans seuil ; à lire pour tout test.'
applies_to:
  - 'tests/**/*.cs'
  - 'tests/**/*.csproj'
  - 'tests/Directory.Build.props'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T10:05:43Z }
---

# Tests

- **xunit**, références communes déclarées une fois pour les seuls projets de test.
- **Persistance et API testées sur PostgreSQL réel** (Testcontainers), de la **même image** que la production ([Version de PostgreSQL](../deploiement/version-de-postgresql.md)), schéma produit par les **migrations** ; chaque test a sa base, clonée d'une base modèle migrée une fois, dont il libère les connexions (un pool par base les épuiserait). Les tests de l'API démarrent sur une base vide, comme un premier déploiement. Docker est donc requis pour les tests. Dans une session cloud, il est installé mais peut être arrêté (`docker info` échoue) : la session le démarre elle-même (`nohup dockerd > <journal du scratchpad> 2>&1 &`), en quelques secondes.
  - **Alternative écartée (SQLite en mémoire)** : un autre moteur ne vérifie ni les migrations appliquées, ni la collation, ni la précision des `decimal`, ni les contraintes de PostgreSQL, précisément ce que ces tests doivent garantir.
- **Tâches de fond de l'application jamais exécutées par l'hôte des tests** : démarrée avec l'hôte, la première exécution d'une tâche périodique se déroule pendant le premier test de la classe, sur l'heure qu'elle a lue avant que le test ne fixe la sienne, et agit sur ses données (une réconciliation qui supprime un visuel en attente tout juste téléversé sur une heure passée, #597). L'hôte des tests remplace donc tout service hébergé que définit l'application, quelle que soit la façon de l'enregistrer, par un service qui ne l'exécute pas ; ceux du framework, le serveur web en tête, restent. Le test d'une tâche l'exécute lui-même, sur son heure.
  - **Alternative écartée (première exécution attendue avant le premier test)** : elle s'exécuterait encore sur une autre heure que celle des tests, et consommerait des lectures de l'horloge des tests de bout en bout, qui datent leurs écritures.
  - **Alternative écartée (réglage de l'application qui désactive ses tâches)** : un mécanisme propre aux tests dans l'application, quand l'hôte des tests peut remplacer ses services, comme le prévoit la documentation d'ASP.NET Core (*Integration tests*).
  - **Alternative écartée (retrait de tout service hébergé)** : il retirerait aussi le serveur web de l'hôte.
- **Règle d'un chantier d'écran** : chaque comportement de l'écran est fixé par un test dans sa PR, avant sa validation fonctionnelle : un test de composant pour ce qu'il présente et chacun de ses états, au moins un test de bout en bout par parcours de l'utilisateur. Un retour de validation qui change un comportement change son test. Les tests désignent les éléments par ce qui ne dépend pas du thème (rôle, lien, structure), jamais par l'apparence.
- **Couverture collectée par l'unique exécution des tests du CI**, sur le code de l'application seul, la bibliothèque partagée des tests déclarée comme code de test ; elle informe, **sans seuil propre à l'outillage** : la non-régression se juge sur ce que vérifient les tests ([Qualité du code](../../gestion-projet/gouvernance/qualite-du-code.md)), non sur un pourcentage. La collecte n'est pas la porte : la porte de qualité de SonarQube Cloud (« Sonar way ») exige, elle, 80 % de couverture du **nouveau code** d'une Pull Request ([Analyse SonarQube Cloud](../../gestion-projet/revue-tickets/analyse-sonarqube-cloud.md)), ce qui fait écrire les tests du code ajouté ; aucun seuil ne porte sur le code global, dont les tests manquants relèvent des tests de mutation ([Contrôle qualité hebdomadaire](../../gestion-projet/depot/controle-qualite-hebdomadaire.md)).
  - Les **scripts du frontend** sont hors de la mesure ([Analyse de la qualité du code](../../gestion-projet/depot/analyse-de-la-qualite-du-code.md)), non hors des tests : les tests de bout en bout fixent leurs comportements.
  - **Alternative écartée (mesure de leur couverture)** : SonarQube Cloud ne lit qu'un rapport LCOV, dont la conversion depuis Chromium exige un outil Node.js absent de la chaîne ; à reconsidérer quand les scripts ne se limiteront plus à quelques fichiers courts.
