---
type: Choix d'implémentation
title: 'Frontend : listes de la consultation'
description: 'Listes de la consultation sur le modèle de celles de l''administration, retour à une liste gardé pour la visite ; à lire pour toute liste de la consultation, avec les listes de l''administration.'
applies_to:
  - 'src/Bdtheque.Frontend/Components/Pages/*List.razor*'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-03T11:30:00Z }
---

# Frontend : listes de la consultation

- **Sur le modèle des listes de l'administration** ([Listes de l'administration](listes-de-l-administration.md)) : rendu statique, critères et panneau des filtres portés par l'adresse, cas d'une liste vide, rappel d'une recherche et mesure d'audience écrits une fois pour toutes les listes. Seuls leur sont propres l'absence d'action et de création, l'entrée de chaque ligne, lien vers la fiche qu'elle désigne, la consultation n'ayant d'autre action que la navigation inter-entités ([Structure de l'application](../../../fonctionnel/structure-de-l-application.md)), et leurs colonnes, écrites avec la raison de chaque écart à l'administration ([Listes de la consultation](../../../visuel/listes/listes-de-la-consultation.md)) : une colonne qu'elles partagent avec l'administration est présentée par le même composant (§ [Listes de l'administration](listes-de-l-administration.md), ce que les listes présentent de même). Le panneau des filtres d'une liste qui a son pendant dans l'administration (les albums, les séries, les intentions d'acquisition, qui reprennent celui des albums) est écrit une fois pour les deux, et le champ de la possession une fois pour toutes les listes.
- **Retour à une liste gardé pour la visite dans un cookie de session de chaque liste** ([Structure de l'application](../../../fonctionnel/structure-de-l-application.md), retour à une liste) : la liste y garde son adresse telle que présentée, panneau des filtres excepté, avec le début de la visite, qu'un cookie d'une autre visite ne porte pas ; le fil d'Ariane d'une fiche y mène tel quel, l'entrée du menu en garde les seuls filtres, ceux de la requête en cours sur la liste elle-même, dont le cookie n'est écrit qu'au début de la réponse. Le cookie est écrit comme celui de la visite, une fois par réponse, et une adresse qui n'est pas celle de la liste n'est jamais suivie.
  - **Alternative écartée (état ajouté au cookie de la visite)** : chaque liste allongerait un cookie que lisent le thème et la mesure d'audience, et changerait sa forme, dont la lecture refuse tout autre contenu.
  - **Alternative écartée (`sessionStorage` lu par un script)** : propre à chaque onglet, il ne vaut pas la visite, et un script porterait une règle de l'application ; le serveur, qui rend les liens, ne le lit pas.
  - **Alternative écartée (paramètre d'adresse du menu, la liste rétablissant ses critères sans lui)** : une liste sans critère, celle de « Tout effacer », ne se distinguerait plus de la liste à rétablir.
  - **Alternative écartée (liste de la consultation écrite à part, ou interactive)** : une seconde écriture des critères, de leur adresse et des listes vides, qui divergerait de celle de l'administration ; une connexion par visiteur pour une page de lecture, ce que le rendu statique par défaut évite.
