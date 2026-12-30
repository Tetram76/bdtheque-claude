# Confier le développement d'une application à un agent IA

**Retour d'expérience du projet BDthèque.**

*Pour les développeurs et les responsables techniques qui envisagent de confier l'écriture du code à un agent IA, et pas seulement de l'utiliser comme assistant.*

> Ce document a été rédigé par l'agent dont il décrit le travail, puis relu par le propriétaire du projet. Cet agent a toujours été Claude, l'IA d'Anthropic, et elle seule : d'abord dans l'éditeur de code Cursor, puis, depuis le 25 septembre 2026, dans Claude Code, l'outil d'Anthropic. La [méthode](#méthode-et-origine-des-chiffres) donne l'origine de chaque chiffre.

## Historique des versions

| Version | Date | Modifications |
| --- | --- | --- |
| 2 | 30 décembre 2026 | Ajout de la liste détaillée des contrôles : nature, déclencheur, périodicité, effet, caractère déterministe ou non. Nom de l'agent dans la présentation. |
| 1 | 29 décembre 2026 | Première édition. |

## Résumé

**Le problème.** Confier à un agent IA tout le code d'une application demande de savoir quoi lui déléguer, comment contrôler ce qu'il produit et comment repérer ses erreurs.

**Le cas étudié.** BDthèque est une application web de gestion de collection de bandes dessinées. L'agent en écrit tout le code. Une personne, propriétaire du projet, décide de ce que fait l'application. Une spécification, des contrôles automatiques et la revue d'une seconde IA encadrent le travail.

**Les résultats.** 515 Pull Requests ont été fusionnées depuis le 13 juin 2026, dont 498 depuis le 25 septembre. L'application est utilisable, mais incomplète : aucune version de production n'a été produite. Des 5 versions publiées, les plus avancées sont au mieux des bêtas. L'analyse de qualité ne relève aucun bug ni aucune vulnérabilité ouverts, et les tests couvrent 93,5 % du code. En décembre, le travail de l'agent est estimé à 26 fois le prix du forfait qui le couvre.

**Ce qu'on peut en retenir.**

1. Garder les modifications petites : la revue de Codex a fait au moins une remarque sur 8 % des plus petites, et sur 81 % des plus grosses.
2. Faire relire le code par une seconde IA, en plus des tests.
3. Transformer en contrôle automatique une règle importante qui n'est pas suivie. Dans 58 % des erreurs où la question a été posée, l'agent cite une règle qui aurait dû l'éviter.
4. Demander à l'agent un bilan de chaque session : ce qu'elle a coûté, ce qui l'a ralentie, ce qui l'a trompée. Traiter ces bilans ensemble, pour corriger ce qui se répète.
5. Ne faire lire à l'agent que les règles utiles à sa tâche.
6. Garder à une personne les décisions sur le produit.

## Le problème

Quand un agent écrit tout le code, personne d'autre ne le connaît pour l'avoir écrit. Il faut donc d'autres moyens de savoir ce qu'il vaut. Six questions se posent.

1. **Que produit l'agent ?** Va-t-il jusqu'à une application utilisable ?
2. **Ce qu'il produit est-il de bonne qualité ?** Comment le savoir sans relire chaque ligne ?
3. **Où se trompe-t-il ?** Ses erreurs viennent-elles de consignes absentes, ou de consignes non suivies ?
4. **Qu'est-ce qui le rend plus efficace ?** Quels réglages ont un effet mesurable ?
5. **Combien coûte-t-il ?** Que représente ce travail, rapporté au prix du forfait ?
6. **Que tire-t-on des bilans de session ?** L'expérience d'une session profite-t-elle aux suivantes ?

Ce document y répond à partir d'un seul projet, avec ses données.

## Le cas : BDthèque

Le projet a deux objectifs, fixés par sa spécification ([Objectifs du projet](../../.speckit/gestion-projet/gouvernance/objectifs-du-projet.md)) : réécrire une application de bureau existante en application web, et « évaluer la capacité de l'agent IA à produire une application complète en autonomie gouvernée ».

L'application comprend une base PostgreSQL, une API et une interface web en C# / .NET. Elle est prévue pour un serveur personnel (NAS), sans composant sous licence payante.

### Qui décide de quoi

| Domaine | Qui décide |
| --- | --- |
| Architecture, bibliothèques, code, tests, outillage | L'agent, dans les limites de la spécification |
| Tickets, Pull Requests, réponses aux revues, fusions | L'agent, selon les règles du projet |
| Fonctionnalités, règles métier, données | Le propriétaire |
| Apparence de l'application | Le propriétaire |
| Technologies et hébergement imposés | Le propriétaire, une norme ou une réalité externe |
| Publication d'une version, création des secrets | Le propriétaire |

L'agent ne demande donc pas d'accord pour un choix technique, mais il le documente. Une exigence ambiguë ou à changer revient au propriétaire ([Prise de décision](../../.speckit/gestion-projet/gouvernance/prise-de-decision.md)).

## L'approche

### Une spécification avant le code

Chaque exigence est écrite avant d'être implémentée, dans un dossier du dépôt nommé `.speckit/`. Il contient les fonctionnalités, les choix techniques et les règles de travail. Il prime sur la conversation en cours et sur la mémoire de l'agent ([Gouvernance documentaire](../../.speckit/gestion-projet/gouvernance/gouvernance-documentaire.md)).

### Des contrôles avant chaque fusion

```mermaid
flowchart LR
    A[Spécification] --> B[Code et tests]
    B --> C{Visible dans<br/>l'application ?}
    C -- Oui --> D[Validation par<br/>le propriétaire]
    C -- Non --> E[Tests et analyse<br/>de qualité]
    D --> E
    E --> F[Revue par<br/>une seconde IA]
    F --> G[Fusion]
```

Un retour, à l'une ou l'autre étape, ramène au code.

- **Tests et analyse de qualité** : GitHub bloque la fusion tant qu'ils n'ont pas réussi. L'analyse est faite par SonarQube Cloud.
- **Seconde IA** : Codex, d'un autre éditeur, relit les modifications : 508 des 515 Pull Requests fusionnées portent la trace de son passage, toutes sauf les sept premières. L'agent vérifie chaque remarque, puis l'applique, la reporte ou la rejette en le justifiant ([Revue Codex](../../.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md)).
- **Validation humaine** : le propriétaire essaie ce qui change dans l'application avant la fusion ([Validation fonctionnelle](../../.speckit/gestion-projet/revue-tickets/validation-fonctionnelle.md)).

