---
type: Règle métier
title: 'Genres et univers d''un album'
description: 'Genres et univers auxquels un album est rattaché : union des siens et de ceux de sa série.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-03T16:20:00Z }
---

# Genres et univers d'un album

Les genres et univers auxquels un album est rattaché dépendent de sa série. Un album ou une série n'affiche rien : c'est sa fiche qui présente ses genres et univers (décision de l'utilisateur, #736). Un album est **rattaché** à ses genres et univers, qui ne sont jamais dits « affichés » ([Glossaire des entités](../../modele-metier/glossaire-des-entites.md)). La même règle s'applique aux deux :

- **Album dans une série** : il est rattaché à l'**union sans doublons** de ses propres valeurs et de celles de la série.
- **Album sans série** : il n'est rattaché qu'à ses propres valeurs.

Les genres et univers sont optionnels sur l'album comme sur la série.
