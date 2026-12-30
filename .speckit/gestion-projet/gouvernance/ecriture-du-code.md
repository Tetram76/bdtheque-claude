---
type: Gouvernance
title: 'Écriture du code'
description: 'Règles d''écriture du code, des tests, des scripts et de la configuration : usage documenté des outils, ressources libérées, journal, code écrit pour l''application, TDD, non-régression, code optimisé pour l''agent, commentaires, langue ; s''applique à tout chantier qui les modifie.'
applies_to:
  - 'src/**'
  - 'tests/**/*.cs'
  - 'tests/**/*.csproj'
  - 'tests/Directory.Build.props'
  - 'scripts/**'
  - '.claude/hooks/**'
  - '.github/**'
  - 'docker/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T19:34:30Z }
---

# Écriture du code

Ces règles précisent, pour l'écriture de tout code (code de l'application, tests, scripts, outillage, configuration, workflows), l'exigence de [Qualité du code](qualite-du-code.md).

## Rigueur dans l'écriture

- **Usage documenté de chaque outil** : avant d'employer un outil, une bibliothèque ou une API, l'agent prend connaissance, dans sa documentation officielle, des pratiques qu'elle recommande et de celles qu'elle déconseille (cycle de vie des objets, libération des ressources, façons d'attendre, pièges signalés), et pas seulement de l'appel dont il a besoin ([Exploitation des technologies retenues](../../contraintes-techniques/exploitation-des-technologies-retenues.md), [Règles de travail de l'agent](regles-de-travail-de-l-agent.md)). Un usage que la documentation déconseille n'est retenu qu'avec sa justification dans `choix-implementation/`.
- **Ressources libérées** : toute ressource que le code ouvre (connexion, contexte ou page d'un navigateur, flux, fichier, client, processus, conteneur) a un propriétaire, qui la libère explicitement dès qu'elle ne sert plus. Un code qui ouvre une ressource sans la libérer est défectueux, même si rien ne le signale encore.
- **Le journal, aussi important que l'application** (exigence de l'utilisateur) : en cas de problème en production, on doit **toujours** pouvoir analyser le problème. L'information qu'apporte le journal peut être incomplète, parce qu'on n'a pas forcément pensé à tout au moment de l'implémentation, mais elle n'est **jamais absente** : aucune situation ne laisse sans aucune information. Une erreur levée sans message, ou au message vide, en est un défaut au même titre qu'un défaut de l'application, et les tests le vérifient comme tout comportement ([Journalisation](../../choix-implementation/socle/transverse/journalisation.md)) ; un mutant qui vide un message d'erreur est donc un test qui manque, jamais un mutant sans effet ([Contrôle qualité hebdomadaire](../depot/controle-qualite-hebdomadaire.md)).
- **Le code de l'application est écrit avant tout pour l'application** : sa conception suit le besoin et la documentation officielle des outils, et les tests ne dictent jamais comment il est écrit. Il peut être légèrement aménagé pour aider les tests (ex. une horloge remplaçable), sans que sa conception en dépende ; un test qui ne sait pas exercer la forme juste du code s'adapte à elle, par l'outil employé selon sa documentation ou par une doublure dans les tests (ex. un envoi de fichiers détaché du choix qui le lance, parce que l'outil de test bloquait sur un traitement attendu, interdit, #369) (exigence de l'utilisateur).
- **Son propre code d'abord** : face à un comportement anormal ou instable (test instable, lenteur, délai dépassé), l'agent relit d'abord son propre code, et l'usage qu'il fait des outils au regard de leur documentation, avant de mettre en cause un outil largement adopté, son moteur ou l'environnement.
- **Problème propre aux sessions cloud, corrigé pour elles seules** (exigence de l'utilisateur) : un problème qui n'existe que dans les sessions cloud (ex. le refus de l'API GraphQL de GitHub par leur proxy) se corrige pour les sessions cloud seulement ; ce qui fonctionne sur le poste n'est pas modifié. Les scripts, skills et outils gardent leurs commandes du poste, et reçoivent, là où elles figurent, leur variante pour le cloud, retenue sur `CLAUDE_CODE_REMOTE=true` (ex. skills `codex-review-loop`, `sonarcloud-pr-analysis` et `chantiers-paralleles`).
- Le code doit suivre les **best practices communément admises** pour chaque technologie utilisée (conventions de nommage, patterns architecturaux, sécurité, performance, etc.). Ces best practices sont à vérifier via les sources officielles ([Règles de travail de l'agent](regles-de-travail-de-l-agent.md)).

## Tests

- **Méthodologie TDD (Test-Driven Development)** : toute implémentation de logique métier ou technique non triviale suit le cycle **Red → Green → Refactor** : écrire d'abord un test qui échoue pour le comportement visé (Red), écrire ensuite le code de production minimal qui le fait passer (Green), puis refactoriser le code — production et tests — une fois au vert (Refactor). Le test est **toujours écrit avant** le code qu'il vérifie, jamais après-coup pour documenter un comportement déjà implémenté.
- **Non-régression** : toute modification doit être accompagnée d'un moyen de vérifier qu'elle ne sera pas silencieusement annulée par une modification future. Le moyen de contrôle (test unitaire, test d'intégration, test de contrat, assertion, etc.), déterministe chaque fois que c'est possible ([Qualité du code](qualite-du-code.md), contrôle déterministe), doit être **proportionné à la portée et au risque de la modification** : on n'écrit pas une suite de tests complète pour un changement trivial, mais toute logique métier ou technique non triviale doit être couverte — et développée selon le cycle TDD ci-dessus. La règle vaut pour tout livrable, ce que l'utilisateur voit et utilise compris (écrans, comportements, rendu) : la validation fonctionnelle de l'utilisateur ([Validation fonctionnelle](../revue-tickets/validation-fonctionnelle.md)) n'en tient jamais lieu. Elle accepte un comportement à un instant donné ; le moyen de contrôle le garantit dans la durée. Tout comportement validé est donc fixé par ce moyen dans la Pull Request qui le réalise.
  - **Tests qui dépendent du temps ou du thème** : un tel test, ajouté ou modifié, ou dont le code exercé change, suit [Tests qui dépendent du temps ou du thème](tests-qui-dependent-du-temps-ou-du-theme.md) : validé sur plusieurs exécutions, thème imposé et exécuté dans chaque thème proposé.

## Code optimisé pour l'agent

**Code optimisé pour l'agent** (exigence de l'utilisateur) : l'agent est le principal lecteur et le seul producteur du code ; le code est donc **optimisé** pour éviter les surcoûts en tokens, à la lecture comme à l'écriture.

- **Optimiser ne veut pas dire économiser à outrance** : un code plus court n'est pas pour autant optimisé. Ce qui raccourcit le code mais oblige l'agent à aller chercher ailleurs l'information qu'il masque coûte plus qu'il n'épargne (ex. `var` limite la taille du code, donc les tokens de sa lecture, mais, employé abusivement, masque le type d'une variable et oblige à aller lire la définition d'une méthode pour le connaître).
- **Plusieurs axes**, liste non restrictive : mots-clés correctement utilisés, taille des fichiers maîtrisée, organisation du code dans le fichier.
- **Lisible et compréhensible par un humain** : le projet visant à valider la compétence de l'agent, plus ou moins autonome ([Objectifs du projet](objectifs-du-projet.md)), le code reste lisible et compréhensible par l'utilisateur ; l'optimisation pour l'agent ne s'obtient jamais à ses dépens.
- **Harnais adaptables** : les harnais en place peuvent être adaptés sur les règles qu'ils contrôlent, quelles qu'elles soient, mais toujours en conformité avec l'objectif du harnais : une modification ne le détourne jamais de sa fonction ([Contrôle qualité hebdomadaire](../depot/controle-qualite-hebdomadaire.md)).

## Commentaires et langue

- **Règle de commentaires** : les commentaires expliquent le **pourquoi** (intention, contrainte, décision de conception), jamais le **quoi** (ce que le code fait — le code se lit de lui-même).
- **Langue des fichiers techniques** : tout le contenu technique (code, noms de fonctions/classes/variables/constantes, commentaires, messages de log, noms de fichiers de configuration) est rédigé en **anglais**. Seule la documentation du projet (`.speckit/`, `README.md`, `README.dev.md`, etc.) est rédigée en **français**. Les messages destinés à l'utilisateur final sont produits par le système de traduction du frontend (cf. [Internationalisation](../../choix-implementation/socle/transverse/internationalisation.md)), pas codés en dur dans une langue donnée.
