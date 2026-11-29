---
type: Gouvernance
title: 'Rédaction de la documentation technique'
description: 'Ce qu''affirme la documentation technique de docs/tech, sa profondeur, sa rédaction et ses diagrammes ; à lire pour écrire ou modifier une page de docs/tech.'
applies_to:
  - 'docs/tech/**'
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T16:00:00Z }
---

# Rédaction de la documentation technique

Ce concept porte les règles d'écriture des pages de `docs/tech/`. Ce qu'est la documentation technique, comment elle se consulte et quand elle se met à jour est dans [Documentation technique](documentation-technique.md), au socle.

## Ce qu'elle affirme

- **Le réel, vérifié** : chaque affirmation correspond au code, aux tests et à la configuration présents, vérifiée à son écriture et à chaque mise à jour ; un fait présenté comme avéré n'est jamais « non vérifié ».
- **Rien de ce qui n'existe pas** : la documentation ne décrit, ni ne mentionne, rien que le code ne réalise, même annoncé comme prévu : ce que le `.speckit/` prévoit sans qu'il soit réalisé n'y entre qu'avec sa réalisation, par la Pull Request qui le réalise (exigence de l'utilisateur).
- **Un état, pas un historique** : comme un document de référence du `.speckit/`, une page décrit l'état actuel ; un passage devenu faux est corrigé ou retiré.
- **Divergence avec le code analysée, jamais recopiée** : un écart entre la documentation et le code est examiné ; si le code contrevient au `.speckit/`, c'est le code qui est corrigé, ou la spécification qui évolue selon [Prise de décision](prise-de-decision.md), jamais la documentation qui s'aligne sur un code incorrect.

## Profondeur

- **Vue d'ensemble, toujours** : contexte, conteneurs et composants, responsabilités, échanges, frontières de sécurité, déploiement.
- **Mécanismes, selon leur valeur** : ce qui traverse plusieurs composants, et ce qui est critique (sécurité, persistance, erreurs, migrations…), quand il est réellement présent.
- **Détail interne, par exception** : un algorithme délicat, une concurrence, un invariant critique, un comportement que le code ne laisse pas deviner.
- **Critère d'arrêt** : une page cesse de s'approfondir là où le code, les tests ou une référence générée donnent l'information facilement et sûrement. Ni classe par classe, ni méthode par méthode, ni opération courante ; aucun quota de pages ni de diagrammes. Une page devenue inutile après un refactoring est simplifiée ou retirée.

## Rédaction

La documentation technique s'adresse **d'abord à un lecteur humain**, le développeur qui découvre le projet ou le maintient. Qu'un agent s'en serve aussi pour limiter sa lecture du code n'en change ni le ton ni la forme (exigence de l'utilisateur).

- **De vraies phrases** : le texte est rédigé en phrases complètes, avec leurs verbes et leurs articles, reliées par les mots qui disent leur rapport (cause, conséquence, condition, succession). Le style télégraphique est proscrit : suites de groupes nominaux, mot-clé en gras suivi d'un fragment, deux-points enchaînés, information essentielle reléguée entre parenthèses. Listes et tableaux restent admis pour ce qui est réellement une énumération ou une comparaison, et chacun de leurs éléments se lit lui-même comme une phrase (exigence de l'utilisateur).
- **Un minimum d'explication** : sans tourner au cours ni au tutoriel, une page donne au lecteur ce qu'il lui faut pour la comprendre sans ouvrir le code : à quoi sert le mécanisme et quel problème il résout, comment ses éléments s'enchaînent, ce que signifie un terme technique ou propre au projet à sa première occurrence, et ce qui se passe dans les cas qui comptent. Une énumération de noms de classes ou de fichiers ne tient pas lieu d'explication : elle désigne où lire le code, une fois le mécanisme compris (exigence de l'utilisateur).

## Diagrammes

La documentation est **visuelle par construction** : un schéma fait saisir une vue ou un mécanisme plus vite que le texte équivalent, que le texte complète (rôles, invariants, exceptions, renvois, points d'entrée).

- **Écrits en texte, versionnés**, rendus de façon reproductible, sans éditeur graphique ni service distant.
- **Une question par diagramme**, énoncée en phrase par le texte qui l'introduit, avec sa nature : *généré* depuis une source qui fait autorité (préféré dès que la génération est fiable), ou *interprétatif*, tenu à la main, dont le rendu valide la forme, jamais la fidélité au code.
- **Une seule nature d'information par diagramme** : un diagramme ne mêle pas des informations de natures différentes, comme la topologie des conteneurs et le parcours d'une requête, ou les actions de l'utilisateur, les appels entre composants et les effets en base. Un sujet qui les réunit se présente en plusieurs diagrammes, un par nature (exigence de l'utilisateur).
- **Lisible** : intitulés explicites, relations compréhensibles ; découpé quand il ne l'est plus. Le rendu de chaque diagramme est vérifié, pas seulement sa syntaxe, et l'agent inspecte lui-même le rendu de ceux qu'il crée ou modifie ([Rendu vérifié par l'agent](rendu-verifie-par-l-agent.md)).
