---
type: Gouvernance
title: 'Rendu vérifié par l''agent'
description: 'Vérification par l''agent du rendu de toute création ou modification visuelle : grand écran et smartphone, chaque thème proposé et à quels moments, étendue proportionnée, délégation ; à lire pour tout écran, maquette ou rendu modifié.'
applies_to:
  - 'src/Bdtheque.Frontend/**/*.razor'
  - 'src/Bdtheque.Frontend/**/*.css'
  - '.speckit/visuel/maquettes/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T09:15:00Z }
---

# Rendu vérifié par l'agent

Règle de [Qualité du code](qualite-du-code.md) (exigence de rigueur), pour tout ce qui a un aspect visuel.

- **Rendu vérifié par l'agent** : toute création ou modification qui a un aspect visuel est vérifiée par l'agent lui-même sur son rendu : la page affichée, sur grand écran et sur smartphone, et, quand la modification touche la mise en page, aux largeurs intermédiaires où celle-ci change (points de rupture de ses feuilles de style), comparée au résultat attendu (maquette, `visuel/`), et corrigée tant qu'elle s'en écarte ; ce que l'écran réel révèle et que la maquette ne montrait pas se traite aussi ([Maquettes](../../visuel/charte-graphique/maquettes.md#ce-que-vaut-une-maquette)). Les tests, qui vérifient structure et comportement, ne voient pas le rendu ; les captures de référence ne se comparent qu'après la validation. C'est une part de son travail, jamais une étape de la validation fonctionnelle ([Validation fonctionnelle](../revue-tickets/validation-fonctionnelle.md)), dont elle ne tient pas lieu et qu'elle ne remplace pas auprès de l'utilisateur : l'utilisateur contrôle, il ne vérifie pas à la place de l'agent (exigence de l'utilisateur).
  - **Dans chaque thème proposé, à deux moments** (exigence de l'utilisateur) : la vérification porte **obligatoirement** sur chaque thème proposé avant de livrer une proposition à l'utilisateur (demande de validation, maquette, version à juger), et avant de fusionner la Pull Request. Avant la fusion, elle n'est refaite que si quelque chose a changé depuis la dernière vérification complète : sans modification entre la validation de l'utilisateur et la fusion, la refaire n'apporte rien.
  - **Pendant les phases de travail**, elle peut ne porter que sur une partie des thèmes, tirée au hasard, pour gagner du temps (exigence de l'utilisateur).
  - **Étendue proportionnée à la modification** (exigence de l'utilisateur) : le contrôle peut être optimisé. Son étendue suit ce que la modification peut changer à l'écran : il est inutile d'en contrôler les moindres recoins quand on n'a modifié qu'une virgule, et le contrôle n'est jamais un passage exhaustif de toutes les pages pour un changement minime.
  - **Délégation possible** (exigence de l'utilisateur) : pour économiser le contexte de la session, la vérification **peut** être déléguée à un agent, qui ne remonte que les écarts ou les doutes ; c'est une faculté, non une obligation. Cet agent ne connaissant que son brief, il reçoit le résultat attendu (les maquettes et les concepts `visuel/` de l'écran) et ce que la modification change, qui borne son contrôle (étendue proportionnée, ci-dessus). La session reste responsable de la vérification : elle tranche les doutes, et le rapport de l'agent n'est pas une preuve.