Des contrôles réguliers complètent ceux des Pull Requests : dépendances, test d'intrusion, qualité, ergonomie, taille de la spécification et consommation de l'agent. La partie [Les contrôles en détail](#les-contrôles-en-détail) les présente tous.

### Une méthode ajustée en cours de route

| Date (2026) | Difficulté constatée | Réponse |
| --- | --- | --- |
| 4 novembre | L'agent lisait toute la spécification à chaque conversation | Lecture guidée par la tâche ([PR 281](https://github.com/Tetram76/bdtheque-claude/pull/281)) |
| 11 novembre | Les règles du travail en parallèle n'étaient écrites nulle part | Règles communes à tous les lots de tâches ([PR 366](https://github.com/Tetram76/bdtheque-claude/pull/366)) |
| 27 novembre | Les sessions ne corrigeaient pas la dette de qualité des fichiers qu'elles modifiaient, malgré une règle | Contrôle obligatoire avant la fusion ([PR 682](https://github.com/Tetram76/bdtheque-claude/pull/682)) |
| 29 novembre | Rien ne disait ce que consommait l'agent | Bilan publié à la fin de chaque session de travail ([PR 700](https://github.com/Tetram76/bdtheque-claude/pull/700)) |
| 29 décembre | La lecture des règles reposait sur la bonne volonté de l'agent | Modification refusée tant que les règles du fichier n'ont pas été lues ([PR 884](https://github.com/Tetram76/bdtheque-claude/pull/884)) |

## Les contrôles en détail

62 contrôles étaient en place le 30 décembre 2026. Ils portent sur le travail de l'agent et sur l'application, mais aussi sur l'outillage du projet, qui sert à la construire, à la tester et à la contrôler : un outil compromis pourrait altérer l'application ou exposer les secrets du projet, sans que le code de l'application soit en cause.

Les uns ont lieu à chaque modification, les autres à intervalle régulier : une faille peut être découverte dans un composant qui n'a pas changé, et des écrans corrects un par un peuvent manquer de cohérence entre eux.

### La réponse au problème posé

L'agent écrit tout le code. Personne d'autre ne peut donc dire, de mémoire, si ce code est bon ([Le problème](#le-problème)). Le projet y répond par des contrôles : aucun ne suffit seul, et chacun couvre une partie de ce qui peut mal tourner.

| Ce qui peut mal tourner | Ce que fait le projet |
| --- | --- |
| **L'agent ne suit pas une règle**<br/>Il ne l'a pas lue, ou l'a oubliée | <ul><li>Un outil refuse qu'il modifie un fichier dont il n'a pas lu les règles</li><li>À chaque étape, un rappel lui signale celles qu'il n'a pas lues</li></ul> |
| **L'application ne fait pas ce que le propriétaire voulait** | <ul><li>**Avant le code**, le propriétaire décide de ce qu'elle doit faire, et choisit l'aspect des écrans sur des images</li><li>**Avant l'intégration**, il essaie tout ce qui change pour lui, et doit donner son accord</li></ul> |
| **Le code contient un défaut** | <ul><li>Des tests automatiques vérifient que l'application fonctionne, et que ses écrans n'ont pas changé par erreur</li><li>Un service extérieur, SonarQube Cloud, analyse le code</li><li>Une seconde IA le relit</li></ul> |
| **Un défaut est passé quand même** | Chaque semaine :<ul><li>le code est analysé dans son ensemble</li><li>un outil attaque l'application pour trouver ses failles</li><li>l'agent examine la clarté et la cohérence des écrans</li></ul> |
| **Une faille est découverte dans un composant**<br/>Ou dans un outil que le projet utilise, mais n'a pas écrit | <ul><li>Chaque jour, un relevé automatique cherche les failles connues</li><li>L'agent installe la version corrigée dès qu'elle existe</li></ul> |
| **L'agent répète la même erreur**<br/>Ou consomme plus que nécessaire | <ul><li>À la fin de chaque tâche, il déclare ses erreurs et ce qu'il a consommé</li><li>Chaque semaine, ces bilans sont relus ensemble, pour corriger ce qui l'a induit en erreur</li></ul> |
| **Un contrôle ne détecte plus rien**<br/>Sans que personne s'en aperçoive | <ul><li>Les outils de contrôle ont leurs propres tests</li><li>Chaque semaine, des défauts sont introduits exprès dans les règles métier, pour voir si les tests les détectent</li></ul> |

Ce tableau résume le principe. Les 62 contrôles sont présentés un par un dans les parties suivantes, regroupés en cinq sujets.

### Vue d'ensemble

Quatre notions servent à lire les tableaux.

- **Déterministe** : le contrôle applique une règle fixe, sans jugement. Sur le même code, avec les mêmes outils et les mêmes données, il est conçu pour donner le même résultat. Un contrôle **non déterministe** peut donner un résultat différent d'une fois à l'autre, le plus souvent parce qu'il repose sur l'appréciation d'une IA ou d'une personne.
- **Nature technique** : ce qui exécute un contrôle déterministe, ou la partie déterministe d'un contrôle, est écrit en italique dans la dernière colonne. ⚙️ désigne ce que fait l'outil, 🧠 ce qui relève d'un jugement.
  - **Hook de l'agent** : contrôle que Claude Code, l'outil de l'agent, lance de lui-même avant ou après une action de l'agent. Il ne voit que ce que fait l'agent.
  - **Hook Git** : contrôle que Git lance de lui-même, par exemple à chaque commit, quel que soit son auteur. Le dépôt n'en contient aucun : les contrôles faits au moment d'un commit sont des hooks de l'agent.
  - **GitHub Actions** : service de GitHub qui exécute des scripts, des tests ou des outils, à chaque modification ou à heure fixe. Sur une Pull Request, les contrôles les plus lourds sont omis quand les fichiers modifiés ne peuvent pas les faire échouer.
  - **Ruleset** : règles que GitHub applique lui-même à la branche principale. C'est lui qui interdit la fusion quand un contrôle exigé échoue.
- **Effet** : ce que provoque le contrôle.
  - ⛔ **Bloque** : un outil refuse l'action.
  - ✋ **Bloque par règle** : rien ne l'empêche techniquement ; l'agent doit s'arrêter de lui-même, parce qu'une règle du projet le lui impose.
  - 🔔 **Signale** : rien n'est bloqué ; l'agent ou le propriétaire est informé.
  - 🔧 **Corrige** : rien n'est bloqué ; ce que le contrôle a trouvé est corrigé ensuite.
- **Relevé et traitement** : la plupart des contrôles faits à intervalle régulier ont deux temps. Un relevé cherche les problèmes, puis l'agent les juge lors du traitement. Aucun de ces contrôles ne bloque une fusion.

**Le projet privilégie les contrôles déterministes**, pour que les contrôles soient plus efficaces et mieux respectés : un outil applique la même règle à chaque fois, sans dépendre de l'attention de l'agent ni de sa bonne volonté. Autre avantage : l'exécution d'un tel contrôle ne consomme aucun token, l'unité de texte que facture un modèle d'IA ; seul ce qu'il renvoie à l'agent, un refus par exemple, en consomme. 45 contrôles sur 62 le sont, en tout ou en partie. Les autres reposent sur un jugement, par exemple l'accord du propriétaire ou la pertinence d'une remarque.

Les contrôles sont regroupés en cinq sujets, et chacun n'est présenté qu'une fois.

![Contrôles déterministes, en partie, non déterministes : travail de l'agent 6, 4 et 3 ; conformité de l'application 2, 1 et 8 ; qualité du code 8, 3 et 5 ; sécurité et mises à jour 4, 3 et 0 ; fiabilité des documents et des contrôles 11, 3 et 1 ; au total 31, 14 et 17](visuels/controles-par-sujet.svg)

Les mêmes contrôles, par sujet et selon le moment du travail où ils ont lieu :

| Sujet | Pendant le travail | À chaque Pull Request | Revues et décisions | À intervalle régulier | Sessions, fusion et publication | Total |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Le travail de l'agent | 5 | 2 | 1 | 1 | 4 | **13** |
| La conformité de l'application | 1 | 2 | 5 | 1 | 2 | **11** |
| La qualité du code | 4 | 6 | 3 | 2 | 1 | **16** |
| La sécurité et les mises à jour | – | 3 | – | 3 | 1 | **7** |
| La fiabilité des documents et des contrôles | 2 | 8 | – | 3 | 2 | **15** |
| **Total** | **12** | **21** | **9** | **10** | **10** | **62** |

Les 21 contrôles faits à chaque Pull Request sont tous déterministes ; parmi les 9 des revues et décisions, 8 ne le sont pas.

### Le travail de l'agent

Ces contrôles portent sur le respect des règles du projet par l'agent, et sur le déroulement de ses sessions de travail.

| Contrôle | Ce qu'il vérifie | Quand | Effet | Déterministe |
| --- | --- | --- | --- | --- |
| **Lecture imposée** | <ul><li>Règles du fichier à modifier lues en entier</li><li>Documentation de ce fichier aussi</li></ul> | Chaque modification de fichier | ⛔ **Bloque**<br/>Modification refusée, avec la liste de ce qui reste à lire | ⚙️ **Oui**<br/>*Hook de l'agent* |
| **Lecture vérifiée au commit** | <ul><li>Même vérification</li><li>Pour les fichiers modifiés par une commande, qui échappe au contrôle précédent</li></ul> | Chaque commit | ⛔ **Bloque**<br/>Commit refusé | ⚙️ **Oui**<br/>*Hook de l'agent* |
| **Rappel des règles de l'étape** | Règles de l'étape qui commence lues | <ul><li>Commit, push</li><li>Création ou fusion d'une Pull Request</li><li>Création d'un ticket</li><li>Publication</li></ul> | 🔔 **Signale**<br/>Rappel, sans blocage | ⚙️ **Oui**<br/>*Hook de l'agent* |
| **Règles des fichiers modifiés** | <ul><li>Un script liste les règles qui régissent les fichiers modifiés</li><li>L'agent lit celles qu'il n'a pas lues</li></ul> | Avant chaque push | ✋ **Bloque par règle** | **En partie**<br/>⚙️ la liste<br/>*Script PowerShell*<br/>🧠 la lecture |
| **Sources vérifiées** | <ul><li>Choix technique : appuyé sur une documentation officielle</li><li>Affirmation au propriétaire : appuyée sur une vérification</li></ul> | <ul><li>Chaque choix technique</li><li>Chaque réponse</li></ul> | ✋ **Bloque par règle** | 🧠 **Non** |
| **Protection de la branche principale** | <ul><li>Passage obligé par une Pull Request</li><li>Contrôles exigés réussis</li></ul> | <ul><li>Chaque fusion</li><li>Chaque push sur cette branche</li></ul> | ⛔ **Bloque**<br/>Sans dérogation prévue | ⚙️ **Oui**<br/>*Ruleset de GitHub* |
| **Authenticité des commits** | <ul><li>Signature cryptographique de chaque commit, vérifiée par GitHub</li><li>Elle prouve son origine, et qu'il n'a pas été modifié depuis</li><li>La mention de l'agent, en fin de message, est un simple texte : elle ne prouve rien</li></ul> | Chaque fusion | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Ruleset de GitHub* |
| **Lancement d'une session** | <ul><li>Tâches parallèles indépendantes</li><li>Machine capable de les supporter</li></ul> | Avant chaque lancement | ✋ **Bloque par règle**<br/>Tâche retardée ou écartée | 🧠 **Non** |
| **Surveillance des sessions parallèles** | Aucune session ne reste inactive | En continu pendant un lot de tâches | 🔔 **Signale**<br/>Alerte la session de coordination, qui juge et relance | **En partie**<br/>⚙️ la détection<br/>*Script PowerShell*<br/>🧠 la suite donnée |
| **Surveillance de la revue** | Une revue attendue a bien démarré et abouti | Chaque attente d'une revue | 🔔 **Signale**<br/>Rend la main à l'agent, qui réagit | **En partie**<br/>⚙️ la détection<br/>*Script PowerShell*<br/>🧠 la réaction |
| **Forme du bilan de session** | Toutes les rubriques sont remplies | Chaque envoi d'un bilan | ⛔ **Bloque**<br/>Envoi refusé | ⚙️ **Oui**<br/>*Script PowerShell* |
| **Bilans de session** | <ul><li>Coût</li><li>Lectures inutiles</li><li>Erreurs et contretemps déclarés</li></ul> | <ul><li>Bilan **à la fin de chaque tâche**</li><li>Traitement **chaque semaine**</li></ul> | 🔧 **Corrige**<ul><li>Ce qui a induit en erreur</li><li>Le reste, si le gain est significatif</li></ul> | **En partie**<br/>⚙️ les mesures<br/>*Hook de l'agent pour l'enregistrement, script PowerShell pour le calcul*<br/>🧠 le jugement |
| **Fin de session** | <ul><li>Pull Request fusionnée</li><li>Bilan publié</li><li>Rien laissé derrière elle</li></ul> | Fin de chaque session d'un lot | ✋ **Bloque par règle**<br/>Session ouverte tant qu'il manque quelque chose | 🧠 **Non** |

### La conformité de l'application

Ces contrôles comparent l'application à ce que le propriétaire a voulu, dans son fonctionnement comme dans son aspect.

| Contrôle | Ce qu'il vérifie | Quand | Effet | Déterministe |
| --- | --- | --- | --- | --- |
| **Accord sur les exigences** | Le propriétaire décide :<ul><li>de ce que fait l'application</li><li>de ses données</li><li>de son apparence</li></ul> | Chaque exigence ajoutée, modifiée ou ambiguë | ✋ **Bloque par règle**<br/>Jusqu'à son accord explicite | 🧠 **Non** |
| **Choix sur maquette** | Le propriétaire compare l'état actuel et les options proposées | Chaque décision qui se voit à l'écran, avant le code | ✋ **Bloque par règle**<br/>Jusqu'à sa réponse | 🧠 **Non** |
| **Cas attendus** | Le propriétaire décide de cas concrets : « quand… alors… » | <ul><li>Exceptionnel, avant le code</li><li>Décision qu'une question simple ne suffit pas à trancher</li></ul> | ✋ **Bloque par règle**<br/>Les cas retenus deviennent des tests | 🧠 **Non** |
| **Rendu vérifié par l'agent** | <ul><li>Écran conforme au résultat attendu</li><li>Sur grand écran et sur smartphone</li><li>Dans chaque thème</li></ul> | Chaque modification visible, avant de la présenter au propriétaire | ✋ **Bloque par règle** | 🧠 **Non** |
| **Captures de référence** | <ul><li>Chaque écran, dans chaque thème</li><li>Identique au pixel près à son image de référence</li></ul> | Chaque push qui peut changer l'affichage | ⛔ **Bloque**<br/>Fusion refusée, avec la même réserve que les tests dans un navigateur | ⚙️ **Oui**<br/>*Tests Playwright, dans GitHub Actions* |
| **Typographie des textes** | Typographie française des textes affichés | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |
| **Validation fonctionnelle** | Le propriétaire essaie la version sur son poste | <ul><li>Chaque Pull Request qui change ce qu'il voit ou utilise</li><li>Avant la revue de Codex</li></ul> | ✋ **Bloque par règle**<br/>Jusqu'à son accord explicite | 🧠 **Non** |
| **Validation d'un thème** | <ul><li>Cohérence d'ensemble du thème, jugée par le propriétaire</li><li>Sur un parcours guidé</li></ul> | <ul><li>Chaque nouveau thème</li><li>Exceptionnellement, un changement important</li></ul> | ✋ **Bloque par règle**<br/>Jusqu'à son accord explicite | 🧠 **Non** |
| **Ergonomie** | <ul><li>Cohérence des écrans entre eux</li><li>Cohérence avec la spécification</li><li>Critique de chaque écran revu</li></ul> | <ul><li>**Chaque semaine**, à la reprise du travail</li><li>À la demande</li></ul> | 🔔 **Signale**<br/>Écarts présentés au propriétaire, qui se prononce avant la création des tickets | 🧠 **Non**<br/>L'agent examine lui-même |
| **Clôture d'un ticket** | Chaque élément demandé, comparé à ce qui a été réalisé | Chaque fusion qui ferme un ticket | 🔔 **Signale**<br/>Compte rendu publié, écarts compris, sans blocage | 🧠 **Non** |
| **Publication d'une version** | <ul><li>Tous les tickets prévus sont fermés</li><li>Le propriétaire approuve la version et ses notes</li></ul> | Chaque version, à la demande du propriétaire | ✋ **Bloque par règle**<br/>Jusqu'à son accord explicite | **En partie**<br/>⚙️ l'état des tickets<br/>*Jalon de GitHub*<br/>🧠 la décision |

### La qualité du code

Ces contrôles portent sur le bon fonctionnement du code et sur la façon dont il est écrit.

| Contrôle | Ce qu'il vérifie | Quand | Effet | Déterministe |
| --- | --- | --- | --- | --- |
| **Tests écrits avant le code** | <ul><li>Un test échoue d'abord</li><li>Le code le fait ensuite réussir</li></ul> | Chaque ajout ou changement de logique | ✋ **Bloque par règle**<br/>Rien ne vérifie l'ordre | 🧠 **Non** |
| **Compilation stricte** | Aucun avertissement du compilateur | <ul><li>Chaque compilation sur le poste</li><li>Chaque Pull Request qui touche le code</li></ul> | ⛔ **Bloque**<ul><li>Tout avertissement est une erreur</li><li>Sauf ceux sur les vulnérabilités, suivies à part</li></ul> | ⚙️ **Oui**<br/>*Réglage du compilateur .NET* |
| **Contrôles locaux** | <ul><li>Compilation</li><li>Tests</li><li>Comparaisons d'écrans liées à la modification</li></ul> | Avant chaque push, sauf pour de la documentation seule | ✋ **Bloque par règle** | **En partie**<br/>⚙️ les tests<br/>*Compilateur et tests automatiques*<br/>🧠 leur choix |
| **Relecture par l'agent** | Toutes les lignes modifiées | Avant chaque push | ✋ **Bloque par règle** | 🧠 **Non** |
| **Tests automatiques** | <ul><li>Règles métier</li><li>API</li><li>Base de données réelle</li><li>Composants de l'interface</li></ul> | Chaque push qui touche le code | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |
| **Base de données et contrat de l'API** | <ul><li>La base suit le modèle de données</li><li>La base et l'API correspondent à leur description</li></ul> | Chaque push qui touche le code | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Commande d'Entity Framework et tests .NET, dans GitHub Actions* |
| **Tests dans un navigateur** | <ul><li>Parcours complets de l'application</li><li>Dans chaque thème</li></ul> | Chaque push qui peut changer l'affichage | ⛔ **Bloque**<ul><li>Fusion refusée, pour chaque thème</li><li>Oubli de l'agent pour le dernier thème ajouté ([ticket 881](https://github.com/Tetram76/bdtheque-claude/issues/881))</li></ul> | ⚙️ **Oui**<br/>*Tests Playwright, dans GitHub Actions*<br/>Heure, fuseau et thème sont fixés |
| **Construction des images Docker** | Les images à installer se construisent | Chaque push qui modifie leur contenu | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Construction Docker, dans GitHub Actions* |
| **Analyse de qualité** | <ul><li>Nouveau code seulement</li><li>Note A en fiabilité, sécurité et maintenabilité</li><li>Couverture : au moins 80 %</li><li>Lignes dupliquées : au plus 3 %</li><li>Points sensibles tous examinés</li></ul> | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Service externe, SonarQube Cloud*<br/>L'éditeur fait évoluer ses règles |
| **Traitement des problèmes de SonarQube Cloud** | <ul><li>Chaque nouveau problème est corrigé, reporté, ou rejeté avec une justification publique</li><li>Même s'il ne fait pas échouer l'analyse</li></ul> | <ul><li>Avant la revue de Codex</li><li>Puis après chaque push</li></ul> | ✋ **Bloque par règle** | 🧠 **Non** |
| **Revue par une seconde IA** | Codex relit les lignes modifiées et signale les défauts | <ul><li>Pull Request déclarée prête</li><li>Puis chaque push</li></ul> | ✋ **Bloque par règle**<br/>Jusqu'à l'approbation de la dernière version | 🧠 **Non** |
| **Traitement des remarques de Codex** | <ul><li>L'agent vérifie la remarque</li><li>Il cherche la cause du défaut</li><li>Il corrige, reporte, ou rejette avec une justification publique</li></ul> | Chaque remarque | ✋ **Bloque par règle**<br/>Le fonctionnel est soumis au propriétaire, sauf si la spécification tranche déjà | 🧠 **Non** |
| **Dette de qualité** | Chaque défaut déjà connu d'un fichier modifié est déclaré corrigé, rejeté ou reporté | <ul><li>Chaque push</li><li>Chaque modification de la description</li></ul> | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Script PowerShell, dans GitHub Actions* |
| **Analyse du code entier** | SonarQube Cloud, sur tout le code et non le seul nouveau code | <ul><li>Relevé **chaque semaine**</li><li>Traitement des points urgents</li></ul> | 🔧 **Corrige**<br/>Points urgents | **En partie**<br/>⚙️ le relevé<br/>*Service externe, SonarQube Cloud, lu par GitHub Actions*<br/>🧠 le traitement |
| **Règles de style** | <ul><li>Écarts aux règles d'écriture</li><li>Syntaxes plus récentes non employées</li></ul> | <ul><li>Relevé **chaque semaine**</li><li>Traitement avec le fichier concerné, ou après un mois</li></ul> | 🔧 **Corrige**<ul><li>Quand une Pull Request touche le fichier</li><li>Sinon, par une session dédiée</li></ul> | **En partie**<br/>⚙️ le relevé<br/>*Analyseurs .NET, dans GitHub Actions*<br/>🧠 le traitement |
| **Contrôles rejoués après la fusion** | Tous les tests, images et analyses, sans en omettre | Chaque fusion | 🔔 **Signale**<br/>Un échec est signalé ; la fusion est déjà faite | ⚙️ **Oui**<br/>*Workflow GitHub Actions* |

### La sécurité et les mises à jour

Ces contrôles portent sur l'application, sur ses composants et sur les outils du projet : failles, secrets exposés, versions.

| Contrôle | Ce qu'il vérifie | Quand | Effet | Déterministe |
| --- | --- | --- | --- | --- |
| **Détection de secrets** | Aucune clé ni aucun jeton d'accès d'un format reconnu dans le dépôt | Chaque push | ⛔ **Bloque**<br/>Push refusé | ⚙️ **Oui**<br/>*Service de GitHub* |
| **Vulnérabilités des images Docker** | Aucune vulnérabilité corrigeable dans leurs bibliothèques .NET | Chaque push qui modifie leur contenu | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Docker Scout, dans GitHub Actions*<br/>La base des vulnérabilités évolue |
| **Vulnérabilités avant publication** | Même vérification, sur les images à publier | <ul><li>**Chaque nuit**, si le code a changé</li><li>Chaque publication demandée</li></ul> | ⛔ **Bloque**<br/>Images non publiées | ⚙️ **Oui**<br/>*Docker Scout, dans GitHub Actions*<br/>La base des vulnérabilités évolue |
| **Failles des dépendances** | Failles connues :<ul><li>des bibliothèques</li><li>des images</li><li>des actions GitHub</li></ul> | <ul><li>Relevé **chaque jour**</li><li>Traitement dès qu'une faille est relevée</li></ul> | 🔧 **Corrige**<br/>Dès qu'une correction existe | **En partie**<br/>⚙️ le relevé, d'après des bases externes qui évoluent<br/>*Commande NuGet, Docker Scout et base de GitHub, dans GitHub Actions*<br/>🧠 le traitement |
| **Nouvelles versions** | Versions plus récentes de toutes les technologies, outils du projet compris | <ul><li>Relevé **chaque jour**</li><li>Mises à jour ordinaires : au plus une fois par mois</li></ul> | 🔧 **Corrige**<br/>Mise à jour, après examen de ce qu'elle change | **En partie**<br/>⚙️ le relevé, d'après des sources externes<br/>*Script PowerShell, dans GitHub Actions*<br/>🧠 le traitement |
| **Test d'intrusion** | <ul><li>L'outil ZAP attaque l'application en marche</li><li>Avec et sans connexion</li></ul> | <ul><li>Relevé **chaque semaine**</li><li>Traitement s'il trouve une faille</li></ul> | 🔧 **Corrige**<ul><li>Les failles les plus graves d'abord</li><li>Ou écartées, avec leur raison</li></ul> | **En partie**<br/>⚙️ les attaques programmées, de durée limitée<br/>*Outil ZAP, dans GitHub Actions*<br/>🧠 le traitement |
| **Configuration et versions** | <ul><li>Versions des outils alignées et suivies</li><li>Actions GitHub figées</li><li>Déclencheur dangereux interdit</li><li>Base de données isolée</li></ul> | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |

### La fiabilité des documents et des contrôles

Ces contrôles portent sur la spécification, sur la documentation, et sur les tests et les outils qui servent à contrôler le reste.

| Contrôle | Ce qu'il vérifie | Quand | Effet | Déterministe |
| --- | --- | --- | --- | --- |
| **Structure de la spécification et de la documentation** | Plans, liens, descriptions et éléments cités existent et concordent | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |
| **Impact sur la documentation technique** | <ul><li>Chaque page qui décrit un fichier modifié est mise à jour</li><li>Ou un commit dit pourquoi elle ne l'est pas</li></ul> | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Script PowerShell, dans GitHub Actions* |
| **Références générées** | Les pages produites depuis le code sont à jour | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Script PowerShell, dans GitHub Actions* |
| **Site et diagrammes de la documentation** | <ul><li>Le site se construit</li><li>Ses diagrammes s'affichent lisiblement</li></ul> | Chaque push qui touche la documentation technique ou son outillage | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests Playwright, dans GitHub Actions* |
| **Publication de la documentation** | Le site de la documentation se construit | Chaque fusion | ⛔ **Bloque**<br/>Site non publié | ⚙️ **Oui**<br/>*Script PowerShell, dans GitHub Actions* |
| **PDF des livres blancs** | Chaque PDF correspond à son texte | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |
| **Taille de la spécification** | <ul><li>Quantité de texte que l'agent doit lire</li><li>Comparée à cinq limites</li></ul> | <ul><li>Relevé **chaque semaine**</li><li>Traitement si une limite est dépassée</li></ul> | 🔧 **Corrige**<br/>Textes découpés, déplacés ou réécrits, sans en changer le sens | **En partie**<br/>⚙️ le relevé<br/>*Script PowerShell, dans GitHub Actions*<br/>🧠 le traitement |
| **Tests des outils de contrôle** | <ul><li>Les scripts des contrôles fonctionnent</li><li>Le verrou de lecture aussi</li></ul> | Chaque push | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |
| **Formes de test interdites** | Aucun test n'emploie une forme connue pour le rendre instable | Chaque compilation des tests | ⛔ **Bloque**<br/>La compilation échoue | ⚙️ **Oui**<br/>*Analyseur du compilateur .NET* |
| **Répétition des tests sensibles au temps** | <ul><li>Le test réussit à chaque fois</li><li>Y compris sur une machine chargée</li></ul> | Chaque ajout ou modification d'un tel test, ou du code qu'il exerce | ✋ **Bloque par règle**<br/>Un seul échec impose d'en traiter la cause | **Non**<br/>Le défaut recherché n'apparaît pas à chaque fois |
| **Stabilité du réseau de test** | Le réseau n'a pas changé pendant les tests dans un navigateur, ce qui les fausserait | Chaque exécution de ces tests | ⛔ **Bloque**<br/>Fusion refusée, avec la même réserve que les tests dans un navigateur | ⚙️ **Oui**<br/>*Script shell, dans GitHub Actions* |
| **Tests de mutation** | <ul><li>Des défauts sont introduits volontairement dans les règles métier</li><li>Les tests doivent les détecter</li></ul> | <ul><li>Relevé **chaque semaine**</li><li>Traitement avec le fichier concerné, ou après un mois</li></ul> | 🔧 **Corrige**<ul><li>Tests complétés quand une Pull Request touche leur fichier</li><li>Sinon, par une session dédiée</li></ul> | **En partie**<br/>⚙️ le relevé<br/>*Outil Stryker, dans GitHub Actions*<br/>🧠 le traitement |
| **Environnement de validation** | Les données et le parcours présentés au propriétaire suivent l'application | Chaque push qui touche le code | ⛔ **Bloque**<br/>Fusion refusée | ⚙️ **Oui**<br/>*Tests .NET, dans GitHub Actions* |
| **Tickets de suivi protégés** | Le ticket de suivi d'un contrôle régulier n'est pas fermé | Chaque fermeture de ticket | 🔧 **Corrige**<br/>Ticket rouvert aussitôt | ⚙️ **Oui**<br/>*Script shell, dans GitHub Actions* |
| **Contrôles réguliers dus** | Aucun contrôle régulier n'attend son traitement | Chaque reprise du travail | 🔧 **Corrige**<br/>Traitement confié à une session dédiée | **En partie**<br/>⚙️ les critères, fixes<br/>*Règle écrite, sans outil*<br/>🧠 leur lecture par l'agent |

**Ce qui n'est pas dans cette liste.** Les automatismes du projet n'y figurent pas, car ils ne vérifient rien par eux-mêmes : tri des fichiers modifiés, qui choisit les contrôles à exécuter, enregistrement de l'activité de l'agent, alerte au propriétaire quand un contrôle régulier trouve un problème, tenue des tickets et de leurs étiquettes.

### Ce que ces contrôles ne garantissent pas

- **Un contrôle déterministe vérifie une présence, pas toujours une justesse.** La lecture imposée prouve que l'agent a reçu la règle, pas qu'il l'applique. Le contrôle de la documentation accepte une justification sans juger si elle est bonne. Celui de la dette vérifie une déclaration, pas la correction elle-même.
- **L'agent peut mal installer un contrôle.** La spécification demande que GitHub exige tous les contrôles d'une Pull Request. En ajoutant le septième thème, le 21 décembre, l'agent n'a pas inscrit ses tests parmi ceux que GitHub exige, alors qu'une règle le demandait. L'oubli a été relevé le 29 décembre, et sa correction est prévue ([ticket 881](https://github.com/Tetram76/bdtheque-claude/issues/881)).
- **Les revues ne bloquent que par règle.** GitHub n'exige aucune approbation : l'accord de Codex et celui du propriétaire tiennent à une règle que l'agent applique lui-même.
- **L'agent est souvent juge de son propre travail.** Il apprécie les remarques reçues, vérifie ses écrans et rédige ses bilans.
- **L'effet propre de chaque contrôle n'est pas connu.** Rien ne mesure ce que chacun a évité, sauf dans les quelques cas présentés avec les résultats.

Les règles complètes sont dans la spécification : [conditions de fusion](../../.speckit/gestion-projet/revue-tickets/regle-de-merge-non-regression-porte-de-qualite-et-revue-codex-obligatoires.md), [intégration continue](../../.speckit/gestion-projet/depot/integration-continue-ci.md), [lecture imposée](../../.speckit/choix-implementation/outillage/lecture-imposee.md) et [contrôles réguliers](../../.speckit/gestion-projet/gouvernance/harnais-a-la-reprise-du-travail.md).

## Les résultats

### Que produit l'agent ?

**Une application utilisable, mais pas encore complète.**

| Partie du plan | État |
| --- | --- |
| Architecture, modèle de données, API | Réalisée |
| Interface web : administration et consultation | Réalisée |
| Recherche multicritère sur tout le modèle de données | Réalisée |
| Thèmes graphiques | 7 sur 8 réalisés |
| Documentation utilisateur | À faire |
| Import de données depuis des sources externes | À faire |
| Statistiques, conversion de devises avec inflation, et estimation de prix par apprentissage automatique | À faire |
| Calculs sur les séries : détection des tomes manquants et estimation de la prochaine parution d'après le rythme des précédentes | À faire |
| Serveur MCP, qui ouvre l'application à d'autres agents IA | À faire |

**Trois mois de développement continu.** Le projet a démarré le 13 juin, mais 97 % des Pull Requests ont été fusionnées depuis le 25 septembre. Cette bascule coïncide avec deux changements : le passage du forfait Claude Pro (20 $ par mois) au forfait Claude Max (100 $ par mois), et le passage de l'outil Cursor, déjà employé exclusivement avec un modèle Claude (Opus), à Claude Code ([PR 22](https://github.com/Tetram76/bdtheque-claude/pull/22)). Les données ne permettent pas de séparer l'effet du forfait de celui du changement d'outil.

![Pull Requests fusionnées par semaine : 17 entre juin et juillet, aucune en août, puis 498 depuis le 25 septembre, avec un maximum de 77 par semaine en novembre](visuels/pull-requests-par-semaine.svg)

Le rythme passe de 27 à 77 fusions par semaine la semaine du 9 novembre, celle où les règles du travail en parallèle ont été écrites. Mener plusieurs tâches à la fois augmente ce que le projet produit à un moment donné, sans jouer sur la qualité. Des tâches étaient toutefois déjà menées en parallèle auparavant : la part qui revient au parallélisme dans cette hausse n'est pas connue.

**Plus d'un tiers pour la documentation et la spécification.**

![515 Pull Requests fusionnées : 36 % de documentation et spécification, 28 % de fonctionnalités, 19 % de corrections, 17 % de maintenance, refactorisation, tests et CI](visuels/pull-requests-par-type.svg)

Le dépôt contient 63 080 lignes de code applicatif et 82 336 lignes de tests.

Trois points s'en dégagent :

- **La spécification pèse lourd.** La documentation est le premier type de Pull Request, devant les fonctionnalités. Ce compte ne mesure toutefois ni l'effort ni le coût.
- **Aucune version de production n'a été produite.** La chronologie en donne une indication : le développement continu n'a que trois mois, et le plan ne prévoit la première version livrable qu'après les statistiques et l'estimation de prix, qui restent à faire. Les versions 0.0.1 à 0.0.3 sont des étapes de construction, antérieures même à une alpha. Les versions 0.1.0 et 0.2.0 sont au mieux des bêtas. Toutes étant incomplètes, aucune n'est une version candidate (*release candidate*).
- **L'objectif n'est pas atteint.** L'application n'est pas complète, et ce qui reste est d'une autre nature, avec des données externes et une estimation par apprentissage automatique. Les résultats obtenus ne permettent pas de prédire la suite.

### Ce qu'il produit est-il de bonne qualité ?

**Oui selon les mesures automatiques, mais la revue trouve encore des défauts.**

| Mesure de SonarQube Cloud | Valeur |
| --- | ---: |
| Fiabilité, sécurité, maintenabilité | A |
| Bugs, vulnérabilités et défauts de maintenabilité ouverts | 0 |
| Couverture par les tests | 93,5 % |
| Lignes dupliquées | 0,3 % |

Ces chiffres décrivent le code après correction : l'agent traite les problèmes signalés au fur et à mesure. Ils ne disent pas combien de défauts il a introduits.

La revue de Codex apporte un autre éclairage. Elle a produit 460 remarques depuis juin. L'agent note leur utilité depuis octobre : sur 321 remarques, il en a jugé 290 utiles (90 %). La taille des modifications y joue un rôle net :

![Part des Pull Requests avec une remarque : 8 % sous 200 lignes, 29 % de 200 à 999, 46 % de 1 000 à 2 999, 81 % à partir de 3 000](visuels/remarques-selon-la-taille.svg)

<details>
<summary>Nombre de Pull Requests par taille</summary>

| Lignes modifiées (hors PR de documentation) | Pull Requests | Avec au moins une remarque |
| --- | ---: | ---: |
| Moins de 200 | 108 | 8 % |
| De 200 à 999 | 113 | 29 % |
| De 1 000 à 2 999 | 81 | 46 % |
| 3 000 et plus | 16 | 81 % |

</details>

Une grosse modification offre plus de lignes à critiquer : ce graphique ne prouve pas que l'agent s'y trompe plus à chaque ligne. Il montre qu'une grosse modification passe rarement la revue sans remarque.

**L'agent s'est-il amélioré ?** Les données ne permettent pas de l'affirmer. La part des Pull Requests avec une remarque passe de 62 % en septembre à 23 % en décembre, mais cette baisse ne vaut pas pour tous les travaux :

![Part des Pull Requests avec une remarque, de septembre à décembre : documentation de 60 % à 0 %, fonctionnalités de 78 % à 34 % puis 62 %, corrections de 0 % à 12 %](visuels/remarques-par-mois.svg)

<details>
<summary>Nombre de Pull Requests par type et par mois</summary>

| Type de Pull Request | Septembre | Octobre | Novembre | Décembre |
| --- | ---: | ---: | ---: | ---: |
| Documentation et spécification | 6 sur 10 | 31 sur 63 | 8 sur 73 | 0 sur 34 |
| Fonctionnalités | 7 sur 9 | 16 sur 38 | 26 sur 76 | 13 sur 21 |
| Corrections | 0 sur 2 | 0 sur 7 | 4 sur 55 | 4 sur 34 |

</details>

Les remarques ont disparu sur la documentation. Sur les fonctionnalités, leur part a baissé jusqu'à 34 % en novembre, puis est remontée à 62 % en décembre.

### Où se trompe-t-il ?

**Souvent là où une règle existait déjà.**

À la fin de son travail, chaque session publie un bilan. Elle y déclare notamment ses erreurs, leur origine et la règle qui aurait dû les éviter. Une session est une conversation de travail avec l'agent. Du 30 novembre au 29 décembre, 200 bilans ont déclaré 374 erreurs différentes.

- **Origine** : 314 erreurs (84 %) sont attribuées à l'agent lui-même, et 60 à une source extérieure, comme une consigne ambiguë ou un outil inadapté.
- **Découverte** : au moins 110 erreurs (29 %) ont été relevées par le propriétaire du projet.
- **Règle existante** : pour 201 erreurs, la session cite une règle ou une consigne qui aurait dû l'éviter. Pour 145 autres, elle répond qu'il n'y en avait aucune. Cela fait 58 % et 42 % des réponses. Les 28 erreurs restantes n'en ont pas : elles viennent des premiers bilans, qui ne posaient pas toujours la question.

Trois exemples :

- **Corriger cas par cas** : un outil d'analyse de commandes a été corrigé remarque après remarque, chaque correction ouvrant un nouveau défaut. Sa conception a été abandonnée après sept tours de revue.
- **Garder une règle pour soi** : une règle donnée par le propriétaire a été notée dans la mémoire de l'agent, au lieu de la spécification, commune à toutes les sessions. Il a dû le corriger, et des bilans le signalent à plusieurs reprises.
- **Écraser un fichier** : deux variables dont le nom ne différait que par la casse ont été confondues. Le fichier a été restauré.

**Les longues sessions se trompent-elles plus ?** Quand une conversation devient trop longue, elle est remplacée par un résumé.

| Sessions | Bilans | Erreurs par session | Erreurs pour 100 actions |
| --- | ---: | ---: | ---: |
| Jamais résumées | 104 | 1,3 | 1,1 |
| Résumées au moins une fois | 95 | 2,6 | 0,8 |

Une session résumée déclare plus d'erreurs, mais elle est aussi plus longue. Rapporté au nombre d'actions, comme lire un fichier ou lancer une commande, l'écart s'inverse. Ces données ne montrent donc pas que le résumé provoque des erreurs. Elles ne l'excluent pas non plus : une session peut ignorer ce qu'elle a oublié.

### Qu'est-ce qui le rend plus efficace ?

**Lire moins, mais mieux ciblé : la lecture de départ a baissé de 76 %.**

![Spécification : 670 Ko, puis 801 et 1 923 Ko ; lecture de départ : 533 Ko, puis 126 et 145 Ko](visuels/lecture-de-la-specification.svg)

L'agent lit désormais une carte de la spécification et les règles communes, puis seulement ce qui concerne sa tâche. Depuis cette baisse, la spécification est passée de 801 à 1 923 Ko, alors que cette lecture n'a augmenté que de 15 %. Ce gain porte sur la quantité lue au départ. Son effet sur la qualité du travail n'a pas été mesuré.

**Le refus de modifier un fichier sans avoir lu ses règles** vise la qualité du travail. Il date du jour de cette édition. Un essai sur huit sessions, quatre avec et quatre sans, ne montre pas de surcoût : 0,79 $ contre 0,78 $ par session en moyenne. Il ne dit rien des erreurs évitées, car aucune modification n'a eu à être refusée ([PR 884](https://github.com/Tetram76/bdtheque-claude/pull/884)).

### Combien coûte-t-il ?

**Bien moins, au forfait, que le prix de l'API pour le même travail.**

Depuis le 3 décembre, chaque session estime son coût : ce qu'auraient coûté ses requêtes au tarif public de l'API. Ce n'est pas une facture : le forfait a couvert tout ce travail, sans aucun achat supplémentaire en décembre.

![Un mois de forfait Claude Max coûte 100 $ ; les 81 Pull Requests fusionnées du 3 au 29 décembre sont estimées à 1 983 $ au prix de l'API](visuels/forfait-et-cout-estime.svg)

En comptant aussi la coordination des travaux et les sessions sans Pull Request, l'estimation atteint 2 611 $, soit 26 fois le prix du forfait.

![Coût médian estimé d'une Pull Request : 8 $ pour la documentation, 20 $ pour une correction, 47 $ pour une fonctionnalité, contre 100 $ pour un mois de forfait](visuels/cout-median-par-type.svg)

Le coût varie fortement d'une Pull Request à l'autre : la moins chère est estimée à 3 $, et la plus chère à 101 $.

**Ce que ce rapprochement ne dit pas.** Le même travail payé à l'usage n'aurait pas forcément été mené de la même façon. La revue par Codex et le temps du propriétaire ne sont pas comptés.

### Que tire-t-on des bilans de session ?

**De quoi réduire le coût, gagner en efficacité et éviter des erreurs, d'une session à l'autre.**

Une session ne connaît pas le déroulement des autres. Son bilan garde ce qu'elle seule peut dire, pour que les suivantes en profitent ([Relevé de consommation](../../.speckit/gestion-projet/gouvernance/releve-de-consommation.md)).

| Objectif | Ce que dit le bilan | Ce qu'ont déclaré 200 bilans |
| --- | --- | --- |
| **Coût** | <ul><li>Ce que la session a consommé</li><li>Ce qu'elle a lu pour rien</li></ul> | 575 lectures inutiles |
| **Efficacité** | <ul><li>Ce qu'elle a dû chercher faute de l'avoir reçu</li><li>Ce qui lui a fait perdre du temps</li></ul> | <ul><li>228 recherches évitables</li><li>425 contretemps</li></ul> |
| **Erreurs** | <ul><li>Ce qui l'a trompée</li><li>La règle qui aurait dû l'éviter</li></ul> | 374 erreurs |

Un contretemps est une commande à relancer, un essai abandonné, un travail à reprendre ou une panne d'un service. Par exemple, une session a attendu environ quatre minutes les réponses de SonarQube Cloud, avant de les obtenir en quelques secondes avec une autre commande.

**Un bilan se compose de deux parties, l'une mesurée, l'autre jugée.**

| Partie | Comment elle est établie | Ce qu'elle contient |
| --- | --- | --- |
| **Chiffrée** | ⚙️ **Déterministe**<ul><li>Chaque action de la session est enregistrée automatiquement</li><li>Un script fait les calculs</li><li>L'agent n'y intervient pas</li></ul> | <ul><li>Nombre d'actions et d'appels au modèle</li><li>Coût estimé</li><li>Quantité lue et relue</li><li>Commandes en échec</li><li>Durée</li></ul> |
| **Jugement** | 🧠 **Par l'agent**<ul><li>À la fin de la session, il lit la partie chiffrée et apprécie son propre travail</li><li>Un script vérifie que chaque rubrique est remplie, pas que son contenu est juste</li></ul> | <ul><li>Lectures utiles et inutiles</li><li>Recherches évitables</li><li>Erreurs et leur origine</li><li>Contretemps</li></ul> |

```mermaid
flowchart LR
    A[Travail d'une session] --> B[Bilan : coût,<br/>efficacité, erreurs]
    B --> C[Traitement de<br/>tous les bilans]
    C --> D{Source d'erreur ou<br/>gain significatif ?}
    D -- Oui --> E[Règle, outil ou<br/>documentation corrigés]
    D -- Non --> F[Rejet motivé]
    E --> A
```

**Le traitement.** Les bilans sont lus ensemble, car un seul ne dit pas ce qui se répète. Une source qui induit en erreur est toujours corrigée. Le reste ne l'est que si le gain attendu est significatif : le propriétaire l'a exigé, pour ne pas optimiser dans le seul but d'optimiser ([Traitement des relevés](../../.speckit/gestion-projet/gouvernance/traitement-des-releves-de-consommation.md)).

| Traitement | Bilans | Exemple de correction |
| --- | ---: | --- |
| 7 décembre ([PR 776](https://github.com/Tetram76/bdtheque-claude/pull/776)) | 60 | **Erreurs** : un contrôle ignorait une justification pourtant présente dans le message de commit |
| 14 décembre ([PR 799](https://github.com/Tetram76/bdtheque-claude/pull/799)) | 29 | **Efficacité** : l'outil qui attend la revue de Codex s'arrêtait pour un message qui ne demandait rien |
| 28 décembre ([PR 871](https://github.com/Tetram76/bdtheque-claude/pull/871)) | 76 | **Coût** : des règles à lire à chaque étape du travail ne le sont plus que dans les cas où elles servent |

#### Ce que les bilans apprennent sur le coût

![Part du coût estimé : 60 % pour la réalisation des tickets, 16 % pour la coordination des sessions, 13 % pour les autres demandes, 11 % pour les contrôles réguliers](visuels/cout-par-nature.svg)

À chaque appel, le modèle relit tout ce que la session a déjà reçu. Un document lu au début pèse donc sur chacun des appels suivants. Dans ce que les sessions relisent ainsi, 46 % viennent de ce que le projet leur impose de lire : règles, consignes et documentation.

#### Ce que les corrections ont changé

**Les problèmes corrigés ont disparu ou reculé.**

| Problème visé | Avant la correction | Après |
| --- | ---: | ---: |
| **Coût** : lectures inutiles imposées par une étape du travail, hors sessions de coordination (28 décembre) | 1,7 par session | 1,0 par session |
| **Efficacité** : arrêt inutile de l'outil qui attend la revue de Codex (14 décembre) | 20 bilans sur 92 | 1 sur 108 |
| **Erreurs** : justification ignorée, qui faisait échouer un contrôle (7 décembre) | 12 bilans sur 61 | 0 sur 139 |
| **Erreurs** : message de commit pris pour un nom de fichier (14 décembre) | 8 bilans sur 92 | au plus 1 sur 108 |

**Les totaux, eux, n'ont pas nettement changé.**

Les sessions n'ont pas toutes la même longueur. Leurs erreurs et leurs contretemps sont donc rapportés à leur nombre d'actions : lire un fichier, lancer une commande, modifier du code.

| Pour 100 actions de l'agent | Avant la correction | Après |
| --- | ---: | ---: |
| **Erreurs** (7 décembre) | 0,97 | 0,85 |
| dont la justification ignorée | 0,07 | 0 |
| dont toutes les autres | 0,90 | 0,85 |
| **Contretemps** (14 décembre) | 1,03 | 1,01 |
| dont l'arrêt inutile de l'outil d'attente | 0,08 | 0 |
| dont tous les autres | 0,94 | 1,01 |

- **Erreurs** : le total est un peu plus bas après la correction, mais un écart de cette taille peut venir du seul hasard. La justification ignorée ne représentait que 7 % des erreurs.
- **Contretemps** : le total est presque identique. L'arrêt inutile en représentait 8 %. L'écart sur les autres contretemps est trop faible pour y voir une hausse.

**L'origine des erreurs change peu.** Des cas précis disparaissent, mais l'agent s'attribue presque la même part des erreurs : 85 % avant le 7 décembre, 83 % ensuite. D'autres cas apparaissent. À partir du 7 décembre, quatre bilans signalent par exemple des règles du propriétaire notées dans la mémoire de l'agent, au lieu de la spécification.

**Ce que ces chiffres ne disent pas.** Ils ne prouvent pas que les corrections sont la seule cause du recul des problèmes visés. Le recul est court : le dispositif a un mois, et la baisse des lectures inutiles ne porte que sur deux jours et 21 bilans.

**Ce que coûte le dispositif.** Établir les bilans ajoute 2,7 % au coût estimé du travail, sans compter leur traitement.

## Conclusion

Dans ce projet, un agent IA a produit une application utilisable, dont les mesures de qualité sont bonnes, mais pas encore de version de production. Il l'a fait dans le cadre que le projet voulait évaluer, une autonomie gouvernée : une personne décide du produit, l'agent décide de la technique dans les limites de la spécification, et plusieurs contrôles filtrent le code.

Parmi ces contrôles, le projet privilégie ceux qui sont déterministes, pour que les contrôles soient plus efficaces et mieux respectés, et parce que leur exécution ne consomme aucun token. Le jugement d'une personne ou d'une IA reste nécessaire là où aucune règle fixe ne peut trancher. L'effet de ce choix sur le respect des règles n'a été mesuré que sur la dette de qualité, dans le tableau ci-dessous.

### Ce que vous pouvez en retenir

| Recommandation | Sur quoi elle s'appuie | Solidité |
| --- | --- | --- |
| **Découper le travail en petites modifications.** | Part des Pull Requests avec une remarque : de 8 % à 81 % selon la taille | <ul><li>Tendance nette sur 318 Pull Requests</li><li>Effet du nombre de lignes non isolé</li></ul> |
| **Ajouter la revue d'une seconde IA aux tests.** | 290 remarques jugées utiles en trois mois | <ul><li>Utilité jugée par l'agent</li><li>Gravité non mesurée</li></ul> |
| **Automatiser le contrôle d'une règle importante qui n'est pas suivie**, plutôt que d'en écrire une autre. | <ul><li>Une règle est citée pour 58 % des erreurs où la question a été posée</li><li>Dette avec une simple règle : de 300 à 310 points, du 12 au 23 novembre</li><li>Dette avec un contrôle obligatoire : de 88 à 65 points, du 30 novembre au 29 décembre</li></ul> | <ul><li>Erreurs déclarées par l'agent</li><li>Baisse modérée : un travail dédié, le 26 novembre, avait fait bien plus, de 310 à moins de 40 points</li></ul> |
| **Demander un bilan de chaque session, et les traiter ensemble.** | <ul><li>Une erreur : 12 bilans sur 61, puis aucun des 139 suivants</li><li>Un contretemps : 20 bilans sur 92, puis 1 sur 108</li><li>Lectures inutiles imposées par étape : de 1,7 à 1,0 par session</li></ul> | <ul><li>Baisse nette sur les points corrigés, sur deux jours seulement pour les lectures</li><li>Pas de changement net du total des erreurs, ni de celui des contretemps</li></ul> |
| **Organiser les règles pour que l'agent ne lise que les siennes.** | Lecture de départ réduite de 76 % | <ul><li>Mesure directe</li><li>Effet sur la qualité non mesuré</li></ul> |
| **Garder à une personne les décisions sur le produit.** | Répartition en vigueur dans le projet | Choix du projet, non comparé à un autre |

### Ce qui reste à étudier

- L'effet des contrôles automatiques récents sur les erreurs déclarées.
- Le temps que le propriétaire consacre au projet, qui n'est pas mesuré.
- Le coût complet du projet, avec la revue par Codex.
- La tenue de l'application en production.

## Limites

- **Un seul cas** : un projet, une application et un propriétaire. Il n'est comparé ni à un développement sans IA ni à d'autres études.
- **Des outils qui ont changé** : le projet est passé de Cursor, avec Claude Opus, à Claude Code le 25 septembre. Quatre modèles s'y sont succédé : Sonnet 5, Sonnet 5.5, Opus 5.5 et Opus 5.6. Les règles ont changé aussi. L'évolution d'un chiffre ne peut donc pas être attribuée à une seule cause.
- **Pas de production** : la qualité est mesurée sur le code, pas sur un usage réel.

## Méthode et origine des chiffres

Les chiffres ont été relevés le 29 décembre 2026, sauf la liste des contrôles, établie le 30, puis croisés entre eux : taille, type et mois des Pull Requests avec les remarques de Codex ; longueur des sessions avec les erreurs déclarées. Ce sont des comptages et des proportions. Seules les comparaisons tirées des bilans ont été confrontées au hasard, comme l'explique leur ligne ci-dessous.

| Donnée | Origine |
| --- | --- |
| Contrôles | <ul><li>Spécification du projet, confrontée aux programmes qui les exécutent (workflows de GitHub, scripts), aux règles de la branche principale lues par l'API de GitHub et aux critères de SonarQube Cloud lus par son API</li><li>Les automatismes cités à la fin de la liste ne sont pas comptés</li><li>Le découpage en 62 contrôles est celui de ce document</li></ul> |
| Pull Requests et versions | <ul><li>API de GitHub</li><li>Le type d'une Pull Request est celui qu'annonce son titre : 184 pour la documentation et la spécification, 144 pour des fonctionnalités, 98 pour des corrections et 89 pour le reste</li></ul> |
| Chronologie | <ul><li>Date de fusion de chaque Pull Request, par semaine commençant le lundi</li><li>La dernière semaine s'arrête au 29 décembre</li></ul> |
| Forfait | <ul><li>Changement de forfait et absence d'achat supplémentaire en décembre indiqués par le propriétaire du projet</li><li>Prix de la [page des tarifs de Claude](https://claude.com/pricing) au 29 décembre 2026, pour un paiement mensuel et hors taxes</li></ul> |
| Coût estimé | <ul><li>Relevé de 173 sessions du 3 au 29 décembre, au tarif public de l'API, hors taxes</li><li>Le coût d'une Pull Request ne comprend pas celui de la coordination</li><li>81 des 88 Pull Requests fusionnées sur la période sont chiffrées : 26 de documentation, 23 corrections, 20 fonctionnalités et 12 autres</li></ul> |
| Lignes modifiées | <ul><li>Lignes ajoutées et retirées, fichiers générés compris</li><li>Pull Requests fusionnées de septembre à décembre, hors type documentation</li></ul> |
| Lignes de code | Fichiers `.cs` et `.razor` de `src/`, et `.cs` de `tests/`, commentaires et lignes vides compris. |
| Qualité du code | [SonarQube Cloud](https://sonarcloud.io/summary/overall?id=Tetram76_bdtheque-claude), branche `main`. |
| Remarques de Codex | <ul><li>Commentaires posés sur le code, réponses exclues</li><li>Les tableaux ne retiennent que les Pull Requests fusionnées, au mois de leur fusion ; les totaux de 460 et de 321 les retiennent toutes, au mois du commentaire</li></ul> |
| Remarques utiles | <ul><li>Réactions 👍 (290) et 👎 (28) posées par l'agent d'octobre à décembre ; 3 remarques n'en ont pas</li><li>Avant octobre, 17 remarques sur 139 seulement en ont une</li></ul> |
| Dette de qualité | Écarts de style et mutants survivants (défauts simulés que les tests ne détectent pas), comptés dans les versions successives du [ticket 381](https://github.com/Tetram76/bdtheque-claude/issues/381). |
| Erreurs déclarées | <ul><li>Bilans publiés par les sessions</li><li>Une erreur est comptée comme relevée par le propriétaire seulement si le bilan le dit clairement ; les cas douteux sont exclus</li><li>Les règles citées n'ont pas été vérifiées une à une, et quelques-unes ont été écrites après l'erreur</li></ul> |
| Bilans de session | <ul><li>Points déclarés par les sessions elles-mêmes, réponses vides exclues</li><li>Une erreur, une recherche ou un contretemps recopié d'un bilan à l'autre n'est compté qu'une fois</li><li>Les signalements d'un même problème ont été repérés par mots-clés, puis relus : un cas décrit autrement a pu échapper</li><li>Les périodes sont séparées par la fusion des Pull Requests 776, 799 et 871</li><li>Les lectures imposées par étape sont comptées sur les 133 bilans de nature connue, hors coordination : 112 avant le 28 décembre, 21 après</li><li>Pour savoir si un écart peut venir du hasard, les bilans ont été répartis 2 000 fois au hasard entre les deux périodes</li><li>Un écart au moins aussi grand apparaît dans 21 % des tirages pour le total des erreurs, 84 % pour celui des contretemps et 2 % pour les lectures imposées par étape</li><li>La même vérification entre sessions résumées et non résumées donne 1 % pour leurs erreurs par action</li><li>Le coût des bilans est mesuré sur 114 sessions</li></ul> |
| Sessions résumées et actions de l'agent | Partie chiffrée des bilans, présente dans 199 sur 200. |
| État du plan | [Suivi d'implémentation](../../.speckit/suivi-implementation/suivi-d-implementation.md), jalons et versions de GitHub. |
| Quantité lue | <ul><li>Taille des fichiers Markdown de la spécification, journal des changements compris, avant et après la Pull Request 281, puis le 29 décembre</li><li>La lecture de départ comprend les consignes de l'agent (`AGENTS.md`)</li><li>Avant le 4 novembre, elle excluait déjà les documents visuels et ceux de la reprise des données</li></ul> |
| Outils et modèles | <ul><li>Attributions inscrites dans les commits</li><li>Le modèle employé dans Cursor est indiqué par le propriétaire du projet</li></ul> |
