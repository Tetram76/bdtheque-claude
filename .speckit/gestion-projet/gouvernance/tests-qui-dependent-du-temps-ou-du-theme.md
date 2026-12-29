---
type: Gouvernance
title: 'Tests qui dépendent du temps ou du thème'
description: 'Test dont le résultat dépend du temps, validé sur plusieurs exécutions sous charge ; test dont le résultat peut dépendre du thème, qui impose le sien et s''exécute dans chaque thème proposé ; à lire pour tout test ajouté ou modifié, ou dont le code exercé change.'
applies_to:
  - 'tests/**/*.cs'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T10:05:43Z }
---

# Tests qui dépendent du temps ou du thème

Règles de non-régression d'[Écriture du code](ecriture-du-code.md#tests), pour les tests dont le résultat peut varier d'une exécution à l'autre.

- **Tests qui ont un facteur temps, validés sur plusieurs exécutions** : un test dont le résultat dépend du temps (attente d'un rendu, d'un traitement asynchrone, d'un délai ou d'une horloge, navigateur, conteneur, réseau) peut passer une fois et échouer la suivante, selon l'ordre dans lequel les choses se produisent. Un tel test, ajouté ou modifié, ou dont le code exercé change, n'est donc tenu pour bon qu'après avoir réussi sur **plusieurs exécutions** successives, dont certaines sous une charge comparable à celle du CI (suites lancées en parallèle), avant le push qui le porte : une seule réussite ne prouve pas l'absence d'un problème de synchronisation. Un seul échec sur ces exécutions est un problème de synchronisation, traité à sa cause (ci-dessus, « La cause de fond, toujours »), jamais par une attente allongée (exigence de l'utilisateur).
- **Tests indépendants du thème tiré au hasard, exécutés dans chaque thème** : l'application tire au hasard le thème d'une visite ([Design et charte graphique](../../fonctionnel/design-et-charte-graphique.md)) ; un test qui la laisse choisir s'exécute dans un thème différent d'une exécution à l'autre, et réussit ou échoue selon le tirage. Aucun test ne dépend donc de ce tirage : un test dont le résultat peut dépendre du thème, ce qui est le cas de tout test qui exerce une page dans un navigateur, **impose** le thème de sa page et s'exécute dans **chaque thème proposé** (exigence de l'utilisateur). Le mécanisme qui impose le thème est admis dans les tests et dans l'environnement de validation, où il peut être celui par lequel l'utilisateur choisit le thème qu'il valide, sans l'être obligatoirement ; il n'est **jamais** présent dans l'application de production, où le thème reste tiré au hasard (exigence de l'utilisateur).
