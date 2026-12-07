---
type: Gouvernance
title: 'Mise à jour du .speckit'
description: 'Information de l''utilisateur consignée sans attendre dans le concept concerné, jamais dans la seule mémoire de l''agent ; le sens, pas la formulation : mots au sens exact, subtilités conservées, reformulation soumise à l''utilisateur.'
tags: [socle]
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-07T19:45:00Z }
---

# Mise à jour du .speckit

Mettre à jour le concept concerné **immédiatement et sans attendre** dès que l'utilisateur fournit une exigence, une contrainte, une règle ou toute information relevant du périmètre d'un des concepts. Ne jamais laisser une information pertinente uniquement dans le fil de conversation, ni dans la mémoire de l'agent, qui ne fait jamais office de source de vérité ([Gouvernance documentaire](gouvernance-documentaire.md)).

**Le sens, pas la formulation** (exigence de l'utilisateur) : l'utilisateur emploie des mots, des termes et des expressions précis, au sens précis, que l'agent retient exactement, sans l'élargir à un sens voisin (un mot qui désigne une couleur ne désigne pas aussi la couleur d'à côté). Ses phrases s'adressent toutefois à l'agent, dans la conversation, et non au document qui en garde la trace. Ce que l'agent consigne, dans le `.speckit/` comme dans une *rule*, un *skill* ou une mémoire, est donc le sens de ce que l'utilisateur a exprimé, les idées, les concepts et les règles qu'il porte, **sans perdre aucune des subtilités des mots et des expressions employés** :

- chaque mot, terme ou expression qui porte le sens garde son sens exact dans le document : celui que l'utilisateur a employé, ou un équivalent de sens strictement identique, jamais un équivalent approchant, plus large ou plus faible (un objectif n'est pas un objet) ;
- chaque subtilité est conservée, quelle qu'elle soit (ex. le degré, la certitude ou la portée : « à peu près », « pas forcément », « tous ») : rien n'est retranché, généralisé, durci ni affaibli ;
- **soumis à l'utilisateur avant de reformuler** : l'agent est là pour aider l'utilisateur, pas seulement pour transcrire ce qu'il dit. Avant de reformuler, il lui soumet donc surtout toute **raison pertinente** qu'il voit d'élargir ou d'affaiblir ce que l'utilisateur a dit, en la lui proposant avec cette raison ; et, de même, tout doute sur le sens de ce qu'il a dit, pour précision. Rien n'est élargi ni affaibli sans la décision de l'utilisateur ;
- seule la formulation adressée à l'agent n'est pas reproduite : tournures de conversation, première personne, exclamations, citation entre guillemets. Ce qu'elle exprime n'est pas perdu pour autant : la force d'une exigence que marquent une exclamation ou une insistance est rendue par les mots du document (ex. « toujours », « jamais », « sans exception »). La mention « exigence de l'utilisateur », ou « décision de l'utilisateur », suffit à dire d'où vient une règle.
