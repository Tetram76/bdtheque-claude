---
type: Référence visuelle
title: 'Maquettes'
description: 'Maquettes de l''écran de la recherche avancée, de l''enregistrement d''une recherche et de son rejeu dans la consultation, et leurs réglages.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-08T14:00:00Z }
---

# Maquettes

Toutes les déclinaisons sont présentées côte à côte par la visionneuse [`maquettes/recherche-avancee/`](../maquettes/recherche-avancee/index.html) (cf. [Maquettes](../charte-graphique/maquettes.md)). Elles ont une source commune, `mockup.html`, que chacune affiche avec son thème, choisi par le paramètre `theme` (mêmes valeurs que pour la fiche d'auteur, [Maquettes](../fiche-auteur/maquettes.md)).

Réglages de la source commune :

| Réglage | Valeurs |
| --- | --- |
| `etat` | `resultats` (par défaut) : une recherche d'albums, un groupe imbriqué, des conditions sur des fiches liées (une série et des genres désignés, un bloc sur les éditions, dont une année d'édition comparée à la date de première publication de leur album, et, dans celui-ci, un bloc sur leurs visuels, chacun avec son chemin), et ses résultats ; `vierge` : l'écran avant toute recherche, une première condition à remplir ; `aucun` : une recherche sans résultat ; `erreur` : une recherche dont une valeur manque |
| `liste` | `fermee` (par défaut) ; `ouverte` : la liste des données de la condition sur la série, ouverte, avec les données de l'album puis ses fiches liées |
| `panneau` | `ferme` (par défaut) ; `en-clair` : le panneau « En clair », ouvert par-dessus l'écran, avec l'explication en clair des critères |

L'enregistrement d'une recherche a sa propre visionneuse, [`maquettes/recherches-enregistrees/`](../maquettes/recherches-enregistrees/index.html), de même source commune et de même paramètre `theme` :

| Réglage | Valeurs |
| --- | --- |
| `ecran` | `recherche` (par défaut) : l'écran de la recherche avancée, administrateur connecté, avec ses conditions variables, « Optimiser », « En clair » et « Enregistrer la recherche… » ; `saisie` : le panneau de la recherche enregistrée, ouvert par-dessus cet écran, l'explication en clair sous la description ; `en-clair` : le panneau « En clair », ses conditions variables dites « valeur demandée au rejeu » ; `liste` : la liste de l'administration « Recherches enregistrées » ; `menu` : le menu de l'administration ouvert |
| `modification` | le panneau en modification d'une recherche enregistrée, plutôt qu'en création |
| `actions` | le menu « ⋯ » d'une ligne de la liste, ouvert |

Le rejeu d'une recherche enregistrée dans la consultation a sa propre visionneuse, [`maquettes/rejeu-recherche-enregistree/`](../maquettes/rejeu-recherche-enregistree/index.html), de même paramètre `theme`, décliné dans chaque thème. La flèche de l'entrée « Recherche avancée » figure aussi, menu fermé, dans les maquettes de l'écran de la recherche avancée.

| Réglage | Valeurs |
| --- | --- |
| `ecran` | `valeurs` (par défaut) : le rejeu d'une recherche à conditions variables, avant que ses valeurs soient données, le bloc « En clair » disant ses conditions variables « valeur demandée au rejeu » ; `resultats` : le même rejeu, ses valeurs données, avec ses résultats ; `sans-variable` : le rejeu d'une recherche sans condition variable, ses résultats présentés aussitôt ; `menu` : le menu des recherches enregistrées, ouvert sous l'entrée « Recherche avancée » de l'écran de la recherche avancée |

Les données sont fictives.
