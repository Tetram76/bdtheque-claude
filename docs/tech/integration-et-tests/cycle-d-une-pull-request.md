---
title: 'Cycle d''une Pull Request'
description: 'Cette page explique les scripts qui contrôlent une Pull Request avant un push, avant sa revue et avant sa fusion, et celui qui la clôt après la fusion : ce que chacun vérifie, d''où il tient ses réponses et comment lire son verdict ; à lire pour comprendre un refus de ces scripts ou pour les modifier.'
code:
  - 'scripts/PullRequestCycle.psm1'
  - 'scripts/Test-PushReadiness.ps1'
  - 'scripts/Test-PullRequestReadiness.ps1'
  - 'scripts/Get-CodexBudget.ps1'
  - 'scripts/Complete-PullRequest.ps1'
---

# Cycle d'une Pull Request

Une Pull Request doit remplir de nombreuses conditions avant d'être poussée, relue puis fusionnée, et sa fusion est suivie de plusieurs gestes de clôture. Tout ce qui, dans ce parcours, ne demande aucun jugement est confié à quatre scripts PowerShell, que l'agent lance sur le poste comme dans une session cloud. Les raisons de leur conception sont dans [Cycle d'une Pull Request confié à des scripts](../../../.speckit/choix-implementation/outillage/cycle-d-une-pull-request.md), et les règles qu'ils appliquent dans [Règle de merge](../../../.speckit/gestion-projet/revue-tickets/regle-de-merge-non-regression-porte-de-qualite-et-revue-codex-obligatoires.md).

```powershell
./scripts/Test-PushReadiness.ps1                                        # avant un push
./scripts/Test-PullRequestReadiness.ps1 -PullRequest 920 -For Review    # avant de la passer en « prête pour la revue »
./scripts/Get-CodexBudget.ps1                                           # avant de demander une revue par un commentaire
./scripts/Test-PullRequestReadiness.ps1 -PullRequest 920 -For Merge     # avant la fusion
./scripts/Complete-PullRequest.ps1 -PullRequest 920 -Comments <dossier> # après la fusion
```

## Lire un verdict

Les trois premiers scripts écrivent une ligne par contrôle, suivie au besoin de ses détails, puis une conclusion. Chaque ligne commence par l'état du contrôle :

| État | Ce qu'il signifie |
| --- | --- |
| `ok` | La condition est remplie. |
| `to do` | Elle ne l'est pas, et le détail dit ce qui manque. |
| `unreadable` | Le script n'a pas pu établir l'état, par exemple parce que GitHub a refusé la requête. Il faut relancer le script, et non passer outre. |
| `info` | Le script donne une information qu'il ne peut pas juger, comme la liste des concepts à avoir lus. |

Le script se termine avec le code 0 seulement si aucun contrôle n'est `to do` ni `unreadable`. Les fonctions communes, dont celles qui exécutent un contrôle et écrivent son résultat, sont dans [`PullRequestCycle.psm1`](../../../scripts/PullRequestCycle.psm1). Elles appellent GitHub par `Invoke-Gh`, du module [`GitHub.psm1`](../../../.github/scripts/GitHub.psm1), qui tente trois fois une requête avant de la déclarer en échec.

## Avant un push

[`Test-PushReadiness.ps1`](../../../scripts/Test-PushReadiness.ps1) compare la branche à `origin/main`, qu'il met d'abord à jour. Il vérifie que tout est commité, que la branche contient `main`, que chaque page de cette documentation qui décrit un fichier modifié a changé ou qu'un commit dit pourquoi elle ne change pas, qu'une modification du `.speckit/` a son entrée dans `log.md`, et que les cartes reprennent la description de chaque document. Il liste aussi les concepts qui régissent les fichiers modifiés, sans pouvoir dire si l'agent les a lus.

Les autres contrôles dépendent de la Pull Request de la branche, que le script cherche lui-même. Les entrées de la [dette au fil de l'eau](controles-periodiques.md) qui portent sur un fichier modifié doivent être traitées dans sa description. La mention de Codex, qui lance une tâche payante partout où elle est écrite, ne doit figurer ni dans les messages des commits, ni dans le titre, ni dans la description. Enfin, quand la Pull Request n'est plus un brouillon, un push déclenche une revue : le script refuse donc si une revue est déjà en cours ou si le budget de Codex est épuisé.

On peut lui donner en arguments les fichiers des textes sur le point d'être publiés, comme la future description. Il y cherche aussi la mention de Codex, et y lit le traitement de la dette à la place de la description publiée.

## Avant la revue et avant la fusion

[`Test-PullRequestReadiness.ps1`](../../../scripts/Test-PullRequestReadiness.ps1) lit tout sur le commit de tête de la Pull Request. Aux deux moments, il vérifie trois conditions :

- La Pull Request n'est pas en conflit avec `main`. GitHub calcule cette réponse après chaque changement ; le script l'attend quelques secondes, puis déclare l'état illisible.
- Tous les checks ont réussi, et chaque check que le Ruleset de `main` exige s'est présenté. Quand un check a été relancé, seule sa dernière exécution compte.
- L'analyse de SonarQube Cloud est celle du commit de tête, sa porte de qualité est réussie, et il ne reste aucun problème ouvert ni aucun point sensible à revoir. Le script donne la clé, la règle et l'emplacement de chacun.

Avant la revue, il vérifie en plus que la branche contient `main` et que le budget de Codex permet une revue. Avant la fusion, il vérifie que la Pull Request n'est plus un brouillon et que Codex a approuvé le commit de tête.

L'approbation de Codex prend deux formes. Un commentaire de conclusion nomme le commit revu, et suffit s'il nomme le commit de tête. Une réaction 👍 sur la description, elle, ne nomme aucun commit. Le script ne l'accepte donc que si le tableau de suivi que Codex tient dans un commentaire de la Pull Request indique que sa dernière revue terminée portait sur le commit de tête et n'a rien trouvé.

## Le budget de Codex

Codex signale par un commentaire que sa limite d'usage est atteinte, sans dire laquelle. [`Get-CodexBudget.ps1`](../../../scripts/Get-CodexBudget.ps1) lit ces signalements sur toutes les Pull Requests et en déduit la fin du délai : cinq heures après le dernier signalement, ou le mardi suivant à minuit, heure de Paris, quand deux signalements espacés d'au moins cinq heures se suivent sans aucune revue entre eux. Quand les cinq heures sont passées mais qu'aucune revue n'a eu lieu depuis, le script demande de lire le signalement, dont seul le texte peut trancher.

## Après la fusion

L'agent rédige le commentaire de clôture de chaque ticket dans un fichier nommé d'après son numéro, comme `891.md`, puis lance [`Complete-PullRequest.ps1`](../../../scripts/Complete-PullRequest.ps1) sur leur dossier. Les tickets concernés sont ceux que la description ferme par un mot-clé (`Closes #891`) et ceux des fichiers.

Le script vérifie d'abord que la Pull Request est fusionnée, que chaque ticket est fermé et que chacun a son commentaire. S'il manque quoi que ce soit, il échoue sans rien écrire. Il publie ensuite chaque commentaire, verrouille le ticket, supprime la branche distante, puis verrouille la Pull Request. Une branche qui a reçu d'autres commits que ceux de la Pull Request est conservée, et le script échoue pour le signaler.

Si une étape échoue, on relance la même commande : le script reconnaît un commentaire déjà publié, un verrou déjà posé et une branche déjà supprimée.

## Invariants à préserver

- Un état qui n'a pas pu être lu, ou qui l'a été en partie, n'est jamais présenté comme favorable.
- Les scripts n'emploient que l'API REST de GitHub, la seule qu'une session cloud puisse appeler.
- `Complete-PullRequest.ps1` n'écrit rien avant d'avoir tout vérifié, et ne publie jamais deux fois un commentaire.

[`PullRequestCycleScriptTests`](../../../tests/Bdtheque.Infrastructure.Tests/PullRequestCycleScriptTests.cs) vérifie ces comportements avec un faux `gh` et un faux `curl`.
