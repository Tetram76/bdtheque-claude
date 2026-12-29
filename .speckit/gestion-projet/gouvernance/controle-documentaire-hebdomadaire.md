---
type: Gouvernance
title: 'Contrôle documentaire hebdomadaire'
description: 'Contrôle hebdomadaire du coût de lecture du .speckit et d''AGENTS.md (taille de la lecture imposée et de chaque fichier, budgets, descriptions), rien de bloquant, ticket de suivi, traitement jugé sur l''usage que mesurent les relevés de consommation, par restructuration ou réécriture à sens égal, borné à une Pull Request par semaine ; à lire quand le traitement est dû ou pour modifier le contrôle.'
applies_to:
  - '.github/workflows/documentation-audit.yml'
  - '.github/scripts/Measure-Speckit.ps1'
  - '.github/scripts/Update-DocumentationAudit.ps1'
  - '.github/scripts/GitHub.psm1'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T21:06:16Z }
---

# Contrôle documentaire hebdomadaire

L'agent est le principal lecteur du `.speckit/` et d'`AGENTS.md`, qu'il lit en partie à chaque conversation et en partie à chaque chantier ([Maintenance du .speckit](maintenance-du-speckit.md), format OKF). Ce qu'il lit lui coûte des tokens : le bundle doit rester optimisé pour lui, comme le code ([Écriture du code](ecriture-du-code.md#code-optimisé-pour-lagent)), et sa forme peut toujours être restructurée pour en réduire le coût ([Maintenance du .speckit](maintenance-du-speckit.md)). Le contrôle documentaire (`.github/workflows/documentation-audit.yml`) vérifie chaque semaine cette optimisation : taille des fichiers et tokens consommés par leur lecture (exigence de l'utilisateur).

- **Périmètre** (décision de l'utilisateur) : le `.speckit/`, tous ses fichiers, et `AGENTS.md`. La documentation technique (`docs/tech/`) n'en fait pas partie : elle s'adresse d'abord à un lecteur humain ([Rédaction de la documentation technique](redaction-de-la-documentation-technique.md#rédaction)).

## Ce qui est relevé

Chaque semaine, et à la demande, sur `main`, la taille en octets de chaque fichier du périmètre, et celle de la **lecture imposée** à chaque conversation : `AGENTS.md`, la carte qu'elle lit (l'`index.md` de la racine, ceux de ses dossiers et ceux de `gestion-projet/`) et le socle. Les budgets ne portent que sur les fichiers Markdown (concepts, cartes, journaux), que le traitement peut restructurer. Les autres fichiers, les maquettes et leurs scripts, sont mesurés dans le résumé, pour que leur poids et sa croissance restent visibles, mais n'ont ni budget ni entrée : ils sont du contenu dont l'utilisateur est seul décisionnaire ([Qui décide du contenu](gouvernance-documentaire.md#qui-décide-du-contenu)), qu'aucune restructuration de la forme ne réduit. Une entrée est un point à corriger, désigné par sa nature et son fichier, jamais par un nombre, qui change à chaque modification : une entrée reste la même d'une semaine à l'autre.

| Entrée | Point à corriger | Budget |
| --- | --- | --- |
| `startup` | la lecture imposée dépasse son budget | 150 000 octets |
| `map <fichier>` | une carte, simple liste de descriptions, dépasse le budget du socle | 8 000 octets |
| `socle <fichier>` | un concept du socle, lu à chaque conversation, dépasse son budget | 8 000 octets |
| `size <fichier>` | tout autre fichier dépasse le budget d'un concept | 20 000 octets |
| `description <fichier>` | la description d'un concept, la ligne de la carte qui le présente, est trop longue | 400 caractères |

La mesure n'est pas au token près, mais elle doit rester suffisamment fiable (exigence de l'utilisateur) : la taille en octets en tient lieu, parce que les tokens la suivent d'assez près, ce qu'une mesure du rapport entre les deux a établi sur le bundle (§ Outillage). Les budgets sont des valeurs de départ, fixées sur le bundle mesuré : la lecture imposée le dépasse d'environ un quart (près de 193 000 octets) ; les concepts de plus de 20 000 octets réunissent plusieurs sujets, que leurs sections séparent (de cinq à six sections pour `organisation-de-l-api.md`, `documentation-technique.md` et `chantiers-en-parallele.md`) ; un concept du socle compte en moyenne environ 4 200 octets, que son budget laisse doubler. Ils peuvent être adaptés selon ce qu'apprend le contrôle, toujours en conformité avec son objectif ([Qualité du code](qualite-du-code.md), harnais adaptables). Les mesures elles-mêmes (lecture imposée par partie, fichiers les plus coûteux) sont dans le résumé de l'exécution, et non dans le ticket, qui ne porte que les points à corriger.

**Un budget est un seuil d'alerte, et non une mesure du gaspillage** (décision de l'utilisateur) : ce qui compte est ce que les sessions font de leur lecture, et non ce qui leur est imposé. Un fichier qui dépasse son budget mais sert aux sessions qui le lisent ne leur coûte rien d'inutile. Le dépassement désigne où regarder ; l'usage, que mesurent les relevés de consommation ([Relevé de consommation d'une session](releve-de-consommation.md)), dit s'il y a quelque chose à corriger.

## Rien ne bloque

- Le contrôle n'est **pas un check requis**. Son job de notification n'échoue que pour notifier l'utilisateur qui a créé le workflow : une fois pour une entrée nouvelle, absente de la liste précédente ; son job de mesure, que sur un problème technique ([Intégration continue (CI)](../depot/integration-continue-ci.md), notification d'un harnais). La première exécution pose la référence, sans rien de nouveau.
- **Aucun outil n'écrit dans le dépôt ni n'ouvre de Pull Request** ([Budget IA](budget-ia.md)) : le contrôle ne tient qu'un ticket ; une correction est une Pull Request de l'agent.

## Ticket de suivi

Le contrôle tient ses entrées dans le ticket de suivi du harnais documentation (étiquettes `documentation-audit` et `harness`, type `Task`, [Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais)), dont il réécrit la description à chaque exécution. Seule une exécution sur `main` tient le ticket : une exécution lancée sur une autre branche, pour essayer une modification du contrôle ou du `.speckit/`, ne laisse ses relevés que dans son journal et son résumé. Comme pour le harnais qualité, un appel refusé par GitHub est retenté ([Dette qualité au fil de l'eau : workflow du CI](../depot/dette-qualite-au-fil-de-l-eau-workflow.md), appels retentés), sauf la création du ticket : faite par GitHub avant une réponse en erreur, elle serait faite deux fois, si bien qu'une création refusée fait échouer l'exécution, et la suivante crée le ticket.

## Traitement des entrées

Au moment que fixe [Harnais à la reprise du travail](harnais-a-la-reprise-du-travail.md), chaque entrée est traitée comme un retour de revue ([Revue de code](../revue-tickets/revue-de-code.md)) : contre-vérification, cause de fond, puis correction, report tracé ou rejet justifié. Comme pour le contrôle qualité, une entrée est soit **à corriger**, soit **non pertinente** ([Contrôle qualité hebdomadaire](../depot/controle-qualite-hebdomadaire.md#traitement-des-entrées)).

- **Usage mesuré d'abord** (décision de l'utilisateur) : avant de juger une entrée, le traitement réunit les relevés de consommation encore disponibles (`Get-ConsumptionReports.ps1`, [Traitement des relevés de consommation](traitement-des-releves-de-consommation.md#réunion-des-relevés)) et relève, pour chaque fichier de l'entrée, ce que les sessions en ont dit dans leurs sections « Utile » et « Inutile ».
  - Un fichier que des sessions ont jugé inutile, la lecture imposée par le socle ou la carte (`[socle]`, `[carte]`), est corrigé en priorité là où il ne sert pas : sortie du socle, renvoi à la table des moments, carte restructurée.
  - Un fichier dont tout le contenu sert aux sessions qui le lisent ne perd aucun contenu pour son seul dépassement : la réécriture de certains passages à sens égal (ci-dessous) est envisagée, et il n'est découpé que si un chantier peut alors n'en lire qu'une partie ; s'il n'y a lieu ni de le réécrire ni de le découper, l'entrée est non pertinente, et rejetée avec cette raison.
  - Un fichier dont aucun relevé ne parle est jugé sur sa taille, seul indice disponible, ce que dit la Pull Request du traitement.
- **Lecture imposée (`startup`)** : elle se juge à la part que les sessions ont déclarée inutile, et non à son seul volume. En retirer ce qui sert ne ferait que reporter sa lecture sur la session, qui irait le chercher elle-même, pour un coût au moins égal ; le réécrire à sens égal (ci-dessous) en réduit le coût sans rien en retirer.
- **Correction de la forme** : la cause d'un coût est presque toujours la forme du bundle, que l'agent restructure sans validation préalable ([Maintenance du .speckit](maintenance-du-speckit.md)). C'est le cas d'un concept qui traite plusieurs sujets, découpé, d'une carte trop longue, restructurée selon les règles de la carte, d'un concept au socle qui ne vaut qu'à un moment du travail, désigné par la table des moments d'`AGENTS.md`, d'une description raccourcie à ce qui dit quand le concept s'applique, d'une redite remplacée par un renvoi. Rien de ce dont l'utilisateur est seul décisionnaire n'est modifié, ajouté ni retiré sans son accord ([Qui décide du contenu](gouvernance-documentaire.md#qui-décide-du-contenu)) : un concept de `fonctionnel/`, `visuel/` ou `contraintes-techniques/` peut être découpé ou déplacé, mais son texte n'est réduit, même à sens égal, que sur la décision de l'utilisateur.
- **Réécriture à sens égal** (exigence de l'utilisateur) : le traitement envisage aussi de réécrire certains passages des fichiers de l'entrée, pour éviter les redites ou simplifier les formulations. L'objectif est de dire la même chose avec moins de tokens.
  - **Aucune perte de sens ni de signification** : chaque passage réécrit est comparé à l'original, dont il garde chaque règle, condition, exception, raison et nuance ([Mise à jour du .speckit](mise-a-jour-du-speckit.md), le sens, pas la formulation). Dans le doute, le passage reste tel quel.
  - **Jamais de langage télégraphique** : le texte réécrit reste fait de phrases complètes. Le gain vient des redites et des tournures lourdes, jamais des mots nécessaires à la phrase.
  - **Réorganisation possible** : la réécriture peut passer par la réorganisation du concept, ou de plusieurs concepts, si elle permet un vrai gain sans perte de sens.
- **Volume borné** : un traitement par exécution du contrôle au plus, en une seule Pull Request de l'agent, qui suit le cycle de toute Pull Request ; ce qu'il ne couvre pas reste au traitement suivant.
- **Report** : seulement pour une entrée que la Pull Request du traitement ne peut vraiment pas corriger (décision de l'utilisateur, dépendance), par un ticket étiqueté `documentation-audit` dès sa création ([Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais), tickets ouverts par un harnais).
- **Rejet** : une entrée non pertinente est exclue par `Measure-Speckit.ps1`, où l'exclusion est ajoutée avec sa raison, pour que le contrôle suivant ne la relève plus. Une entrée jugée sur un contenu qui sert y garde la taille à laquelle elle a été jugée : au-delà, elle est de nouveau relevée, et jugée de nouveau.

## Outillage

- **Taille en octets**, mesurée par le CI sur les fichiers eux-mêmes : déterministe, sans service extérieur, sans clé, sans coût.
  - **Alternative écartée (tokens comptés par l'API de comptage d'Anthropic, `/v1/messages/count_tokens`)** : le comptage est gratuit (documentation d'Anthropic, *Token counting*), mais l'API n'accepte un appel que d'une organisation qui a des crédits (aide d'Anthropic, *How do I pay for my Claude API usage?*). Seuls les crédits mensuels de l'abonnement Max de l'utilisateur en donnent sans paiement (aide d'Anthropic, *Monthly API credits for Max, Ultra, and Team plans*), et cet abonnement doit revenir à Pro, qui n'en donne pas, quand le projet sera assez mûr (décision de l'utilisateur) : le harnais s'arrêterait alors sans que rien ne change dans le dépôt.
- **Rapport entre la taille et les tokens, mesuré** : les tokens des 327 fichiers Markdown du périmètre ont été comptés une fois par cette API, sous le tokenizer de `claude-opus-5-5`, soit 564 067 tokens pour 1 412 290 octets. Le bundle compte 2,50 octets par token, et la lecture imposée 2,49. Fichier par fichier, parmi ceux d'au moins 2 000 octets, 8 sur 10 restent entre 2,39 et 2,61 (± 4,5 %), et les écarts extrêmes vont de 2,18 à 2,73. Les caractères ne suivent pas les tokens de plus près (2,14 à 2,65 caractères par token). La taille est donc une mesure suffisamment fiable, et le résumé de l'exécution donne les tokens qu'elle estime, à 2,5 octets par token, pour les seuls fichiers Markdown : le rapport n'a pas été mesuré sur les maquettes, faites de HTML, de CSS et de JavaScript. Les budgets en tokens valent environ 60 000 pour la lecture imposée, 8 000 pour un concept et 3 200 pour un concept du socle.
  - **Mesure refaite à un changement de tokenizer**, dont dépend le rapport (documentation d'Anthropic, *Token counting*, nouveau tokenizer de Claude Opus 4.7), tant qu'un moyen gratuit de compter les tokens existe.
- **Exécuté par le CI**, comme le harnais qualité : le contrôle ne dépend d'aucun outil de la session, sur le poste ou dans le cloud.