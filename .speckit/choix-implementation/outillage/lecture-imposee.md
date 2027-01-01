---
type: Choix d'implémentation
title: 'Lecture imposée avant une modification'
description: 'Verrou qui refuse à un agent de modifier un fichier, ou de le commiter, tant qu''il n''a pas lu en entier les documents qui le régissent : état des lectures, version lue, compactage, modification par l''agent lui-même, coût en tokens, limites ; à lire pour modifier les hooks de lecture, ou l''étendue d''un applies_to ou d''un code.'
applies_to:
  - '.claude/hooks/Confirm-DocumentationRead.ps1'
  - '.claude/hooks/DocumentationReads.psm1'
  - '.claude/hooks/TranscriptCompactions.psm1'
  - '.claude/hooks/HookRecords.psm1'
  - '.claude/hooks/Show-SpeckitMoment.ps1'
  - 'scripts/DocumentationMap.psm1'
  - '.claude/settings.json'
generated: { by: claude-code/claude-opus-5-6, at: 2027-01-01T22:13:26Z }
---

# Lecture imposée avant une modification

Une consigne écrite s'oublie, un mécanisme non : les hooks du dépôt imposent à l'agent de Claude Code la lecture que demande `AGENTS.md`. Ils ne la remplacent pas, et ne dispensent d'aucune autre lecture. Leur fonctionnement est décrit par `docs/tech/integration-et-tests/lecture-imposee.md`.

## Ce qui est imposé

- **Documents d'un fichier** : les concepts du `.speckit/` dont `applies_to` le couvre, et les pages de `docs/tech/` dont `code` le couvre. Un seul module calcule cette correspondance (`scripts/DocumentationMap.psm1`), pour les hooks comme pour les scripts qui la listent avant un push : deux calculs finiraient par diverger.
  - **Alternative écartée (liens des pages vers le code comptés aussi)** : le contrôle d'impact les suit, parce qu'une page qui cite un fichier peut devenir fausse ; mais elle ne le régit pas pour autant, et le verrou imposerait des lectures sans rapport avec la modification.
- **Un motif trop large coûte à chaque modification** : `applies_to` et `code` ne couvrent que les fichiers dont la modification exige la lecture du document (ex. `tests/**/*.cs`, et non `tests/**`, qui couvre les captures), et un document lourd qui traite plusieurs sujets est découpé.
- **Lu en entier, dans sa version sur le disque, par l'agent qui modifie** : les hooks enregistrent, par agent, les lignes que l'outil de lecture a réellement données de chaque document, avec l'empreinte de son contenu. Une lecture coupée ou limitée n'est pas une lecture entière, et le refus dit les lignes qui manquent. Un document changé depuis, quelle qu'en soit la cause (`pull`, merge, autre session), n'est à relire que si l'agent modifie de nouveau un fichier qu'il régit. Un sous-agent, qui n'a pas le contexte de la session, a son propre état.
  - **Alternative écartée (date de modification du fichier)** : une bascule de branche la change sans changer le contenu.
  - **Alternative écartée (lectures retrouvées dans la transcription)** : son format est interne à Claude Code, et le verrou cesserait de fonctionner dès qu'il change ([Relevé de consommation : mesure et outillage](../../gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md)).
