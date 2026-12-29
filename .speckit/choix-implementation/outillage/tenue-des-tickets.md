---
type: Choix d'implémentation
title: 'Tenue des tickets par le CI'
description: 'Workflow qui retire du suivi ergonomique le point d''un ticket fermé, et donne à une Pull Request les étiquettes et le jalon des tickets qu''elle ferme sans défaire ce que l''utilisateur a posé : déclencheurs, droits, file, auteur d''une étiquette ; à lire pour modifier ce workflow ou ses scripts.'
applies_to:
  - '.github/workflows/ticket-upkeep.yml'
  - '.github/scripts/Remove-ErgonomyPoint.ps1'
  - '.github/scripts/Sync-PullRequestTickets.ps1'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T19:30:23Z }
---

# Tenue des tickets par le CI

Ce qui découle mécaniquement de l'état d'un ticket est tenu par un workflow, `.github/workflows/ticket-upkeep.yml`, et non par la session qui mène le chantier. Il réalise deux règles : le retrait du point d'un ticket fermé dans le ticket de suivi du harnais ergonomique ([Issues](../../gestion-projet/revue-tickets/issues.md#tickets-de-suivi-des-harnais)), et la reprise, par une Pull Request, des étiquettes ([Lien entre Pull Requests et Issues](../../gestion-projet/revue-tickets/lien-entre-pull-requests-et-issues.md)) et du jalon ([Rattachement à un jalon](../../gestion-projet/depot/rattachement-a-un-jalon.md)) des tickets qu'elle ferme.

- **Alternative écartée (règles laissées à l'agent)** : elles dépendent de la mémoire de chaque session, et n'étaient pas suivies (constaté, #890 : quatre points de tickets fermés encore au suivi ergonomique). Un ticket peut en outre être fermé, ou changer d'étiquette, sans qu'aucune session ne travaille.

## Point d'un ticket fermé

- **Une seule ligne retirée** : la description est relue juste avant d'être réécrite, et tout le reste, la date de la dernière prise en compte en tête, est rendu tel qu'il a été lu.
- **Retraits l'un après l'autre** : une fusion peut fermer plusieurs tickets d'un coup, et GitHub ne réécrit une description qu'en entier. Les retraits partagent donc un groupe de concurrence qui garde toutes les exécutions en attente (`queue: max`), pour la raison et avec l'alternative écartée que donne [Dette qualité au fil de l'eau : workflow du CI](../../gestion-projet/depot/dette-qualite-au-fil-de-l-eau-workflow.md).

## Étiquettes et jalon d'une Pull Request

- **Tickets lus dans GitHub** : les tickets que ferme une Pull Request sont ceux que GitHub lui rattache lui-même (`closingIssuesReferences`), et, dans l'autre sens, `closedByPullRequestsReferences`. GitHub relie aussi des tickets et des Pull Requests de dépôts différents : ceux d'un autre dépôt sont ignorés dans les deux sens, leurs numéros, leurs étiquettes et leurs jalons n'étant pas ceux du dépôt.
  - **Alternative écartée (mots-clés de fermeture cherchés dans la description)** : une seconde lecture de la règle de GitHub, qui s'en écarterait (variantes du mot-clé, lien posé à la main, bloc de code).
- **Ce que l'utilisateur a posé n'est jamais retiré** (exigence de l'utilisateur) : une étiquette ou un jalon n'est retiré, ou remplacé, que si le dernier évènement qui l'a posé est du workflow (`github-actions[bot]`). Une session agit sous le compte de l'utilisateur, dont rien ne la distingue : elle laisse donc au workflow les étiquettes et le jalon d'une Pull Request qui ferme un ticket, faute de quoi ils ne suivraient plus ceux du ticket.
  - **Alternative écartée (liste de ce que le workflow a posé, tenue dans la Pull Request)** : un second état à tenir, quand l'historique de la Pull Request porte déjà l'auteur de chaque pose.
- **Déclenché par la Pull Request et par le ticket** : l'ouverture de la Pull Request et la modification de sa description, où se trouvent les mots-clés, la relient à ses tickets ; un changement d'étiquette ou de jalon d'un ticket ouvert est reporté sur chaque Pull Request ouverte qui le ferme. Seul ce qui diffère est écrit.
- **`pull_request`** : le workflow et ses scripts sont ceux de la branche, comme pour [la dette qualité au fil de l'eau](../../gestion-projet/depot/dette-qualite-au-fil-de-l-eau-workflow.md), si bien qu'une Pull Request qui les modifie les exécute. Seuls l'utilisateur et l'agent poussent une branche dans le dépôt. Une Pull Request venant d'un fork n'a qu'un jeton en lecture : le job y échoue, sans la bloquer.
  - **Pull Request en conflit** : `pull_request` l'ignore ([Intégration continue (CI)](../../gestion-projet/depot/integration-continue-ci.md)). Le push qui résout le conflit, sans lequel elle ne peut pas être fusionnée, déclenche le workflow, qui rattrape ce qu'elle a manqué.
  - **Alternative écartée (`pull_request_target`)** : il s'exécute même en cas de conflit, mais GitHub le bloque par défaut dans les dépôts publics (documentation GitHub, *Securely using pull_request_target*), et l'exécution échoue au démarrage. L'autoriser par une politique d'Actions affaiblirait une protection du dépôt pour un besoin que `pull_request` couvre. Un test du dépôt vérifie qu'aucun workflow ne l'emploie.

## Droits et place dans le CI

Chaque job ne reçoit que les droits qu'il emploie : écrire les tickets pour le premier, les Pull Requests pour le second. Ce que le workflow écrit avec son jeton ne déclenche aucun workflow (documentation GitHub, *Triggering a workflow*) : il ne peut pas se relancer lui-même. Il n'est pas un check requis, puisqu'il ne dit rien du code.
