---
type: Gouvernance
title: 'Mise à jour du .speckit'
description: 'Information de l''utilisateur consignée sans attendre dans le concept concerné, jamais dans la seule mémoire de l''agent ; le sens, pas les mots : comprendre la règle avant de l''écrire, la revoir en entier à chaque précision, sans rien perdre de son sens ; à lire avant toute modification du .speckit.'
tags: [socle]
applies_to:
  - '.speckit/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T09:35:37Z }
---

# Mise à jour du .speckit

Mettre à jour le concept concerné **immédiatement et sans attendre** dès que l'utilisateur fournit une exigence, une contrainte, une règle ou toute information relevant du périmètre d'un des concepts. Ne jamais laisser une information pertinente uniquement dans le fil de conversation, ni dans la mémoire de l'agent, qui ne fait jamais office de source de vérité ([Gouvernance documentaire](gouvernance-documentaire.md)).

**Le sens, pas les mots** (exigence de l'utilisateur, maintes fois répétée) : ce que l'agent consigne, dans le `.speckit/` comme dans une *rule*, un *skill* ou une mémoire, se juge à une seule chose : un agent qui le lit, sans connaître la conversation, fait ce que l'utilisateur veut.

- **Comprendre d'abord** : avant d'écrire, l'agent sait ce que l'utilisateur veut obtenir, pourquoi, et ce que cela change dans le travail. S'il ne peut pas l'expliquer, il n'a pas compris : il pose la question.
- **Choisir ensuite les mots qui le disent le mieux** : ceux de l'utilisateur quand ils énoncent bien la règle, d'autres quand ils tiennent à la conversation ou n'en montrent qu'une partie. Reprendre une phrase ne dispense jamais de l'avoir comprise.
- **Une précision fait revoir toute la règle** : l'agent se demande ce qu'elle change à ce qu'il avait compris, puis reprend le passage entier pour qu'il reste juste et cohérent.
- **Le sens reste entier** : degré, certitude, portée, exceptions, force de l'exigence et sens exact des termes précis. Si l'agent voit une bonne raison d'élargir ou d'affaiblir la règle, il la soumet à l'utilisateur, qui décide.
