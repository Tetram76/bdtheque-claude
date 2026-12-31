---
type: Choix d'implémentation
title: 'Cycle d''une Pull Request confié à des scripts'
description: 'Scripts qui contrôlent une Pull Request avant le push, la revue et la fusion, disent si le budget de Codex permet une revue, et font la clôture après la fusion : ce qu''ils lisent, ce qui reste à l''agent, un état illisible jamais favorable ; à lire pour modifier ces scripts.'
applies_to:
  - 'scripts/PullRequestCycle.psm1'
  - 'scripts/Test-PushReadiness.ps1'
  - 'scripts/Test-PullRequestReadiness.ps1'
  - 'scripts/Get-CodexBudget.ps1'
  - 'scripts/Complete-PullRequest.ps1'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T16:27:12Z }
---

# Cycle d'une Pull Request confié à des scripts

Les gestes déterministes du cycle d'une Pull Request sont faits par des scripts de `/scripts/`, un par moment, en un seul appel de l'agent : chaque geste fait à la main coûte au moins une requête au modèle, avec tout son contexte (#887).

| Moment | Script | Ce qui reste à l'agent |
| --- | --- | --- |
| Avant un push | `Test-PushReadiness.ps1`, avec les textes sur le point d'être publiés | lire les concepts listés, corriger, écrire le motif d'une page inchangée, exécuter les contrôles locaux |
| Avant le passage en « prête pour la revue » | `Test-PullRequestReadiness.ps1 -For Review` | juger les problèmes relevés |
| Avant un commentaire qui demande une revue | `Get-CodexBudget.ps1` | lire un signalement que le script ne sait pas interpréter |
| Avant la fusion | `Test-PullRequestReadiness.ps1 -For Merge` | conversations de revue, validation de l'utilisateur, faux positif sur la signature |
| Après la fusion | `Complete-PullRequest.ps1` | rédiger le commentaire de clôture de chaque ticket, retirer sa branche locale et son worktree |

Les règles que ces scripts appliquent restent celles des concepts de `gestion-projet/` ; chaque geste n'est décrit qu'à un endroit, et les skills appellent le script au lieu d'en détailler les commandes.

## Un état illisible n'est jamais favorable

- **Trois issues, une seule favorable** : chaque contrôle est favorable, à traiter, ou illisible ; le script ne réussit que si tous sont favorables. Une requête refusée, une liste incomplète (GitHub annonce plus de checks qu'il n'en donne) ou une réponse sans valeur (conflit pas encore calculé) sont illisibles, et l'échec d'un contrôle n'empêche pas les autres de répondre.
- **Checks attendus lus dans le Ruleset** : un check requis qui ne s'est jamais présenté bloque comme un check en échec. **Alternative écartée (liste écrite dans le script)** : une seconde liste, qui se périmerait à chaque check ajouté.
- **👍 rattaché au commit de tête** : le 👍 de Codex ne désigne aucun commit ([Revue Codex](../../gestion-projet/revue-tickets/revue-codex-bloquante.md)). Le script ne le retient que si le tableau de suivi que Codex tient sur la Pull Request dit, dans son état lisible par une machine, que sa dernière revue terminée, sans constat, est celle de ce commit. Un commentaire de conclusion qui désigne le commit suffit seul. Cet état n'est pas documenté par Codex : s'il disparaît, le script refuse, et l'agent juge d'après le déroulé de la revue. **Alternative écartée (comparer la date du 👍 à celle du push)** : une revue commencée avant le push peut se conclure après lui.
- **Clôture vérifiée avant d'être écrite** : rien n'est publié tant que la fusion, la fermeture de chaque ticket et la présence de chaque commentaire ne sont pas établies. Le script se relance sans rien refaire : un commentaire identique déjà publié n'est pas publié de nouveau. La branche distante n'est supprimée que si elle porte encore le commit de tête de la Pull Request.

## API REST de GitHub seule

Les scripts n'emploient que l'API REST, partout : la session cloud refuse GraphQL, et l'exigence de garder les commandes du poste ([Écriture du code](../../gestion-projet/gouvernance/ecriture-du-code.md)) porte sur ce qui y fonctionne déjà, non sur des scripts nouveaux, qu'un seul chemin permet de tester une fois.

- **Tickets fermés par la Pull Request, d'après les mots-clés de sa description**, faute de `closingIssuesReferences` en REST. Ce que cette lecture manquerait (ticket relié à la main) est couvert par les commentaires que l'agent a rédigés, un fichier par ticket ; ce qu'elle trouverait en trop arrête le script avant toute écriture. La [tenue des tickets](tenue-des-tickets.md), qui s'exécute dans le CI, garde GraphQL.
- **Listes paginées par le script** : derrière le proxy d'une session cloud, `gh api --paginate` peut s'arrêter à la première page sans le dire.
- **SonarQube Cloud lu par `curl`**, présent sur le poste comme en session cloud, avec un délai maximal. **Alternative écartée (`Invoke-RestMethod`)** : sur le poste, sans route IPv6, .NET attend une vingtaine de secondes avant chaque repli en IPv4.
