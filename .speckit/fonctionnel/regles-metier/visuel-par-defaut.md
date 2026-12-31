---
type: Règle métier
title: 'Visuel par défaut'
description: 'Visuel générique pour toute édition sans couverture, en hauteur, ou en largeur pour une édition à l''italienne.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T08:47:00Z }
---

# Visuel par défaut

Règle globale : **toute représentation visuelle** d'une édition **sans couverture** utilise un **visuel générique par défaut** à la place de sa couverture.

**Forme** (décision de l'utilisateur, #830) : le visuel générique a la forme de la couverture qu'il remplace. Celui d'une édition **à l'italienne** (`Orientation`, [Édition](../../modele-metier/edition.md)) a la forme d'une couverture **horizontale** ; celui de toute autre édition, d'orientation non renseignée comprise, la forme **verticale**. La règle vaut partout où il représente une édition : listes, fiches, page d'accueil et administration, dans tous les thèmes. Une couverture réelle garde ses propres proportions.

Un album sans couverture est représenté par le visuel générique de l'une de ses éditions, qui en donne la forme ([Couverture d'un album](couverture-d-un-album.md)).
