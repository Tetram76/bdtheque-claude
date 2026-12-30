---
type: Gouvernance
title: 'Mise en place d''un contrôle'
description: 'Contrôle déterministe toujours privilégié, quel que soit ce qui est contrôlé ; à lire pour mettre en place un contrôle.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T20:02:15Z }
---

# Mise en place d'un contrôle

**Un contrôle déterministe est toujours privilégié** (exigence de l'utilisateur). La règle est générale : elle vaut pour tout contrôle, quel que soit ce qu'il contrôle. Un contrôle déterministe est exécuté par un outil (hook, script, test, analyseur, Ruleset…), sans jugement ; une règle, que l'agent applique lui-même, n'en est donc jamais un. Il est privilégié pour deux raisons :

- **efficacité et respect** : il augmente l'efficacité des contrôles et leur respect ;
- **aucun token pour son exécution** : seul ce qu'il renvoie à l'agent (refus, rappel) en consomme.

Un contrôle qui repose sur un jugement, ou sur une règle que l'agent applique de lui-même, est retenu quand aucun outil ne peut faire la même vérification, ou quand mettre en place cet outil serait disproportionné. Quand une partie seulement d'un contrôle peut être déterministe, cette partie l'est.
