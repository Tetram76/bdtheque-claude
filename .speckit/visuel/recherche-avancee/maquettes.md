---
type: Référence visuelle
title: 'Maquettes'
description: 'Maquettes de l''écran de la recherche avancée et leurs réglages.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-05T11:45:00Z }
---

# Maquettes

Toutes les déclinaisons sont présentées côte à côte par la visionneuse [`maquettes/recherche-avancee/`](../maquettes/recherche-avancee/index.html) (cf. [Maquettes](../charte-graphique/maquettes.md)). Elles ont une source commune, `mockup.html`, que chacune affiche avec son thème, choisi par le paramètre `theme` (mêmes valeurs que pour la fiche d'auteur, [Maquettes](../fiche-auteur/maquettes.md)).

Réglages de la source commune :

| Réglage | Valeurs |
| --- | --- |
| `etat` | `resultats` (par défaut) : une recherche d'albums, un groupe imbriqué, des conditions sur des fiches liées (une série et des genres désignés, un bloc sur les éditions, dont une année d'édition comparée à la date de première publication de leur album, et, dans celui-ci, un bloc sur leurs visuels, chacun avec son chemin), et ses résultats ; `vierge` : l'écran avant toute recherche, une première condition à remplir ; `aucun` : une recherche sans résultat ; `erreur` : une recherche dont une valeur manque |
| `liste` | `fermee` (par défaut) ; `ouverte` : la liste des données de la condition sur la série, ouverte, avec les données de l'album puis ses fiches liées |

Les données sont fictives.
