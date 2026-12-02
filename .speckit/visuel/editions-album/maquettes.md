---
type: Référence visuelle
title: 'Maquettes'
description: 'Maquettes de la page des éditions et intentions d''acquisition.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-02T13:52:05Z }
---

# Maquettes

Toutes les déclinaisons sont présentées côte à côte par la visionneuse [`maquettes/editions-album/`](../maquettes/editions-album/index.html) (cf. [Maquettes](../charte-graphique/maquettes.md)). Elles ont une source commune, `mockup.html`, que chacune affiche avec son thème, choisi par le paramètre `theme` (mêmes valeurs que pour la page d'accueil de l'administration, [Maquettes](../administration/maquettes.md)).

Réglages de la source commune :

| Réglage | Valeurs |
| --- | --- |
| `exemple` | `sansEdition` (par défaut) : un album sans édition ni intention d'acquisition ; `editions` : un album, ses deux éditions et une intention d'acquisition sur une troisième ; `integrale` : une intégrale sans édition, visée par une intention d'acquisition sur l'album |
| `choixIntention` | choix de l'intention d'acquisition ouvert (exemple `sansEdition`) |
| `actions` | menu des autres actions de la première édition ouvert |
| `menuOpen` | menu de l'administration ouvert |
| `enregistree` | `aucune` (par défaut), `edition` ou `intention` : la ligne de la seconde édition, ou de l'intention, signalée au retour de sa saisie enregistrée (exemple `editions`) |

Les données sont fictives ; les couvertures sont des illustrations de substitution.
