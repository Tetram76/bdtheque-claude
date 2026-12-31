---
title: 'Rapport d''état d''un chantier interrompu'
description: 'Cette page explique le workflow qui contrôle le rapport d''état laissé par une session quand elle interrompt un chantier, et le verdict qu''il pose sur le commit de tête de la Pull Request ; à lire pour comprendre un verdict « State report », ou pour modifier ce contrôle.'
code:
  - '.github/workflows/state-report.yml'
  - '.github/scripts/Test-StateReport.ps1'
---

# Rapport d'état d'un chantier interrompu

Quand une session doit interrompre un chantier, elle laisse sur sa Pull Request un commentaire qui dit où en est le travail, pour qu'une autre session le reprenne. La forme de ce rapport est fixée par un modèle, dans [Interruption et reprise d'un chantier](../../../.speckit/gestion-projet/gouvernance/interruption-et-reprise-d-un-chantier.md). Le workflow [`state-report.yml`](../../../.github/workflows/state-report.yml) vérifie que le rapport suit ce modèle, afin que cette vérification ne repose sur aucun agent. Les raisons de sa conception sont dans [Contrôle du rapport d'état par le CI](../../../.speckit/choix-implementation/outillage/rapport-d-etat.md).

## Du commentaire au verdict

Le workflow s'exécute quand un commentaire est publié, modifié ou supprimé sur une Pull Request ouverte. Il ignore tout commentaire qui ne commence pas par la ligne `<!-- state-report -->`, sauf s'il commençait par elle avant sa modification, ainsi que ceux dont l'auteur n'est pas le propriétaire du dépôt. GitHub exécute toujours la version de `main` d'un workflow déclenché par un commentaire : le script et le modèle sont donc ceux de `main`, même si la Pull Request les modifie. Le contrôle s'exécute aussi quand le message du dernier commit contient `[skip ci]`, parce que GitHub n'applique cette mention qu'aux workflows déclenchés par un push ou par une Pull Request.

Le script [`Test-StateReport.ps1`](../../../.github/scripts/Test-StateReport.ps1) lit le modèle dans le `.speckit/`, puis les commentaires et le commit de tête de la Pull Request par l'API de GitHub. Il juge le dernier rapport que porte la Pull Request, et non le commentaire qui l'a déclenché : un rapport supprimé, ou privé de sa première ligne, perd ainsi son verdict positif. Il relève les défauts suivants :

- La Pull Request ne porte aucun rapport.
- Une section du modèle manque, ou une section a été ajoutée ou déplacée.
- Une section est vide. Une section sans objet doit porter `Aucun`.
- Une indication que le modèle nomme, comme `Branche` ou `Refus`, est absente ou n'a pas de valeur. La valeur peut être un bloc de code placé sous l'indication, à condition qu'il ne soit pas vide.
- Une indication entre chevrons du modèle est restée telle quelle.
- La branche ou le dernier commit poussé ne sont pas ceux de la Pull Request.
- La Pull Request n'est pas en brouillon. La remettre en brouillon ne relance pas le contrôle : il faut ensuite modifier le commentaire.

Un titre ou une indication placés dans un bloc de code ne comptent pas comme tels, parce qu'un message d'erreur cité peut contenir n'importe quel texte.

Le verdict est un statut de commit, c'est-à-dire un résultat que GitHub attache à un commit précis, ici celui de tête, sous le nom `State report`. Il vaut `success` avec la mention `complete`, ou `failure` avec la liste des défauts. GitHub limitant la longueur de cette mention, le script la coupe au besoin ; le lien du statut mène à l'exécution, dont le journal donne la liste entière. Comme le statut appartient au commit, un push fait après le rapport laisse le nouveau commit sans verdict.

Un rapport incomplet ne fait pas échouer l'exécution : elle n'échoue que lorsque le script n'a pas pu rendre de verdict, par exemple si GitHub ne répond pas ou si le modèle est introuvable.

## Invariants à préserver

- Le modèle n'existe qu'à un seul endroit, dans le `.speckit/`. Le script le lit et n'en recopie rien, hormis la ligne `<!-- state-report -->`, à laquelle il reconnaît le modèle, et les noms `Repères`, `Branche` et `Dernier commit poussé`, qu'il lui faut pour comparer le rapport à la Pull Request.
- Une panne du contrôle ne donne jamais de verdict positif.
- Toute modification ou suppression du rapport le fait juger de nouveau : un verdict positif ne survit jamais au rapport qu'il a jugé.
