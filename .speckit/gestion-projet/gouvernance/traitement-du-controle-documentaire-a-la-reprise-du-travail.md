---
type: Gouvernance
title: 'Traitement du contrôle documentaire à la reprise du travail'
description: 'À chaque reprise du travail, avec les autres harnais : quand le traitement des entrées du contrôle documentaire est dû et qui le vérifie ; s''il est dû, lire Contrôle documentaire hebdomadaire.'
tags: [socle]
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T13:30:00Z }
---

# Traitement du contrôle documentaire à la reprise du travail

Le ticket de suivi du harnais documentation (étiquettes `documentation-audit` et `harness`) est lu à chaque reprise du travail, avec ceux des autres harnais ([Traitement du contrôle qualité à la reprise du travail](../depot/traitement-du-controle-qualite-a-la-reprise-du-travail.md)).

- **Dû** quand sa liste n'est pas vide et que sa description ne porte pas la ligne `Dernière prise en compte` ([Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais), traitement dû). Le traitement est alors mené selon [Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md), lu en entier, et la ligne ajoutée. Sinon, la reprise passe au chantier.
- **Qui le vérifie** : hors lot, la session qui reprend le travail ; dans un lot de chantiers en parallèle, l'orchestrateur seul, une fois pour le lot, qui le confie à la session des harnais ([Chantiers en parallèle](chantiers-en-parallele.md#harnais)).
