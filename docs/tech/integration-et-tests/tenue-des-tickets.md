---
title: 'Tenue des tickets'
description: 'Cette page explique le workflow qui retire du ticket de suivi ergonomique le point d''un ticket fermé, et qui donne à une Pull Request les étiquettes et le jalon des tickets qu''elle ferme ; à lire pour comprendre une étiquette ou un jalon posé, gardé ou retiré par le CI, ou pour modifier ce workflow.'
code:
  - '.github/workflows/ticket-upkeep.yml'
  - '.github/scripts/Remove-ErgonomyPoint.ps1'
  - '.github/scripts/Sync-PullRequestTickets.ps1'
---

# Tenue des tickets

Certaines informations de GitHub découlent entièrement de l'état d'un ticket : la liste des suites du contrôle ergonomique qui restent ouvertes, ou les étiquettes et le jalon d'une Pull Request, qui sont ceux des tickets qu'elle ferme. Le workflow [`ticket-upkeep.yml`](../../../.github/workflows/ticket-upkeep.yml) les tient à jour, pour qu'elles ne dépendent pas de la mémoire de la session qui mène un chantier. Les raisons de sa conception sont dans [Tenue des tickets par le CI](../../../.speckit/choix-implementation/outillage/tenue-des-tickets.md).

Le workflow compte deux jobs, et chaque évènement qui le déclenche n'en exécute qu'un :

| Évènement | Job exécuté | Effet |
| --- | --- | --- |
| Un ticket est fermé. | `Remove the point of the closed ticket` | Le point du ticket est retiré du ticket de suivi du harnais ergonomique. |
| Une Pull Request vers `main` est ouverte, rouverte ou passée en « prête pour la revue », reçoit un push, ou sa description change. | `Labels and milestone of the pull request` | Cette Pull Request reçoit les étiquettes et le jalon des tickets qu'elle ferme. |
| Un ticket ouvert gagne ou perd une étiquette ou un jalon. | `Labels and milestone of the pull request` | Chaque Pull Request ouverte qui ferme ce ticket suit le changement. |

Aucun de ces jobs n'est un check requis. Pour un évènement d'une Pull Request, le workflow et ses scripts sont ceux de sa branche : une Pull Request qui les modifie les met donc elle-même à l'épreuve. Pour un évènement d'un ticket, ce sont ceux de `main`.

GitHub n'exécute pas ce workflow pour une Pull Request en conflit avec `main`. Le push qui résout le conflit le déclenche, et la Pull Request reçoit alors les étiquettes et le jalon qu'elle n'avait pas pu recevoir. Sur une Pull Request venant d'un fork, le jeton du workflow ne peut que lire : le job échoue, sans empêcher la fusion.

## Le point d'un ticket fermé

Le ticket de suivi du contrôle ergonomique liste les suites encore ouvertes, une par ligne, sous la forme `- #<numéro> <titre>`. [`Remove-ErgonomyPoint.ps1`](../../../.github/scripts/Remove-ErgonomyPoint.ps1) retrouve ce ticket par ses deux étiquettes, `ergonomy-audit` et `harness`, puis retire la ligne du ticket fermé. Il garde tout le reste de la description à l'identique, y compris la date de la dernière prise en compte. Quand le ticket fermé n'y figure pas, il n'écrit rien. Quand il ne trouve pas le ticket de suivi, il échoue, pour ne pas laisser croire que le point a été retiré.

Une fusion peut fermer plusieurs tickets à la fois, et GitHub ne sait réécrire une description qu'en entier. Chacun de deux retraits simultanés pourrait donc rétablir la ligne que l'autre vient de retirer : le groupe de concurrence du job les exécute l'un après l'autre et garde toutes les exécutions en attente (`queue: max`).

## Les étiquettes et le jalon d'une Pull Request

[`Sync-PullRequestTickets.ps1`](../../../.github/scripts/Sync-PullRequestTickets.ps1) demande à GitHub quels tickets la Pull Request fermera à sa fusion, tels que GitHub les déduit des mots-clés de fermeture de la description ou d'un lien posé à la main. Il ignore ceux d'un autre dépôt, de même que, pour un ticket qui change, les Pull Requests d'un autre dépôt qui le ferment. Il en déduit ce que la Pull Request doit porter :

- Ses étiquettes sont celles de tous ces tickets réunis.
- Son jalon est celui de son ticket quand elle n'en ferme qu'un. Quand elle en ferme plusieurs, dont l'un au moins a un jalon, c'est celui de la version en cours, c'est-à-dire le jalon ouvert dont le numéro de version est le plus petit. Sinon, elle n'a pas de jalon.

Le script compare ensuite cet état à celui de la Pull Request, et n'écrit que ce qui diffère. Il ajoute toujours une étiquette qui manque, et pose toujours le jalon attendu sur une Pull Request qui n'en a pas. Avant de retirer une étiquette en trop, ou de remplacer ou retirer un jalon, il lit en revanche l'historique de la Pull Request, où GitHub garde l'auteur de chaque pose. Si la dernière pose est celle du workflow, dont les évènements portent l'auteur `github-actions[bot]`, il fait le changement ; sinon, quelqu'un a fait ce choix, et le script le respecte.

Les agents agissent sur GitHub sous le compte de l'utilisateur. Une étiquette qu'un agent poserait lui-même sur une Pull Request passerait donc pour un choix de l'utilisateur, et y resterait même si le ticket la perdait. C'est pourquoi les agents laissent ce travail au workflow dès que la Pull Request ferme un ticket.

## Invariants à préserver

- Le workflow ne réagit jamais à l'évènement `pull_request_target`, que GitHub bloque par défaut dans les dépôts publics : l'exécution échouerait au démarrage, sans aucun job. [`WorkflowEventsTests`](../../../tests/Bdtheque.Infrastructure.Tests/WorkflowEventsTests.cs) le vérifie pour tous les workflows.
- Une étiquette ou un jalon que le workflow n'a pas posé en dernier n'est jamais retiré ni remplacé.
- Le retrait d'un point ne change aucune autre ligne du ticket de suivi.
