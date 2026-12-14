---
type: Gouvernance
title: 'Découpage d''une phase et contenu d''un ticket'
description: 'Création des tickets au découpage d''une phase, règles transverses à appliquer au découpage, ajustement du .speckit avant la première release du socle, consolidation d''une phase, contenu d''un ticket, décisions retenues seulement, sans instruction sur la méthode de travail, et rédaction fidèle aux grands principes du projet ; à lire pour découper une phase, rédiger un ticket ou y consigner une décision.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-14T20:30:00Z }
---

# Découpage d'une phase et contenu d'un ticket

Règles de [Suivi par tickets](suivi-par-tickets.md) propres au découpage d'une phase en chantiers et à la rédaction d'un ticket.

- **Création** : le ticket d'un chantier du suivi est créé au moment du **découpage de la phase** en chantiers ; ses sous-tickets, s'il est découpé, le sont au démarrage de son chantier ([Suivi par tickets](suivi-par-tickets.md), découpage au démarrage d'un chantier).
- **Règles transverses au découpage d'une phase** : au découpage d'une phase, l'agent établit comment les règles transverses du `.speckit/` s'appliquent à ce qu'elle produit — non-régression et TDD ([Qualité du code](../gouvernance/qualite-du-code.md)), exploitation des technologies retenues ([Exploitation des technologies retenues](../../contraintes-techniques/exploitation-des-technologies-retenues.md)), analyse des vulnérabilités ([Analyse des vulnérabilités des images Docker](analyse-des-vulnerabilites-des-images-docker.md))… —, en particulier à une nature de livrable qu'aucune phase précédente n'a produite (interface, outil pour agents IA, modèle d'estimation…). Les moyens qu'elles exigent (outillage, jobs du CI) sont portés par un chantier du découpage, ou par un élément d'un ticket, placé avant les chantiers qui en dépendent : un découpage qui les omet est incomplet.
- **Ajustement du speckit avant la première release du socle** : tant que le socle de l'application (`db`, `api` et `frontend`) n'a pas eu sa première release, un ticket qui répercute dans l'application un ajustement du `.speckit/` couvre au plus **une phase non validée**, quel que soit son état (en réalisation, à découper…) ; une phase est **validée** lorsque tous ses chantiers sont terminés et qu'elle a été **consolidée** : les chantiers identifiés par la revue globale de la phase, menée à son terme, ont tous été traités (cf. § Consolidation d'une phase, ci-dessous). Un ajustement qui ne touche que des phases validées fait l'objet d'un **ticket unique**, quel que soit leur nombre. Un ajustement qui touche à la fois des phases validées et des phases non validées fait l'objet d'un **ticket global**, découpé en **sous-tickets** : un pour l'ensemble des phases validées, et un par phase non validée **déjà découpée**. Aucun sous-ticket n'est créé pour une phase pas encore découpée : le contenu qui la concerne figure dans le `.speckit/`, et il est pris en compte lors de son découpage. Après cette première release du socle, cette règle ne s'applique plus : un ticket est traité dans sa globalité, quelle que soit sa portée (une nouvelle fonctionnalité touchant la base, l'infrastructure et le frontend fait l'objet d'une seule PR).
- **Consolidation d'une phase** : lors de la consolidation d'une phase, un ticket est créé pour **chaque chantier identifié**, sans que le suivi ait besoin d'être mis à jour : ces chantiers ont un ticket obligatoire même s'ils ne sont pas listés dans le suivi.

## Contenu d'un ticket

Le **titre** d'un ticket est un libellé libre, qui décrit le chantier : il ne suit **pas** la convention Conventional Commits, réservée aux commits et aux titres de Pull Request (cf. [Conventions de commit](../depot/conventions-de-commit.md)).

Le ticket est plus précis que la ligne du suivi, sans pour autant être un plan d'implémentation. Il reprend **tout ce qui est connu au moment du découpage de la phase et peut influencer l'implémentation du chantier** :

- la liste des **éléments à implémenter** ;
- les **contraintes** propres au chantier (dépendances avec d'autres chantiers et autres conditions préalables, périmètre exclu) ;
- les **éléments techniques déjà statués** pendant ou avant le découpage de la phase.

**Rien de ce que dit déjà le `.speckit/`** (exigence de l'utilisateur) : le ticket ne reprend pas ce que le `.speckit/` dit déjà, et ne prend donc pas le risque de le contredire ; il ne porte que ce qui est propre au chantier.

**Les décisions retenues, pas leur cheminement** (exigence de l'utilisateur, #768) : ce que le ticket porte des décisions de l'utilisateur prises au fil du chantier (ex. une phase de conception ou de maquettes) en est l'**état retenu**, tenu à jour en un seul endroit, remplacé à chaque nouvelle décision ; jamais les décisions intermédiaires, les propositions écartées ni les retours successifs, qui n'apportent rien et polluent le ticket. Une règle qui dépasse le chantier n'y figure pas non plus : elle est consignée dans le `.speckit/` ([Mise à jour du .speckit](../gouvernance/mise-a-jour-du-speckit.md)).

Le ticket **ne décrit jamais comment implémenter** le chantier : la rédaction d'un ticket n'implique **pas** la création du plan d'implémentation, qui relève de l'agent au moment de réaliser le chantier.

**Aucune instruction sur la méthode de travail** (exigence de l'utilisateur) : sauf si c'est l'un des objectifs du ticket, la rédaction d'un ticket, tout comme le brief envoyé à la session qui réalise le chantier ([Chantiers en parallèle](../gouvernance/chantiers-en-parallele.md#sessions-du-lot), brief d'une session), ne contient **aucune** instruction qui guide la méthode de travail de l'agent qui le réalise (ex. concepts à lire, étapes du travail, contrôles à mener, manière de conduire la Pull Request ou sa revue, validation fonctionnelle, le contenu de la Pull Request n'étant pas garanti au moment de la rédaction du ticket). La méthode de travail des agents est définie par le `.speckit/` : l'ajouter au ticket est donc problématique.

**Rédaction fidèle aux grands principes du projet** (exigence de l'utilisateur) : sauf demande **explicite** de l'utilisateur, la rédaction d'un ticket **ne doit pas** inciter à contourner les grands principes du projet (ex. KISS, DRY, YAGNI de [Qualité du code](../gouvernance/qualite-du-code.md), affirmation vérifiée de [Règles de travail de l'agent](../gouvernance/regles-de-travail-de-l-agent.md)). Elle **devrait**, au contraire, inciter à les suivre, sans les nommer explicitement à chaque fois : c'est la formulation même du ticket qui y conduit. Ex. #702 : « conçu pour accueillir ensuite » les données d'incréments à venir incitait à les implémenter d'avance, contre YAGNI.