- **Compactage** : il ne retire du contexte que ce que remplace son résumé. Quand Claude Code a préparé ce résumé à l'avance, les derniers messages, qu'il ne couvre pas, restent tels quels. Seules les lectures sorties du contexte de l'agent compacté sont donc oubliées ; celles que portent les messages conservés comptent toujours. **Dans le doute, une lecture est oubliée** : une relecture inutile vaut mieux qu'un texte disparu tenu pour lu.
  - **Messages conservés, lus dans la transcription** : aucun hook ne les reçoit (`PostCompact` n'a que le déclencheur et le résumé, documentation de Claude Code, *Hooks*), et seule la transcription les nomme. Son format est interne, mais s'y fier n'expose ici à rien : s'il change, ou si elle est illisible, toutes les lectures d'avant le compactage sont oubliées, et le verrou reste sûr.
  - **Alternative écartée (toutes les lectures oubliées à chaque compactage)** : des documents encore dans le contexte sont à relire, et la modification d'un fichier est refusée tant qu'ils ne l'ont pas été.
- **Document que l'agent modifie lui-même** : il n'a pas à le relire s'il en connaissait la version modifiée, puisque celle-ci et la modification sont dans son contexte. Cela vaut pour lui seul, et tant qu'aucun compactage n'en a retiré l'une ou l'autre.

## Quand c'est imposé

- **Verrou avant l'outil de modification** : la modification est refusée, avec le seul chemin des documents qui manquent. Lire du code n'est jamais refusé.
- **Filet avant le commit** : une commande du shell (`sed`, un script) modifie un fichier sans passer par le verrou. Le même contrôle porte donc, à chaque `git commit`, sur tous les changements de la copie de travail, indexés ou non, et sur les fichiers qu'écrivent les outils d'un serveur MCP GitHub. Les fichiers dont le contenu est celui qu'une modification a laissé sous le verrou n'y sont pas contrôlés à nouveau : après un compactage, tout ce qu'il a retiré du contexte serait à relire pour un commit qui n'apporte rien de plus. Ceux qu'un merge apporte ne le sont pas non plus : ils l'ont été sur leur branche.
  - **Alternative écartée (analyse des commandes du shell pour y trouver leurs écritures)** : aucune règle ne le ferait sûrement ; au commit, Git dit exactement ce qui a changé.
  - **Alternative écartée (seuls les fichiers que prend le commit, déduits de la commande)** : ils dépendent de l'index, des options, des chemins cités et de ce que la commande indexe elle-même ; une forme oubliée laisserait passer un fichier sans rien dire. Tous les changements en sont un surensemble simple et sûr.
- **Un contrôle qui échoue refuse** : un verrou qui s'ouvre sur sa propre erreur disparaîtrait sans que personne le voie. Le shell reste disponible pour le réparer.
  - **Alternative écartée (`onFailure: "block"` de Claude Code, qui bloque aussi un hook absent ou trop lent)** : sur un poste sans PowerShell 7, aucune modification ne serait plus possible. Un hook qui dépasse son délai laisse donc passer, et le filet du commit rattrape la modification.

## Coût en tokens

Ce que les hooks ajoutent au contexte est un coût de l'outillage, distinct de celui des lectures, et tenu au plus bas :

- **Silencieux par défaut** : rien n'est écrit quand rien ne manque. Une seule annonce par document et par agent, à la lecture d'un fichier qu'il régit, pour que la lecture précède l'écriture du changement : un refus fait écrire la modification deux fois. Lire un document n'annonce rien.
- **Des chemins, jamais un contenu ni un rappel de règle** : le rappel des moments (`Show-SpeckitMoment.ps1`) suit la même règle, et ne nomme que les concepts que l'agent n'a pas lus dans leur version sur le disque.
  - **Alternative écartée (contenu du document injecté par le hook)** : il serait payé même quand l'agent en a déjà lu une partie, hors de l'outil qui rattache la lecture à son concept dans le relevé.
- **Mesuré** : chaque sortie de hook, avec la modification que son refus a fait perdre, est enregistrée avec la consommation de la session, et le relevé en donne le total ([Relevé de consommation : mesure et outillage](../../gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md)).
- **Aucun cache de la correspondance** : la calculer prend environ deux dixièmes de seconde, et un cache serait à invalider à chaque en-tête modifié.

## Limites

- Les hooks n'existent que dans Claude Code, où le réglage `disableAllHooks` les désactive : un autre agent n'a que la consigne d'`AGENTS.md`.
- Le verrou prévient l'oubli, pas le contournement délibéré : un agent qui indexe un contenu, puis remet dans le fichier celui qui avait été contrôlé, n'est pas arrêté.
- Le verrou garantit que le texte est entré dans le contexte, pas qu'il a été appliqué.
- Un retour en arrière dans la conversation (*rewind*) retire des lectures du contexte sans qu'aucun hook documenté le signale : l'état les tient encore pour faites.
- Un fichier que ne régit aucun document se modifie sans lecture.
