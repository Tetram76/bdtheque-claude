---
type: Gouvernance
title: 'Traitement des relevés de consommation à la reprise du travail'
description: 'À chaque reprise du travail, avec les autres harnais : quand le traitement des relevés de consommation est dû et qui le vérifie ; s''il est dû, lire Traitement des relevés de consommation.'
tags: [socle]
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T20:00:00Z }
---

# Traitement des relevés de consommation à la reprise du travail

Le ticket de suivi du harnais consommation (étiquettes `consumption-audit` et `harness`) est lu à chaque reprise du travail, avec ceux des autres harnais ([Traitement du contrôle documentaire à la reprise du travail](traitement-du-controle-documentaire-a-la-reprise-du-travail.md)).

- **Dû** quand ce ticket n'existe pas, ou que sa description ne porte pas de ligne `Dernière prise en compte` datée de la semaine calendaire en cours (du lundi au dimanche). Le traitement est alors mené selon [Traitement des relevés de consommation](traitement-des-releves-de-consommation.md), lu en entier. Sinon, la reprise passe au chantier.
- **Qui le vérifie** : hors lot, la session qui reprend le travail ; dans un lot de chantiers en parallèle, l'orchestrateur seul, une fois pour le lot, qui le confie à la session des harnais ([Chantiers en parallèle](chantiers-en-parallele.md#harnais)).
