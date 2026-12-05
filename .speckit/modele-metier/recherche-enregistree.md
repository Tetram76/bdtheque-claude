---
type: Modèle métier
title: 'Recherche enregistrée'
description: 'Nom, description, entité, critères et conditions variables d''une recherche enregistrée.'
applies_to:
  - 'src/Bdtheque.Domain/Entities/SavedSearch.cs'
  - 'src/Bdtheque.Infrastructure/Configurations/SavedSearchConfiguration.cs'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-05T16:50:54Z }
---

# Recherche enregistrée

| Attribut | Type | Obligatoire | Remarques |
| --- | --- | --- | --- |
| Nom | texte | oui | Nom sous lequel la recherche est proposée en consultation. |
| Description | texte | non | Ce que la recherche retient, décrit au besoin par l'administrateur. |
| Entité recherchée | énuméré | oui | Type des entités que la recherche renvoie (voir [Entités recherchées](../fonctionnel/recherche-avancee/entites-recherchees.md)). |
| Critères | expression | oui | Combinaison des critères (ET, OU, NON, groupes imbriqués), chacun avec la donnée interrogée, le chemin suivi depuis l'entité recherchée, la comparaison et sa valeur, sauf pour une condition variable (voir [Recherche avancée](../fonctionnel/recherche-avancee/recherche-avancee.md)). |
| Conditions variables | liste | non | Conditions des critères dont la valeur est demandée à chaque rejeu de la recherche, sans valeur enregistrée (voir [Recherches enregistrées](../fonctionnel/recherche-avancee/recherches-enregistrees.md)). |

> **Contrainte :** le nom d'une recherche enregistrée est **unique sans tenir compte de la casse ni des accents**, comme le libellé d'un genre : les recherches ne se distinguent en consultation que par leur nom.
