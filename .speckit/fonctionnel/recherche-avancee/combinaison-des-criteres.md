---
type: Règle métier
title: 'Combinaison des critères'
description: 'ET, OU, NON en groupes imbriqués ; groupe imbriqué sans condition, une erreur.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-08T18:10:00Z }
---

# Combinaison des critères

Les critères se combinent librement par **ET**, **OU** et **NON**, en groupes imbriqués à tout niveau, pour exprimer toute combinaison (ex. « (paru tel mois OU telle année) ET (résumé OU notes personnelles contiennent ZZZ) ET genre est l'un de AAA, BBB, CCC »).

- **Groupe imbriqué sans condition, une erreur** : un groupe imbriqué, ou le groupe des conditions d'une fiche liée, resté sans condition (ex. un groupe « au moins une » dont on a retiré la dernière condition) ne combine rien ; la recherche le refuse comme une valeur absente, à corriger en lui ajoutant une condition ou en le retirant (décision de l'utilisateur, #763). Les critères sans aucune condition, eux, s'exécutent : ils retiennent toutes les fiches.
