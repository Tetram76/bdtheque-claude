---
type: Gouvernance
title: 'Traitement des relevés de consommation'
description: 'Traitement périodique des relevés de consommation des sessions : relevés réunis, sources d''erreur en tête, correction seulement pour un gain significatif (toujours pour ce qui induit en erreur), une Pull Request au plus, tarifs confrontés à la page officielle, analyse du coût en dollars dans un artefact claude.ai, ticket de suivi ; à lire quand le traitement est dû.'
applies_to:
  - 'scripts/Get-ConsumptionReports.ps1'
  - 'scripts/ConsumptionJudgement.psm1'
  - 'scripts/consumption-parts.json'
  - 'scripts/consumption-prices.json'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T18:24:15Z }
---

# Traitement des relevés de consommation

Les relevés que publient les sessions ([Relevé de consommation d'une session](releve-de-consommation.md)) sont traités plusieurs sources ensemble, à intervalle régulier (exigence de l'utilisateur) : un relevé seul ne dit pas ce qui revient d'une session à l'autre. L'intervalle est hebdomadaire pour commencer, l'utilisateur ne l'ayant pas arrêté définitivement. Le traitement n'est pas un check et ne bloque rien.

## Réunion des relevés

`pwsh ./scripts/Get-ConsumptionReports.ps1 -Since <date de la dernière prise en compte> -Output <fichier du scratchpad>` réunit dans un fichier les relevés publiés depuis cette date, chacun une fois, du plus ancien au plus récent, précédés du tableau des sources d'erreur qu'ils citent (champ `Source :` de leurs erreurs), avec le nombre de relevés et d'erreurs qui citent chacune : la première étape de l'analyse ; avec `-CostData`, il écrit aussi les données de l'analyse du coût en dollars ([Mise en œuvre](#mise-en-œuvre)). Les artefacts expirent au bout de 30 jours : un traitement manqué une semaine, voire deux, retrouve encore les relevés. Le traitement se fait sur le poste comme dans le cloud.

## Analyse

Sur l'ensemble des relevés, dans cet ordre :

1. **Sources d'erreur, en tête** : une source citée par plusieurs relevés comme ayant induit en erreur est corrigée en priorité, parce qu'une erreur coûte plus qu'une lecture inutile (travail repris, push et revue de plus). Une erreur propre à l'agent que plusieurs sessions répètent désigne un cadre à renforcer.
2. **Lecture imposée sans utilité**, d'une session à l'autre : concept du socle qui ne sert jamais, carte trop longue, instructions ou skill qui ne servent pas, contexte qu'un hook injecte en vain. Ce constat, quand il porte sur la forme du `.speckit/` ou d'`AGENTS.md`, est aussi celui sur lequel s'appuie le traitement du [Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md#traitement-des-entrées) : il est corrigé par l'un ou l'autre, jamais deux fois.
3. **Découvertes répétées** : une information que plusieurs sessions ont dû chercher, à consigner là où elle aurait dû se trouver (documentation technique, `.speckit/`, skill, script).
4. **Coûts récurrents** : relectures, résultats lourds (ex. une commande trop verbeuse), sous-agents.

Chaque constat est traité comme un retour de revue ([Revue de code](../revue-tickets/revue-de-code.md)) : contre-vérification dans le dépôt, cause de fond, puis correction, report tracé ou rejet justifié.

- **Un gain significatif, sinon rien** (exigence de l'utilisateur) : on n'optimise pas pour pouvoir dire qu'on a optimisé. Un constat n'appelle une correction que si l'on estime qu'elle apportera un gain significatif ; sinon, il est rejeté avec sa raison, comme tout problème aux conséquences négligeables ([Harnais à la reprise du travail](harnais-a-la-reprise-du-travail.md), objet d'un harnais), et un traitement qui ne trouve rien qui vaille d'être corrigé le constate, sans Pull Request. Le gain estimé est un jugement, établi sur des faits ([Règles de travail de l'agent](regles-de-travail-de-l-agent.md), un jugement est une affirmation) : ce que mesurent les relevés (tokens, dollars, erreurs et leur coût) et la fréquence du constat d'un relevé à l'autre.
  - **Ce qui induit en erreur, toujours** (exigence de l'utilisateur) : corriger une source qui induit en erreur est toujours un gain significatif, quel que soit le nombre de relevés qui la citent.

- **Correction de la forme du `.speckit/`**, du code, des scripts ou de la documentation technique : faite par l'agent ([Maintenance du .speckit](maintenance-du-speckit.md)), sans rien modifier de ce dont l'utilisateur est seul décisionnaire ([Qui décide du contenu](gouvernance-documentaire.md#qui-décide-du-contenu)).
- **Ce qui est hors du dépôt** (instructions et rules globales de l'utilisateur, plugins, environnement cloud) : proposé à l'utilisateur, un point à la fois ([Prise de décision](prise-de-decision.md)).
- **Volume borné** : un traitement au plus par intervalle, en une seule Pull Request de l'agent, qui suit le cycle de toute Pull Request ; ce qu'il ne couvre pas reste dans le ticket de suivi, pour le traitement suivant.

## Analyse du coût en dollars

En plus de l'analyse ci-dessus, chaque traitement établit, puis complète d'un traitement à l'autre, une analyse de la consommation des sessions **en dollars** (exigence de l'utilisateur) :

- **Les tarifs d'abord, confrontés à la page officielle** (décision de l'utilisateur) : avant d'établir l'analyse, chaque traitement compare `scripts/consumption-prices.json` à la [page des tarifs d'Anthropic](https://platform.claude.com/docs/en/about-claude/pricing), modèles, modes et changements annoncés compris, et le met à jour si besoin : un tarif nouveau s'ajoute avec sa date d'effet et sa cause, sans remplacer celui qu'il suit ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#coût-estimé-en-dollars)). Un écart se corrige dans la Pull Request du traitement ; sans écart, la seule date de relevé des tarifs (`checked`) n'en justifie pas une.
- **Au minimum, le lien entre la complexité d'une Pull Request et son coût** : le coût de toutes les sessions qui ont mené une même Pull Request, mis en regard de sa complexité, que ses relevés donnent d'après GitHub ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#coût-de-la-pull-request)).
- **Idéalement, ce qu'a coûté chaque partie de l'application**, selon trois axes à la fois : la partie fonctionnelle (un écran ou une fonctionnalité, ex. la fiche d'un album, les listes, la fusion, la recherche avancée), la couche technique (domaine, API, frontend, base, CI et outillage) et la phase du plan ([`suivi-implementation/`](../../suivi-implementation/index.md)).
- **Le surcoût du relevé** (exigence de l'utilisateur) : le coût d'établir les relevés, que chacun donne ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#coût-estimé-en-dollars)), rapporté au coût de ce qu'ont produit les sessions, pour l'ensemble des sessions et par nature de session.
- **Les orchestrateurs, dans une catégorie dédiée** (exigence de l'utilisateur) : le coût des sessions d'orchestrateur ([Chantiers en parallèle](chantiers-en-parallele.md)) a sa propre catégorie dans l'analyse, et il est compté à part sur chacun de ses axes : il n'entre ni dans le coût des Pull Requests des sessions qu'elles orchestrent, ni dans leur phase, ni dans la répartition entre couches techniques et parties fonctionnelles (décision de l'utilisateur). Une session orchestrée aurait probablement produit exactement le même résultat seule, sans orchestrateur : le coût de l'orchestration ne fait pas partie de celui de son travail.
- **La répartition par modèle, niveau d'effort et mode** (exigence de l'utilisateur) : le coût de toutes les sessions, relevés déjà publiés compris. Un relevé qui n'indique pas le mode ou le niveau d'effort compte en mode lent et au niveau moyen ; un relevé dont l'analyse ne garde pas la répartition, et qui n'est plus accessible, compte tout entier en Opus 5.5, mode lent, niveau moyen.
- **Une estimation suffit** : l'analyse n'exige pas une précision au centime (exigence de l'utilisateur).
- **Dans un artefact claude.ai** (décision de l'utilisateur) : l'artefact porte à la fois les données de l'analyse et leur présentation, privées à l'utilisateur, et chaque traitement l'alimente. Les relevés expirant au bout de 30 jours ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#outillage)), l'artefact garde de chacun ce qu'exige l'analyse, pour toute la durée du projet.
  - **Alternative écartée (fichier de données du dépôt, mis à jour par la Pull Request du traitement)** : un traitement sans rien d'autre à corriger ouvrirait une Pull Request, et une revue Codex, pour ses seules données ([Budget IA](budget-ia.md)).

### Mise en œuvre

- **L'artefact** est le tableau de bord « Coût des sessions en dollars — bdtheque » (`https://claude.ai/artifact/WTy8ytq35GrYVVcLR48g4S`), fait du type *Data* de claude.ai : chiffres clés, coût par nature de session, surcoût du relevé, coût par modèle, niveau d'effort et mode, nuage du coût de chaque Pull Request selon ses lignes modifiées et son tableau, coût par couche technique, par partie fonctionnelle et par phase.
- **Ses données sont un seul fichier JSON cumulatif**, joint à l'artefact, que lisent ses quatre sources (relevés des sessions, Pull Requests, répartition entre fichiers, répartition par modèle), et une archive compressée des mêmes données, les documents de la collection `archive` de sa base, que relit le traitement suivant. À chaque traitement :
  1. l'archive est relue dans un fichier (`db_list` de la collection `archive`, avec `as_file`), hors du contexte de la session, où elle prendrait une place qui grandit à chaque traitement ;
  2. `Get-ConsumptionReports.ps1 … -CostData <nouveau fichier> -PreviousCostData <fichier relu>` y ajoute les relevés réunis, chacun une fois, par son identifiant, une Pull Request prenant l'état que donne son relevé le plus récent. Il refuse une archive incomplète ou dont l'empreinte SHA-256 diffère, qui perdrait les relevés des traitements précédents, et écrit à côté du nouveau fichier les documents de la nouvelle archive (`<nouveau fichier>.archive-<n>.json`) ;
  3. le nouveau fichier est joint à l'artefact (`upload_asset`) ; l'adresse et la date de mise à jour (`updated`) de ses quatre sources, les documents de la collection `datasets` de sa base, sont remplacées (`db_write`), et les documents de la nouvelle archive y sont écrits, `archive/<n>` (`db_write_files`) ; puis l'ancien fichier est supprimé (`delete_asset`).
  - **Alternative écartée (relecture du fichier joint, `read_asset`)** : l'outil refuse de rendre une réponse de plus de 300 000 octets, que le fichier a dépassés en un mois (constaté le 29 décembre 2026), et ne lit pas un fichier texte par morceaux, ni un fichier compressé.
  - **Alternative écartée (lignes enregistrées dans la base de l'artefact)** : une source de ce type est bornée à 1 000 lignes, que la durée du projet dépasse.
- **La correction d'un relevé déjà publié** : un relevé ne se réécrit pas. Ceux d'avant les tarifs datés (sans mode ni niveau d'effort) ont compté une version absente des tarifs du 2 décembre 2026, Opus 5.6 ou Sonnet 5.6, au tarif d'une autre version : `Get-ConsumptionReports.ps1` la chiffre à nouveau, d'après les tokens que donne le relevé, au tarif en vigueur à sa date, et ramène dans la même proportion le coût du relevé lui-même et la part de chaque fichier. Relire de tels relevés ne rétablit donc jamais leurs anciens coûts.
- **Le surcoût du relevé** est la somme des coûts des relevés rapportée à celle des coûts du travail des mêmes sessions, celles dont le relevé donne le coût du relevé ; une session dont le relevé ne le donne pas n'y entre pas.
- **La répartition par modèle, niveau d'effort et mode** porte sur toutes les sessions, dont elle donne la part des orchestrateurs dans une colonne à part.
- **Le coût d'une Pull Request** est la somme du coût des sessions dont le relevé la nomme, celles d'orchestrateur exceptées ; sa complexité, ses lignes ajoutées et retirées et ses fichiers modifiés.
- **Les axes d'un fichier** sont déduits de son chemin par `scripts/consumption-parts.json` : sa couche technique et sa partie fonctionnelle, la première règle dont le motif le désigne. Un fichier de l'application qu'aucune règle de partie ne désigne tombe dans « Transverse » : le traitement complète alors les règles, à mesure que l'application grandit. **La phase** d'une session est le jalon de sa Pull Request ; une session sans Pull Request est « Hors Pull Request ». Le coût d'une session d'orchestrateur n'est ni réparti entre fichiers ni rattaché à un jalon : il forme sa propre ligne, « Orchestrateurs », sur chacun des trois axes.

## Ticket de suivi

Le harnais tient son ticket de suivi (étiquettes `consumption-audit` et `harness`, type `Task`, [Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais)), créé par le premier traitement s'il n'existe pas. Aucun contrôle automatique ne réécrit sa description : seule y figure la date de la dernière prise en compte, mise à jour à chaque traitement, puis les points relevés à corriger. Un point est retiré dès que son traitement est acquis.
