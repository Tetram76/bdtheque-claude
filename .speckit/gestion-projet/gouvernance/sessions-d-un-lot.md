---
type: Gouvernance
title: 'Sessions d''un lot'
description: 'Ce que fait en propre toute session lancée par l''orchestrateur d''un lot, de chantier comme de harnais : ménage, notification de l''orchestrateur et tickets qui lui sont soumis, attente sans objet, échanges et messages, surveillances, état de GitHub, Pull Request et suites d''un harnais, exécutions lourdes ; à lire pour mener un chantier ou un harnais d''un lot, ou pour l''orchestrer.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T16:20:22Z }
---

# Sessions d'un lot

Ce qui suit vaut pour toute session que lance l'orchestrateur d'un lot de chantiers en parallèle ([Chantiers en parallèle](chantiers-en-parallele.md)), celles des harnais comprises. Chacune le lit elle-même, au moment « Mener un chantier ou un harnais d'un lot » d'`AGENTS.md` : son brief y renvoie, sans le recopier ([Chantiers en parallèle](chantiers-en-parallele.md#sessions-du-lot), brief d'une session). L'orchestrateur, responsable de ce que les sessions ne l'oublient pas, le lit aussi.

## Ce que fait chaque session

- **Ménage en fin de session** : une session fait le ménage derrière elle, quand la Pull Request de son chantier est fusionnée (ou abandonnée), comme toute session ([Règles de travail de l'agent](regles-de-travail-de-l-agent.md), ménage en fin de session). L'orchestrateur le vérifie, et s'assure que la session a remonté son relevé de consommation, avant de l'archiver ([Chantiers en parallèle](chantiers-en-parallele.md#le-lot), ménage en fin de session).
- **Notification de l'orchestrateur** (exigence de l'utilisateur) : une session prévient l'orchestrateur par un message à chaque **évènement majeur** qui appelle sa réaction (lancer le chantier suivant, dire à l'utilisateur quelle session l'attend, consentir à un ticket), et seulement alors :
  - la fin de son chantier (Pull Request fusionnée, ménage fait derrière elle, relevé de consommation publié), avec la Pull Request, le commit fusionné, l'identifiant de son relevé de consommation ([Relevé de consommation d'une session](releve-de-consommation.md)) et ce qui reste éventuellement à faire ;
  - son abandon, ou sa passation de main à une nouvelle session ([Passation de main après un cadrage](passation-de-main.md)), avec la session qui reprend le chantier ; quand l'orchestrateur ne l'a pas lancée lui-même, la session qui reprend se signale aussi à lui, ou lui est signalée (exigence de l'utilisateur) ;
  - un problème qui la bloque ou qui dépasse son chantier, dont un problème de GitHub qu'elle constate (check ou webhook qui échoue ou ne se présente pas sans rapport avec sa Pull Request, appel de l'API en échec dont la cause est établie du côté de GitHub), que l'orchestrateur prend alors en charge (§ État de GitHub). Un appel refusé n'est pas pour autant un problème de GitHub : dans une session cloud surtout, le refus peut venir du proxy de la session (exigence de l'utilisateur) ; sa cause est établie avant de le signaler comme tel, et un refus propre à la session reste le sien, à moins qu'il n'empêche de mener le chantier dans le cloud (§ Interruption et reprise d'un chantier) ;
  - un ticket qu'elle ne peut éviter de créer, soumis à l'orchestrateur avant sa création (ci-dessous), ou un découpage de son ticket, qui deviennent des candidats du lot ([Chantiers en parallèle](chantiers-en-parallele.md#choix-des-chantiers)) ;
  - une attente de l'utilisateur (décision, validation fonctionnelle) : la session lui pose elle-même sa question, dans sa propre conversation, l'orchestrateur n'ayant pas à se substituer à elle ([Chantiers en parallèle](chantiers-en-parallele.md)).

  - **Ticket à l'initiative d'une session** : un problème qu'une session relève est soumis à la règle de création des tickets ([Issues](../revue-tickets/issues.md#décision-de-créer-un-ticket)) : la session le corrige dans sa Pull Request dès que c'est à sa portée et raisonnable. Quand elle ne le peut vraiment pas, elle soumet le ticket à l'orchestrateur avant de le créer : il vérifie qu'aucun chantier du lot en cours ne le traite déjà (la session de ce chantier en est alors informée, sans ticket), puis donne son accord, et la session crée elle-même le ticket, qui porte son analyse. L'orchestrateur ne transforme jamais d'office en ticket un problème qu'une session lui signale ; un problème que l'utilisateur signale reste un ticket.

  Ces messages ne rendent pas compte de l'avancement à intervalle régulier. Ils ne dispensent pas non plus l'orchestrateur de vérifier sur le dépôt ce qu'ils annoncent (ménage, tickets créés) : un message est le rapport d'une session, pas une preuve.
  - **Alternative écartée (s'en remettre aux seules notes que l'application transmet à la fin de chaque tour d'une session)** : elles ne disent pas si le chantier est terminé, et une session archivée après sa fusion n'en envoie plus ; l'orchestrateur peut alors ignorer qu'une place s'est libérée.
- **Pas d'attente sans objet** (exigence de l'utilisateur) : une session qui n'attend ni une décision de l'utilisateur ni un signal extérieur (fin d'une exécution, check du CI, revue Codex, analyse SonarQube Cloud, message dont elle a besoin) n'a pas à rester sans rien faire : elle poursuit le travail qui lui est confié jusqu'à ce qu'il soit terminé, sans s'arrêter après un compte rendu ni attendre qu'on l'y invite. L'orchestrateur s'en assure ([Chantiers en parallèle](chantiers-en-parallele.md#sessions-du-lot), aucune session n'attend sans objet).
- **Échanges entre sessions** (exigence de l'utilisateur) : les sessions des chantiers d'un lot peuvent échanger directement entre elles, seulement pour une information **utile** au regard du contexte que leur donne leur brief : coordination d'une exécution lourde ou d'un environnement partagé (§ Exécutions lourdes), fichier commun aux deux chantiers, constat qui touche le chantier de l'autre. Le reste ne s'échange pas.
- **Messages lus tard, voire perdus** (exigence de l'utilisateur) : un message envoyé à une autre session (`SendMessage`), de l'orchestrateur à une session, d'une session à l'orchestrateur ou entre sessions, peut être lu **très tard**, selon ce que fait son destinataire, **voire perdu** : un message qui n'est pas lu dans un délai imparti est perdu. Un envoi réussi dit seulement que le message est parvenu à la session, pas qu'elle l'a lu, et un silence ne vaut ni lecture, ni réponse, ni accord. Espérer une réponse immédiate, comme attendre indéfiniment une réponse, n'a donc aucun sens (exigence de l'utilisateur) :
  - l'expéditeur n'attend pas sans rien faire : il poursuit ce qui ne dépend pas de la réponse ;
  - l'expéditeur peut aussi décider de **se passer de la réponse**, s'il le peut (exigence de l'utilisateur) ;
  - une réponse dont il a besoin est attendue pendant un délai borné ([Règles de travail de l'agent](regles-de-travail-de-l-agent.md), durée d'une commande) ; à son expiration, il vérifie l'état réel (dépôt, Pull Request, ticket, transcription de la session destinataire), puis se passe de la réponse s'il le peut, ou renvoie le message s'il reste nécessaire ;
  - **Destinataire qui ne peut plus lire** (exigence de l'utilisateur) : avant d'attendre la réponse à un message, ou de le renvoyer, l'expéditeur vérifie l'état de la session destinataire. Une session archivée ou supprimée ne lit plus aucun message et n'y répond jamais : elle n'a aucune chance d'en accuser réception ni d'y répondre. L'expéditeur ne l'attend donc pas et ne lui renvoie rien : il vérifie l'état réel (dépôt, Pull Request, ticket) et se passe de la réponse, ou s'adresse à qui peut répondre (l'orchestrateur, l'utilisateur).
  - **Messages reçus pris en compte, primordial** (exigence de l'utilisateur) : il est **primordial** que les sessions, l'orchestrateur compris, prennent en compte les messages qu'elles reçoivent, et leur apportent une réponse dans les plus brefs délais si nécessaire : un message reçu est lu le plus vite possible, et, s'il demande une réponse, il y est répondu aussi vite que possible.
    - **Pauses pendant les tâches longues** (exigence de l'utilisateur) : prendre en compte les messages reçus implique de faire des pauses pendant les tâches longues, pour deux raisons : un tour qui enchaîne plusieurs tâches longues peut dépasser le délai de lecture imparti à un message, qui est alors perdu (ci-dessus) ; et un message en attente peut avoir un impact sur le travail en cours de réalisation, qu'il serait alors contre-productif de poursuivre jusqu'au bout pour le recommencer ensuite afin d'intégrer les informations du message. Une session n'enchaîne donc pas plusieurs tâches longues dans un même tour sans pause qui lui permette de lire les messages reçus (constaté, #750 : la session de cadrage a enchaîné un long tour sans pause ; quatre messages de l'orchestrateur, qui portaient des règles de l'utilisateur à consigner, et le rappel de l'utilisateur sont restés en attente jusqu'à la fin de ce tour).
- **Surveillances à la charge de la session** (exigence de l'utilisateur) : les surveillances d'un chantier (CI, revue Codex, analyse SonarQube Cloud…) sont à la charge de sa session ; personne ne les fait pour elle, ni l'orchestrateur, ni l'utilisateur. Chacune est **bornée dans le temps** ([Règles de travail de l'agent](regles-de-travail-de-l-agent.md), durée d'une commande) : à l'expiration de son délai maximal, la session relit elle-même l'état réel (checks, commentaires, réactions), au lieu de se fier au silence du script qui surveille. Un script de surveillance mal écrit peut ne rien détecter sans s'apercevoir qu'il est mal écrit.
- **État de GitHub** (exigence de l'utilisateur) : l'état de GitHub est surveillé par l'orchestrateur seul ([Chantiers en parallèle](chantiers-en-parallele.md#sessions-du-lot), état de GitHub). Une session prévenue d'une difficulté de GitHub, comme celle qui l'a signalée, ne surveille pas elle-même l'état de GitHub : elle attend le message de l'orchestrateur, sans prendre pour une cause propre à sa Pull Request un check ou un webhook qui échoue ou ne se présente pas pendant la difficulté.

## Interruption et reprise d'un chantier

Un chantier mené dans le cloud qui s'y heurte à une limitation de l'environnement peut être interrompu, pour être repris sur le poste par une autre session ([Chantiers en parallèle](chantiers-en-parallele.md#environnement-dune-session)). La reprise se fait là où la session précédente s'est arrêtée (exigence de l'utilisateur) : ce qui n'a pas quitté son conteneur est perdu, et la session suivante ne sait que ce qu'elle lui a laissé.

- **Avant de s'arrêter**, la session qui interrompt le chantier, dans cet ordre :
  1. termine ce que la limitation n'empêche pas et qui peut l'être sans risque d'être refait, puis commite et **pousse** tout son travail, même inachevé, sur la branche de la Pull Request du chantier, qu'elle ouvre en brouillon s'il n'y en a pas encore ;
  2. publie son **rapport d'état** en commentaire de cette Pull Request ;
  3. publie son relevé de consommation, puis prévient l'orchestrateur, sans attendre sa réponse pour s'arrêter.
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

  Une décision relève du `.speckit/` ou du ticket : elle y est consignée, et le rapport y renvoie. L'orchestrateur vérifie la présence de toutes les sections par la commande du skill `chantiers-paralleles`, puis demande à la session ce qui manque.

  Ce rapport est dû même là où une passation après un cadrage n'écrit aucune note ([Passation de main après un cadrage](passation-de-main.md)) : le travail s'arrête en cours de réalisation, et ni la branche ni la Pull Request ne disent ce qui reste à faire.
- **À la reprise**, la nouvelle session lit le rapport, le confronte à l'état réel (branche, Pull Request, checks, retours de revue), puis poursuit à partir de ce qui reste à faire, sur la même Pull Request, sans refaire ce qui est fait et vérifié.

## Session d'un harnais

- **Pull Request d'un harnais** : celle qu'ouvre le traitement d'un harnais lui-même, sans ticket propre (montée de version mensuelle ou de sécurité, [Mises à jour des dépendances](../depot/mises-a-jour-des-dependances.md) ; corrections du traitement du test d'intrusion, [Test d'intrusion hebdomadaire](../depot/test-d-intrusion-hebdomadaire.md) ; corrections du traitement du contrôle qualité, [Contrôle qualité hebdomadaire](../depot/controle-qualite-hebdomadaire.md) ; restructurations du traitement du contrôle documentaire, [Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md) ; corrections du traitement des relevés de consommation, [Traitement des relevés de consommation](traitement-des-releves-de-consommation.md)), fait partie de ce traitement : la session du harnais la mène jusqu'à sa fusion, et elle n'est pas un chantier du lot (décision de l'utilisateur, #462). Elle compte en revanche pour l'indépendance des chantiers ([Chantiers en parallèle](chantiers-en-parallele.md#choix-des-chantiers)) : un chantier qui modifierait les mêmes fichiers attend sa fusion.
- **Suites en tickets** : chaque session de harnais suit la règle de création des tickets ([Issues](../revue-tickets/issues.md#décision-de-créer-un-ticket)) : ce que le traitement d'un harnais peut corriger l'est dans sa Pull Request. Ce qu'il ouvre en ticket (écart du contrôle ergonomique, qui n'a pas de Pull Request ; montée de version majeure d'une technologie de la stack, revue de l'existant comprise ; amélioration trop grosse pour la Pull Request d'une montée ; report d'une entrée du contrôle qualité…) est un ticket comme un autre : candidat du lot comme tout ticket ouvert ([Chantiers en parallèle](chantiers-en-parallele.md#choix-des-chantiers)).

## Exécutions lourdes

Les sessions du lot qui tournent sur le poste se le partagent. Chacune y vérifie, avant une commande qui démarre des conteneurs ou des navigateurs, qu'aucune autre session n'a d'exécution lourde en cours, et dimensionne la sienne d'après les ressources réelles ; l'environnement de validation fonctionnelle n'est lancé que pour une session à la fois. Les ressources du lot sont évaluées par l'orchestrateur à chaque lancement ([Chantiers en parallèle](chantiers-en-parallele.md#ressources)).
