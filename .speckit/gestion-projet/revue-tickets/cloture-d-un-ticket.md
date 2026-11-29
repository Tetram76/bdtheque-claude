---
type: Gouvernance
title: 'Clôture d''un ticket'
description: 'Commentaire de clôture d''un ticket fermé par la fusion de sa Pull Request, élément par élément, puis verrouillage « Resolved » ; à lire pour fusionner une Pull Request qui ferme un ticket.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T16:00:00Z }
---

# Clôture d'un ticket

Règles de [Suivi par tickets](suivi-par-tickets.md) qui s'appliquent à la fusion de la Pull Request qui ferme un ticket.

- **Commentaire de clôture** : à la fusion de la PR, un commentaire est ajouté au ticket, et à chacun des tickets reliés un commentaire qui lui est propre, pour indiquer **comment l'implémentation a répondu au ticket**. Il est **détaillé** et suit le contenu du ticket :
  - **Réalisation** : la PR (numéro, commit squashé), puis, **élément par élément du ticket**, ce qui a été réalisé (comportements, règles appliquées, éléments ajoutés) ;
  - **Décisions et écarts** : les décisions prises pendant l'implémentation et les écarts au regard du ticket ; l'absence d'écart est signalée explicitement ;
  - **Références** : les sections du `.speckit/` concernées et la PR.
  - Les **tests** ne sont mentionnés que lorsqu'un cas particulier important le justifie : refactorisation, ajout d'un mécanisme générique de test, ou **cas d'usage volontairement écarté des tests** (le commentaire en indique alors la **raison**). Jamais en simple liste de ce qui a été testé.
- **Verrouillage du ticket** : une fois le commentaire de clôture ajouté, les commentaires du ticket sont **verrouillés** avec la raison **« Resolved »** (`lock_reason: resolved` de l'API GitHub), le ticket étant résolu. Le verrouillage vient **après** le commentaire de clôture, dernière contribution du ticket. Il s'applique à tout ticket fermé par le merge de sa PR, qu'il appartienne ou non au plan d'implémentation.
