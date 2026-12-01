---
type: Gouvernance
title: 'Traitement des relevés de consommation'
description: 'Traitement périodique des relevés de consommation des sessions : relevés réunis, analyse sur plusieurs sources, sources d''erreur en tête, ticket de suivi, une Pull Request au plus ; à lire quand le traitement est dû.'
applies_to:
  - 'scripts/Get-ConsumptionReports.ps1'
  - 'scripts/ConsumptionJudgement.psm1'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-01T19:31:30Z }
---

# Traitement des relevés de consommation

Les relevés que publient les sessions ([Relevé de consommation d'une session](releve-de-consommation.md)) sont traités plusieurs sources ensemble, à intervalle régulier (exigence de l'utilisateur) : un relevé seul ne dit pas ce qui revient d'une session à l'autre. L'intervalle est hebdomadaire pour commencer, l'utilisateur ne l'ayant pas arrêté définitivement. Le traitement n'est pas un check et ne bloque rien.

## Réunion des relevés

`pwsh ./scripts/Get-ConsumptionReports.ps1 -Since <date de la dernière prise en compte> -Output <fichier du scratchpad>` réunit dans un fichier les relevés publiés depuis cette date, chacun une fois, du plus ancien au plus récent, précédés du tableau des sources d'erreur qu'ils citent (champ `Source :` de leurs erreurs), avec le nombre de relevés et d'erreurs qui citent chacune : la première étape de l'analyse. Les artefacts expirent au bout de 30 jours : un traitement manqué une semaine, voire deux, retrouve encore les relevés. Dans le cloud, `gh run download`, qu'emploie le script, n'a pas encore été essayé : le traitement se fait d'abord sur le poste.

## Analyse

Sur l'ensemble des relevés, dans cet ordre :

1. **Sources d'erreur, en tête** : une source citée par plusieurs relevés comme ayant induit en erreur est corrigée en priorité, parce qu'une erreur coûte plus qu'une lecture inutile (travail repris, push et revue de plus). Une erreur propre à l'agent que plusieurs sessions répètent désigne un cadre à renforcer.
2. **Lecture imposée sans utilité**, d'une session à l'autre : concept du socle qui ne sert jamais, carte trop longue, instructions ou skill qui ne servent pas, contexte qu'un hook injecte en vain.
3. **Découvertes répétées** : une information que plusieurs sessions ont dû chercher, à consigner là où elle aurait dû se trouver (documentation technique, `.speckit/`, skill, script).
4. **Coûts récurrents** : relectures, résultats lourds (ex. une commande trop verbeuse), sous-agents.

Chaque constat est traité comme un retour de revue ([Revue de code](../revue-tickets/revue-de-code.md)) : contre-vérification dans le dépôt, cause de fond, puis correction, report tracé ou rejet justifié.

- **Correction de la forme du `.speckit/`**, du code, des scripts ou de la documentation technique : faite par l'agent ([Maintenance du .speckit](maintenance-du-speckit.md)), sans rien modifier de ce dont l'utilisateur est seul décisionnaire ([Qui décide du contenu](gouvernance-documentaire.md#qui-décide-du-contenu)).
- **Ce qui est hors du dépôt** (instructions et rules globales de l'utilisateur, plugins, environnement cloud) : proposé à l'utilisateur, un point à la fois ([Prise de décision](prise-de-decision.md)).
- **Volume borné** : un traitement au plus par intervalle, en une seule Pull Request de l'agent, qui suit le cycle de toute Pull Request ; ce qu'il ne couvre pas reste dans le ticket de suivi, pour le traitement suivant.

## Ticket de suivi

Le harnais tient son ticket de suivi (étiquettes `consumption-audit` et `harness`, type `Task`, [Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais)), créé par le premier traitement s'il n'existe pas. Aucun contrôle automatique ne réécrit sa description : seule y figure la date de la dernière prise en compte, mise à jour à chaque traitement, puis les points relevés à corriger. Un point est retiré dès que son traitement est acquis.
