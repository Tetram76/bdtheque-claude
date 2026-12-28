---
type: Choix d'implémentation
title: 'Outillage du contrôle qualité'
description: 'Outillage du contrôle qualité hebdomadaire : tests de mutation par Stryker.NET, règles de style relevées par une construction à part, code des migrations déclaré généré, SonarQube Cloud lu par son API ; à lire pour modifier ce contrôle.'
applies_to:
  - '.github/workflows/quality-audit.yml'
  - '.editorconfig'
  - 'dotnet-tools.json'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-28T13:40:00Z }
---

# Outillage du contrôle qualité

Outillage du [Contrôle qualité hebdomadaire](../../gestion-projet/depot/controle-qualite-hebdomadaire.md) :

- **Tests de mutation par Stryker.NET** (Apache 2.0), outil .NET local épinglé comme les autres ([Mises à jour des dépendances](../../gestion-projet/depot/mises-a-jour-des-dependances.md)), qui exécute les tests xunit du projet muté ; sur `Bdtheque.Domain`, dont les tests n'ont besoin ni de conteneur ni de navigateur. **Tous les mutants à chaque exécution** : un passage complet du domaine dure moins de deux minutes sur quatre processeurs, négligeable une fois par semaine.
  - **Alternative écartée (baseline de Stryker.NET, `--with-baseline`, qui ne rejoue que les mutants touchés depuis l'exécution précédente)** : constaté sur le dépôt avec la version 5.0.0, le rapport n'est pas complet, contrairement à ce qu'annonce sa documentation. Les mutants inchangés sont « écartés par le filtre *since* » au lieu de reprendre leur résultat de la baseline, que le passage réécrit incomplète ; un passage sans aucun changement s'arrête sans écrire de rapport. À reconsidérer quand le périmètre rendra le passage complet long.
- **Règles de style relevées par une construction du seul contrôle** : le workflow écrit, sur la copie jetable de l'exécuteur, un fichier de configuration global des analyseurs (`.globalconfig` à la racine, que tout projet reprend, documentation Microsoft) qui fait de ses règles des avertissements, relevés dans le journal de la construction, qui n'échoue pas pour eux. La liste des règles vit dans le workflow : le dépôt ne porte aucune configuration de style, et aucune autre construction ne voit ces règles.
  - **Alternative écartée (fichier de configuration dans le dépôt, inclus sur demande par `Directory.Build.props`)** : une configuration de style dans le dépôt laisse croire à des règles imposées au code, ce que le projet refuse ([Contrôle qualité hebdomadaire](../../gestion-projet/depot/controle-qualite-hebdomadaire.md), rien ne bloque).
  - **Alternative écartée (`dotnet format style --diagnostics`, sans configuration)** : constaté sur le dépôt, il ne relève que les règles dont la gravité par défaut est une suggestion (ex. `IDE0305`, `IDE0290`), jamais celles qui sont silencieuses par défaut (ex. `IDE0005`, `IDE0004`).
- **Code des migrations déclaré généré** (`generated_code = true` dans le `.editorconfig` de la racine, sur `src/Bdtheque.Infrastructure/Migrations/`) : EF Core l'écrit et le récrit à chaque régénération ([Migrations EF Core](../persistance/migrations-ef-core.md)), et les analyseurs ne relèvent rien dans un code généré (documentation Microsoft, *Configuration options for code analysis*), comme SonarQube Cloud l'exclut ([Analyse de la qualité du code](../../gestion-projet/depot/analyse-de-la-qualite-du-code.md)). Ce n'est pas une règle de style : le fichier ne déclare que ce qui n'est pas écrit à la main.
  - **Alternative écartée (écarts corrigés dans la migration)** : la régénération suivante les ramènerait.
  - **Alternative écartée (fichiers exclus par le workflow du contrôle)** : un filtre propre au contrôle, quand les analyseurs ont leur propre déclaration du code généré, que tout outil lit.
- **SonarQube Cloud lu par son API Web**, sans jeton, le projet étant public : problèmes ouverts et points sensibles de la branche `main`, conditions en échec de sa porte de qualité.
  - **Alternative écartée (second analyseur statique, CodeQL)** : il recoupe SonarQube Cloud.
  - **Alternative écartée (tests d'architecture, ex. NetArchTest)** : les références entre projets imposent déjà les couches à la compilation.
