---
title: 'Lecture imposée avant une modification'
description: 'Cette page explique comment les hooks du dépôt refusent à un agent de modifier ou de commiter un fichier dont il n''a pas lu les documents, comment ils savent ce qu''il a lu, et ce qu''ils ajoutent à son contexte ; à lire pour comprendre un refus ou une annonce de ces hooks, ou pour les modifier.'
code:
  - '.claude/settings.json'
  - '.claude/hooks/Confirm-DocumentationRead.ps1'
  - '.claude/hooks/DocumentationReads.psm1'
  - '.claude/hooks/HookRecords.psm1'
  - '.claude/hooks/Show-SpeckitMoment.ps1'
  - 'scripts/DocumentationMap.psm1'
---

# Lecture imposée avant une modification

Chaque fichier du dépôt peut être régi par des documents : un concept du `.speckit/` le dit par le champ `applies_to` de son en-tête, une page de cette documentation par son champ `code`. L'agent doit les lire avant de modifier le fichier, et des *hooks* y veillent. Un hook est un script que Claude Code exécute de lui-même à un moment précis d'une session, par exemple avant ou après l'appel d'un outil ; [`.claude/settings.json`](../../../.claude/settings.json) déclare ceux du dépôt. Les règles que ces hooks appliquent, leurs raisons et leurs limites sont exposées dans [Lecture imposée avant une modification](../../../.speckit/choix-implementation/outillage/lecture-imposee.md).

## Le parcours d'une modification

Le schéma suivant, tracé à la main d'après [`Confirm-DocumentationRead.ps1`](../../../.claude/hooks/Confirm-DocumentationRead.ps1), répond à une question : que devient la modification d'un fichier que demande l'agent ?

```mermaid
flowchart TD
    ask["L'agent demande<br/>une modification"] --> governed{"Le fichier a-t-il<br/>des documents ?"}
    governed -- non --> change["La modification a lieu"]
    governed -- oui --> read{"L'agent les a-t-il lus<br/>en entier, dans leur<br/>version actuelle ?"}
    read -- oui --> change
    read -- non --> refuse["Elle est refusée, avec<br/>les chemins à lire"]
    refuse --> reading["L'agent lit ces documents"]
    reading --> ask
```

Les documents d'un fichier sont trouvés par `Get-GoverningDocument`, dans [`DocumentationMap.psm1`](../../../scripts/DocumentationMap.psm1). Les scripts que l'agent lance avant un push, [`Get-SpeckitConcepts.ps1`](../../../scripts/Get-SpeckitConcepts.ps1) et [`Get-TechnicalDocumentationImpact.ps1`](../../../scripts/Get-TechnicalDocumentationImpact.ps1), emploient la même fonction. Le second y ajoute les pages qui citent le fichier par un lien : elles peuvent devenir fausses, mais les hooks n'en imposent pas la lecture.

Le même script s'exécute à cinq occasions :

| Occasion | Ce que fait le hook |
| --- | --- |
| L'agent vient de lire un document. | Il note les lignes lues et l'empreinte du document. |
| L'agent vient de lire un autre fichier. | Il annonce les documents à lire avant de le modifier, une seule fois chacun. La lecture elle-même n'est jamais refusée. |
| L'agent va modifier un fichier par un outil d'édition. | Il refuse la modification s'il manque une lecture. |
| L'agent vient de modifier un fichier par un outil d'édition. | Il note que ce contenu est passé par le contrôle. Si le fichier est un document dont l'agent connaissait la version précédente, il en tient la nouvelle version pour lue. |
| L'agent va commiter, ou écrire dans le dépôt par un outil MCP de GitHub. | Il applique le même contrôle aux fichiers qu'une commande du shell a changés, sans passer par un outil d'édition. |

Un sixième appel suit chaque compactage du contexte, l'opération par laquelle Claude Code remplace une longue conversation par son résumé : les textes lus n'y sont plus, et le hook oublie les lectures de l'agent concerné.

## Ce que l'agent a lu

