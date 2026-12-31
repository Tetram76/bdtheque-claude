---
type: Gouvernance
title: 'Interruption et reprise d''un chantier'
description: 'Chantier interrompu par une limitation de l''environnement cloud et repris sur le poste : ce que fait la session avant de s''arrêter, modèle figé du rapport d''état, contrôle du rapport par le CI, reprise ; à lire pour interrompre un chantier, ou pour en reprendre un interrompu.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T19:14:58Z }
---

# Interruption et reprise d'un chantier

Un chantier mené dans le cloud qui s'y heurte à une limitation de l'environnement peut être interrompu, pour être repris sur le poste par une autre session ([Chantiers en parallèle](chantiers-en-parallele.md#environnement-dune-session)). La reprise se fait là où la session précédente s'est arrêtée (exigence de l'utilisateur) : ce qui n'a pas quitté son conteneur est perdu, et la session suivante ne sait que ce qu'elle lui a laissé.

## Interruption

- **Pull Request en brouillon tant que le chantier est interrompu** (exigence de l'utilisateur) : son contenu n'est pas terminé ; elle n'est donc ni en revue ni fusionnable, en stand-by comme jusqu'à la fin du chantier repris ([Ouverture de la PR](../revue-tickets/revue-codex-bloquante.md#ouverture-de-la-pr)). Une Pull Request déjà « prête pour la revue » est remise en brouillon.
- **Avant de s'arrêter**, la session qui interrompt le chantier, dans cet ordre :
  1. termine ce que la limitation n'empêche pas et qui peut l'être sans risque d'être refait, puis commite et **pousse** tout son travail, même inachevé, sur la branche de la Pull Request du chantier, qu'elle ouvre en brouillon s'il n'y en a pas encore, ou remet en brouillon avant ce push, fait sans déclencher le CI (ci-dessous) ;
  2. publie son **rapport d'état** en commentaire de cette Pull Request, et **s'assure que le CI l'accepte** (§ Contrôle du rapport) : elle attend son verdict, corrige le rapport dans ce même commentaire tant qu'il est refusé, et ne passe à la suite qu'une fois le rapport accepté ;
  3. publie son relevé de consommation, puis prévient l'orchestrateur que le CI a accepté son rapport, sans attendre sa réponse pour s'arrêter ; si elle ne peut pas lui écrire, elle le dit dans sa conversation, où il le lit ([Sessions d'un lot](sessions-d-un-lot.md#ce-que-fait-chaque-session)).
- **CI non exécuté sur un chantier interrompu** (exigence de l'utilisateur) : le travail poussé est inachevé, et le CI l'exécutera de toute façon à la reprise. Seul le contrôle du rapport est utile :
  - le dernier commit poussé avant l'arrêt porte `[skip ci]` à la fin de son message : GitHub ne lance alors aucun workflow de push ni de Pull Request pour lui, mais lance toujours ceux que déclenche un commentaire, dont le contrôle du rapport (documentation GitHub, *Skip workflow runs*) ;
  - les exécutions du CI encore en cours sur la Pull Request sont annulées, qu'elles viennent d'un commit précédent ou du dernier, quand tout était déjà poussé ; aucun commit vide n'est fait pour porter la mention ;
  - la mention ne figure **jamais** dans le titre ni dans la description de la Pull Request, qui deviennent le message du commit sur `main` ([Conventions de commit](../depot/conventions-de-commit.md)) : le CI de `main` ne s'exécuterait pas.
- **Rapport d'état, de forme figée** (exigence de l'utilisateur) : il dit où en est le chantier, pour une session qui n'en connaît que le ticket, la branche et le `.speckit/`. Pour que rien ne soit improvisé ni oublié, il reprend le modèle ci-dessous tel quel : son repère en première ligne, toutes ses sections, avec leur titre et dans leur ordre, sans en ajouter ni en retirer. Chaque indication entre chevrons est remplacée ; une section sans objet porte `Aucun`, ce qui la distingue d'une section oubliée.

  ```markdown
  <!-- state-report -->
  ## Rapport d'état du chantier

  ### Repères

  - Ticket : #<numéro, ou « Aucun »>
  - Branche : <nom>
  - Dernier commit poussé : <identifiant>

  ### Limitation rencontrée

  - Tenté : <action ou commande>
  - Refus : <message exact>
  - Conséquence : <pourquoi le chantier ne peut pas s'en passer>

  ### Fait

  - <élément> ; vérifié par <contrôle et son résultat, ou « non vérifié » et pourquoi>

  ### Commencé, inachevé

  - <élément> : <ce qui est en place, ce qui manque>

  ### Reste à faire

  1. <élément, dans l'ordre de réalisation>

  ### Décisions et validations de l'utilisateur

  - <ce qu'il a décidé ou validé, et où c'est consigné>

  ### En attente

  - <réponse de l'utilisateur, check, retour de revue : ce qui est attendu et de qui>

  ### Constats utiles à la suite

  - <cause établie, piste écartée et sa raison, que rien d'autre ne porte>
  ```

  Une décision relève du `.speckit/` ou du ticket : elle y est consignée, et le rapport y renvoie.

  Ce rapport est dû même là où une passation après un cadrage n'écrit aucune note ([Passation de main après un cadrage](passation-de-main.md)) : le travail s'arrête en cours de réalisation, et ni la branche ni la Pull Request ne disent ce qui reste à faire.

## Contrôle du rapport

- **Rapport contrôlé par le CI, jamais par un agent** (exigence de l'utilisateur) : dès que le rapport est publié, modifié ou supprimé, par qui que ce soit, un workflow le compare au modèle ci-dessus et à la Pull Request, puis pose son verdict sur le commit de tête, avec ce qui ne va pas ([Contrôle du rapport d'état par le CI](../../choix-implementation/outillage/rapport-d-etat.md)). Ni la session qui l'écrit, ni l'orchestrateur ne jugent eux-mêmes de sa forme. **Sans verdict positif, le chantier n'est ni mis en stand-by ni repris** : un verdict absent (rapport oublié, repère manquant, contrôle en panne) vaut un verdict négatif. Le CI ne dit rien de l'exactitude de ce que le rapport affirme : c'est à la reprise qu'elle est confrontée à l'état réel.
- **Rapport accepté avant la mise en stand-by** (exigence de l'utilisateur) : le CI juge le rapport, mais c'est à l'agent d'obtenir son accord. La session qui l'a écrit en est responsable : elle seule sait ce qui manque, et ce savoir se perd avec elle. L'orchestrateur, avant de mettre le chantier en stand-by, vérifie que le verdict du commit de tête (statut `State report`) est positif. Un verdict qui n'arrive pas n'est pas attendu sans fin : la session en cherche la cause (repère en première ligne, exécution du workflow), la corrige, puis modifie son commentaire, ce qui relance le contrôle ; si c'est le contrôle lui-même qui est en panne, elle le signale à l'orchestrateur et ne s'arrête pas pour autant.

## Reprise

- **À la reprise**, la nouvelle session lit le rapport, le confronte à l'état réel (branche, Pull Request, checks, retours de revue), puis poursuit à partir de ce qui reste à faire, sur la même Pull Request, sans refaire ce qui est fait et vérifié. Ses commits ne portent pas la mention qui omet le CI : son premier push l'exécute en entier, et les checks requis, absents jusque-là, se présentent.
