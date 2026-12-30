---
type: Gouvernance
title: 'Mise en place d''un contrôle'
description: 'Nature d''un contrôle, quel que soit ce qu''il contrôle : déterministe, toujours privilégié, pour l''efficacité et le respect des contrôles, et parce que son exécution ne consomme aucun token ; s''applique dès qu''un contrôle est mis en place ou modifié.'
tags: [socle]
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T19:35:53Z }
---

# Mise en place d'un contrôle

**Un contrôle déterministe est toujours privilégié** (exigence de l'utilisateur). La règle est générale : elle vaut pour tout contrôle, quel que soit ce qu'il contrôle. Un contrôle déterministe applique une règle fixe, sans jugement (hook, script, test, analyseur, Ruleset…). Il est privilégié pour deux raisons :

- **efficacité et respect** : il augmente l'efficacité des contrôles et leur respect ;
- **aucun token pour son exécution** : seul ce qu'il renvoie à l'agent (refus, rappel) en consomme.

Un contrôle qui repose sur un jugement, ou sur une consigne que l'agent applique de lui-même, n'est retenu que pour ce qu'aucune règle fixe ne peut vérifier. Quand une partie seulement d'un contrôle peut être déterministe, cette partie l'est.
