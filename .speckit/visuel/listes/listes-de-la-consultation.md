---
type: Référence visuelle
title: 'Listes de la consultation'
description: 'Colonnes de chaque liste de la consultation au regard de son modèle de l''administration, et raison de chaque écart ; nombre d''albums dans la collection dit comme dans toute liste.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-28T14:42:00Z }
---

# Listes de la consultation

Les listes de la consultation (albums, séries, auteurs, intentions d'acquisition) présentent leurs lignes comme leur modèle de l'administration ([Contenu](../liste-albums/contenu.md), [Liste par liste](liste-par-liste.md), [Principes communs](principes-communs.md)), sans action ni création, la consultation n'ayant d'autre action que la navigation inter-entités ([Structure de l'application](../../fonctionnel/structure-de-l-application.md)) : l'entrée de chaque ligne y est le lien vers la fiche qu'elle désigne. Leurs colonnes sont celles de l'administration, aux seuls écarts suivants, chacun avec sa raison (décisions de l'utilisateur, #712) :

| Liste | Colonnes | Écart à l'administration et sa raison |
| --- | --- | --- |
| Toutes | — | pas de date de dernière modification, qui ne sert qu'à l'administration |
| Albums | date de première publication, appréciation, possession | l'**appréciation**, donnée publique ([Structure de l'application](../../fonctionnel/structure-de-l-application.md)), est présentée ; le nombre d'**éditions et d'intentions d'acquisition** ne l'est pas : dans l'administration, il accompagne l'accès à la page de leur gestion ([`editions-album/`](../editions-album/index.md)) ; dans la consultation, la fiche de l'album les présente, et la possession dit déjà s'il en a une possédée ou visée |
| Séries | statut, albums et albums dans la collection, avancement | aucun : statut et avancement, données publiques que présente la fiche de la série ([Contenu](../fiche-serie/contenu.md)), sont présentés comme dans l'administration, l'avancement en étiquette pleine « Complète » ou en tirets « À compléter » |
| Auteurs | nationalité, nombre d'albums crédités, rôles tenus | aucun |
| Intentions d'acquisition | ce qu'elle vise, possession de l'album, date | aucun |

**Nombre d'albums dans la collection** (décision de l'utilisateur, #711) : une liste de la consultation le dit comme toute liste, en une phrase, un nombre nul omis : « 7 albums dans la collection » quand tous y sont, « 9 albums dont 4 dans la collection » quand une partie y est, « 9 albums » quand aucun n'y est ([Liste par liste](liste-par-liste.md), séries ; [Principes communs](principes-communs.md), nombres). Une même donnée, dans deux listes de même nature, se dit de la même façon ; la forme « N album(s) sur M dans la collection » reste celle des fiches de la consultation ([Convivialité et efficacité](../charte-graphique/convivialite-et-efficacite.md)).
