---
type: Gouvernance
title: 'Cas attendus avant le code'
description: 'Cas « quand / alors » présentés à l''utilisateur avant le code, recours exceptionnel : seulement pour un point fonctionnel ou métier, ou un arbitrage technique dont aucune option n''est objectivement préférable, qu''une question simple ne suffit pas à trancher ; à lire avant d''y recourir.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T17:01:39Z }
---

# Cas attendus avant le code

**Recours exceptionnel, jamais systématique** (exigence de l'utilisateur) : avant d'écrire le code, l'agent ne présente à l'utilisateur les cas attendus d'une règle que si ces deux conditions sont réunies :

- il reste au moins un point à décider, que ni la demande ni le `.speckit/` ne tranchent, et qui revient à l'utilisateur ([Prise de décision](prise-de-decision.md)) : un **point fonctionnel ou métier**, ou un **arbitrage technique** dont les options s'équilibrent, sans qu'aucune soit objectivement préférable ;
- des exemples concrets sont nécessaires pour le trancher : une question simple n'y suffirait pas.

Dans tout autre cas, l'agent n'y a pas recours : il applique le `.speckit/`, décide seul de ce qui lui revient, ou pose simplement sa question. Il ne justifie pas de ne pas y avoir eu recours. Une décision visuelle se prend toujours sur une maquette, jamais sur des cas écrits ([Prise de décision](prise-de-decision.md)).

- **Forme** : un tableau court, dans la conversation. Chaque ligne donne une situation (« quand »), le résultat attendu (« alors »), écrit tel que l'utilisateur le constaterait, et ce qui l'établit : la demande, le concept du `.speckit/`, ou « à décider ». Seuls y figurent les cas à décider et ceux qui aident à les comprendre, jamais l'inventaire de tous les cas.
- **Décision** : les cas à décider sont soumis un à la fois, chacun avec la recommandation de l'agent et sa raison.
- **Suite** : la règle décidée est consignée dans le concept concerné, en une phrase, avec un exemple si elle en a besoin ; un arbitrage technique l'est dans `choix-implementation/`. Les cas décidés deviennent des tests, écrits avant le code ([Écriture du code](ecriture-du-code.md#tests)). Le tableau lui-même n'est conservé nulle part ; si une autre session reprend le chantier avant l'écriture des tests, les cas décidés sont portés par le ticket.
