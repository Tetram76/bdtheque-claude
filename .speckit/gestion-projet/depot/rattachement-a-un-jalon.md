---
type: Gouvernance
title: 'Rattachement à un jalon'
description: 'Jalon d''un ticket et d''une Pull Request : version qui le livre, version en cours et comment la trouver, sans jalon, documentation technique ; à lire pour créer un ticket ou une Pull Request.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T18:05:42Z }
---

# Rattachement à un jalon

Chaque version à venir est un jalon GitHub ([Versions et releases](versions-et-releases.md)), auquel sont rattachés les tickets et les Pull Requests qu'elle livre.

- **Ticket** : chaque ticket est rattaché au jalon de la version qui le livre ([Suivi par tickets](../revue-tickets/suivi-par-tickets.md)) ; un ticket hors plan l'est dès que sa réalisation est prévue dans une version, et reste sans jalon tant qu'elle ne l'est pas (ex. une montée de version majeure encore lointaine, un ticket de suivi d'un harnais (étiquette `harness`), que ne réalise aucune PR) ; une suite du contrôle ergonomique suit sa propre règle ([Contrôle ergonomique hebdomadaire](../revue-tickets/controle-ergonomique-hebdomadaire.md#classement-des-écarts)). Un ticket fermé sans être réalisé (*not planned*) quitte son jalon.
- **Pull Request** : chaque Pull Request fusionnée sur `main` est rattachée au jalon de son ticket de référence, ou, pour un chantier de tickets reliés ([Chantiers en parallèle](../gouvernance/chantiers-en-parallele.md#choix-des-chantiers)), à celui de la version en cours, que complète le lot ; sans ticket, à celui de la version en cours, la première version non publiée. Le CI rattache lui-même une Pull Request qui ferme un ticket, et suit les changements de jalon de ce ticket, sans retirer un jalon que l'utilisateur a posé lui-même sur elle (exigence de l'utilisateur, [Tenue des tickets par le CI](../../choix-implementation/outillage/tenue-des-tickets.md)) ; l'agent ne rattache que celle qui n'en ferme aucun.
- **Version en cours, comment la trouver** : le jalon ouvert dont le numéro de version est le plus petit, un jalon étant fermé à la publication de sa version (`gh api "repos/Tetram76/bdtheque-claude/milestones?state=open" --jq '.[] | "\(.number) \(.title)"'` ; le premier nombre est celui qu'attend l'API pour rattacher un ticket ou une Pull Request).
- **Documentation technique hors jalon par défaut** : un ticket ou une Pull Request qui ne porte que sur la documentation technique ([Documentation technique](../gouvernance/documentation-technique.md), pages de `docs/tech/`) n'a pas de jalon par défaut. Elle ne livre rien de l'application ; elle suit chaque version par les Pull Requests qui changent le code et la mettent à jour en même temps que lui, et qui gardent, elles, le jalon de leur ticket (exigence de l'utilisateur). L'utilisateur peut néanmoins rattacher un tel ticket à un jalon : l'agent ne le lui retire jamais (exigence de l'utilisateur).
