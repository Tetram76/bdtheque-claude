---
type: Plan d'implémentation
title: 'Phase 3, partie 3 — Recherche avancée et thèmes restants'
description: 'Phase 3, partie 3 (v0.3.0) : recherche avancée, recherches enregistrées et cinq thèmes restants, leurs chantiers et la note sur le contraste de ces thèmes.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T16:18:40Z }
---

# Phase 3, partie 3 — Recherche avancée et thèmes restants

**Version** : `v0.3.0`.

Les écrans de la recherche avancée ([Recherche avancée](../fonctionnel/recherche-avancee/recherche-avancee.md)), dont l'API est réalisée : le formulaire de construction des critères, utilisable sans aucune connaissance de SQL et qui met en évidence le chemin suivi entre entités, y compris vers l'autre donnée d'une comparaison entre deux données ([Recherche avancée : mise en œuvre](../choix-implementation/recherche-avancee/recherche-avancee-mise-en-oeuvre.md)), le rejeu des recherches enregistrées avec la saisie de leurs variables, et la page d'administration des recherches enregistrées (décision de l'utilisateur). Puis les cinq thèmes des maquettes qui restent à réaliser, « Le sommaire de magazine », « Le festival en métro », « Le fanzine en risographie », « La vitrine de librairie » et « L'album de vignettes » ([Dashboard](../visuel/dashboard/index.md)), chacun décliné sur tous les écrans réalisés (décision de l'utilisateur).

Le critère de la possession d'un album reçoit d'abord ses trois états nommés (#634), avant tout écran qui le présente. L'écran de la recherche avancée est ensuite réalisé en trois chantiers, qui le complètent l'un après l'autre : les critères sur les données de l'entité recherchée, leur combinaison et les résultats (#749), puis les critères sur les entités liées (#750), enfin la comparaison entre deux données (#751). L'enregistrement des recherches et leur page d'administration (#752) suivent, puis leur rejeu dans la consultation (#753). L'explication en clair de ce que retiennent les critères (#763), demandée par l'utilisateur à la validation de #749, vient après eux, pour couvrir les liens, la comparaison entre deux données et les variables d'une recherche enregistrée. `visuel/` n'ayant aucune maquette de ces écrans, la présentation de chacun est soumise à l'utilisateur au démarrage de son chantier. Chaque chantier qui réalise un écran est soumis à la validation fonctionnelle. Les cinq thèmes (#805 à #809) sont indépendants l'un de l'autre ; chacun est décliné sur les écrans réalisés à son démarrage, et un écran réalisé ou refait après lui l'est dans ce thème.

| Ticket | Titre |
| --- | --- |
| ~~#634~~ | Recherche avancée : la possession d'un album est un oui/non, au lieu des trois états nommés Possédé, Intention, Catalogué |
| ~~#749~~ | Écran de la recherche avancée : entité recherchée, critères sur ses données, combinaison ET, OU, NON et résultats |
| ~~#750~~ | Recherche avancée : critères sur les entités liées, chemin choisi et mis en évidence, quantificateurs |
| ~~#751~~ | Recherche avancée : comparaison entre deux données |
| ~~#752~~ | Recherches enregistrées : enregistrement avec variables et page de l'administration |
| ~~#753~~ | Recherches enregistrées dans la consultation : rejeu avec ses variables et modèle d'une nouvelle recherche |
| ~~#763~~ | Recherche avancée : explication en clair de ce que retiennent les critères |
| ~~#805~~ | Thème « Le sommaire de magazine » |
| ~~#806~~ | Thème « Le festival en métro » |
| ~~#807~~ | Thème « Le fanzine en risographie » |
| ~~#808~~ | Thème « La vitrine de librairie » |
| ~~#809~~ | Thème « L'album de vignettes » |

- **Note — contraste des thèmes** : chacun des cinq thèmes de la partie 3 a des couleurs de texte sous les 4,5:1 attendus pour un texte courant ([`visuel/dashboard/`](../visuel/dashboard/index.md)), relevées dans son ticket (ex. le texte du « fanzine en risographie », bleu `#0078BF` sur papier `#F4EFE4`, à 4,1:1). Ces couleurs relevant de l'identité du thème, leur correction est soumise à l'utilisateur au démarrage du chantier de chaque thème, avec la teinte et la barre de la ligne d'une fiche enregistrée dans ce thème ([Déclinaison par thème](../visuel/listes/declinaison-par-theme.md)), qui ne sont pas encore définies (décision de l'utilisateur). Une correction que l'œil nu ne distingue pas de la couleur d'origine (même teinte, assombrie ou éclaircie juste ce qu'il faut pour atteindre le contraste) ne lui est pas soumise : l'agent la tranche lui-même, sans question (exigence de l'utilisateur, #805).