[`DocumentationReads.psm1`](../../../.claude/hooks/DocumentationReads.psm1) tient l'état des lectures dans le dossier `documentation-reads` du scratchpad, le dossier temporaire de la session. Chaque agent y a son propre dossier, car un sous-agent ne voit pas ce qu'a lu la session qui l'a lancé, ni l'inverse.

Une lecture est enregistrée avec la première et la dernière ligne que l'outil a réellement rendues, et non celles qui lui étaient demandées : une sortie coupée laisse donc des lignes à lire, que le refus nomme. L'enregistrement porte aussi l'empreinte SHA-256 du document. À chaque contrôle, le hook calcule l'empreinte du document présent sur le disque et ne retient que les lectures de cette version. C'est ainsi qu'il voit un document changé par un `git pull`, un merge ou une autre session, sans avoir à surveiller ces opérations. L'empreinte est calculée sur le texte tel que l'outil de lecture le donne, sans marque d'ordre des octets ni retour chariot, si bien qu'un même document a la même empreinte sous Windows et sous Linux.

## Le contrôle d'un commit

Avant un `git commit`, le hook cherche dans la ligne de commande la copie de travail visée, qu'elle soit donnée par `cd` ou par `git -C`, et liste tous les fichiers changés de cette copie, indexés ou non, y compris ceux que Git ne suit pas encore. Il ne cherche pas à savoir lesquels le commit prendra : cela dépend aussi des chemins que cite la commande et de ce qu'elle indexe elle-même avant le commit. Deux sortes de fichiers sont laissées de côté : ceux dont le contenu est celui qu'a laissé un outil d'édition, déjà contrôlés, et, pour un merge, ceux qu'il apporte sans que sa résolution les ait changés.

Un texte passé à une commande n'est pas pris pour une commande : `Get-CommandPart`, dans [`HookRecords.psm1`](../../../.claude/hooks/HookRecords.psm1), retire de la ligne le contenu de ses *here-documents* avant de la découper. La recherche de la copie de travail est faite par `Get-CommitDirectory`, dans le même module, que le [relevé de consommation](releve-de-consommation.md) emploie aussi pour relever les fichiers d'un commit.

## Le rappel des moments

[`Show-SpeckitMoment.ps1`](../../../.claude/hooks/Show-SpeckitMoment.ps1) s'exécute avant les commandes que la table des moments d'[`AGENTS.md`](../../../AGENTS.md) associe à des concepts, comme `git push` ou la création d'une Pull Request. Il nomme ceux de ces concepts que l'agent n'a pas lus dans leur version actuelle, d'après le même état des lectures. Il ne refuse rien, et n'écrit rien quand tout est lu.

## Ce que les hooks ajoutent au contexte

Tout ce qu'écrit un hook entre dans le contexte de l'agent et se paie à chaque requête suivante. Les hooks n'écrivent donc rien quand rien ne manque, et sinon seulement des chemins. Chaque sortie passe par `Write-HookOutput`, qui l'enregistre avec la consommation de la session : sa taille et, pour un refus, celle de la modification refusée, que l'agent devra écrire de nouveau. Le [relevé de consommation](releve-de-consommation.md) en fait une catégorie à part. Cette fonction écarte aussi les répétitions : Claude Code exécute un hook autant de fois qu'une même commande remplit de conditions de sa déclaration, et une marque, dont la création est atomique, ne laisse écrire que le premier.

## Invariants à préserver

- Le contrôle qui précède une modification ou un commit refuse aussi quand il échoue lui-même, en donnant son erreur : un verrou qui s'ouvrirait sur sa propre panne disparaîtrait sans bruit. Les autres occasions ne bloquent rien et enregistrent l'erreur pour le relevé.
- La correspondance entre un fichier et ses documents n'est calculée que dans `DocumentationMap.psm1`.
- L'état des lectures appartient à un agent, jamais à la session entière ; seules les marques des fichiers déjà contrôlés sont communes, car elles disent qu'un contrôle a eu lieu, et non ce que contient un contexte.
- Un hook n'écrit ni contenu de document ni rappel de règle.
