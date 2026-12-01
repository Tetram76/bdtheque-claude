---
type: Gouvernance
title: 'Contrôle de cohérence fonctionnelle'
description: 'Contrôle hebdomadaire de la cohérence de toute l''application, au sein des familles d''écrans et de points d''entrée de même nature et pour chaque règle transversale : sources confrontées, classement des écarts, suites, trace ; à lire quand le contrôle est dû ou demandé.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-01T21:21:00Z }
---

# Contrôle de cohérence fonctionnelle

Chaque Pull Request vérifie qu'un écran ou un point d'entrée est conforme à **son** concept du `.speckit/`. Aucune ne vérifie que des éléments de **même nature** se comportent de la même façon, ni qu'une même règle se présente partout de même : une divergence naît du code, ou de deux concepts rédigés à des moments différents, chacun conforme à lui-même. Le contrôle de cohérence fonctionnelle, mené chaque semaine par l'agent (exigence de l'utilisateur), la cherche dans **toute l'application** : consultation, administration, aide contextuelle, API et outil pour agents IA.

- **Alternative écartée (workflow planifié du CI)** : la confrontation demande la lecture et le jugement de l'agent, et un écart de classe B la décision de l'utilisateur, ce qu'aucune exécution sans eux ne fournit.
- **Alternative écartée (agent planifié, sans l'utilisateur)** : il demanderait des identifiants de plus pour un travail que la session qui reprend le travail fait avec le `.speckit/` chargé.

## Ce qui est confronté

- **Au sein d'une famille** : les éléments de même nature, comparés entre eux sur chaque axe qui les concerne. Exemples de familles : fiches de la consultation ; listes présentées comme la bibliographie d'un auteur (fiches d'un auteur et d'un univers) ; recherche simple et recherche avancée ; fiches de saisie en page, panneaux latéraux, saisie dans la ligne ([Saisie selon l'entité](../../visuel/listes/saisie-selon-l-entite.md)) ; listes et dialogues de l'administration ; points d'entrée de l'API et de l'outil pour agents IA de même nature (lecture, écriture sous version, suppression avec impact). Exemples d'axes : modification concurrente (réponse, actions offertes) ; erreur métier (champ en cause, message, focus) ; mentions obligatoire ou facultatif ; unicité sans tenir compte de la casse ni des accents ; texte trop long ; création sur place ; enregistrement, annulation et retour ; dates de la fiche ; suppression et son impact.
- **Transversalement** : une même donnée ou une même règle partout où elle apparaît, quelle que soit la partie. Exemples : libellé d'un album ou d'une édition et ISBN présenté ; ordres de présentation ; appartenance à la collection ; données absentes ; présentation des erreurs ([Présentation des erreurs](../../fonctionnel/presentation-des-erreurs.md)) ; règles d'accès, communes à l'interface web et à l'outil pour agents IA ; mesure d'audience ; déclinaison par thème ; aide contextuelle au regard de ce que fait l'écran.

Familles et axes ne sont pas une liste close : un écran ou un point d'entrée nouveau rejoint la famille de sa nature, et un élément appartient à autant de familles que d'axes le concernent.

Pour chaque famille et chaque axe transversal, trois sources sont confrontées : le `.speckit/` (`fonctionnel/`, `visuel/`, `modele-metier/`), le code, et les tests qui fixent le comportement.

## Classement des écarts

- **A — le code s'écarte du `.speckit/`** : un défaut, dont la correction est un ticket, étiqueté `ergonomy-audit` dès sa création ([Issues](issues.md), cause de fond ; [tickets ouverts par un harnais](issues.md#tickets-de-suivi-des-harnais)) ; sa Pull Request est soumise à la validation fonctionnelle s'il change ce que l'utilisateur voit ([Validation fonctionnelle](validation-fonctionnelle.md)).
- **B — des éléments de même nature divergent sans que le `.speckit/` dise pourquoi** : un point fonctionnel, qui revient à l'utilisateur ([Prise de décision](../gouvernance/prise-de-decision.md)). Le contrôle ne lui pose **aucune question** (exigence de l'utilisateur) : il ouvre, pour chaque écart B, un ticket, étiqueté `ergonomy-audit` dès sa création comme celui d'un A, qui porte l'écart, les éléments en cause, la résolution que propose l'agent et sa raison. La décision est demandée par la **session qui réalise ce ticket**, au démarrage de son chantier, avec un visuel de l'état actuel et de la proposition qui ne change que le point en cause : l'utilisateur confirme ou corrige la proposition. Elle est aussitôt consignée dans le ticket, dans ses termes, et sa Pull Request l'écrit d'abord dans le concept concerné, puis la réalise.
  - **Alternative écartée (questions posées par la session du contrôle, une à une ou réunies sur une page)** : toutes les questions d'un contrôle arrivent alors dans la même session, ce que l'utilisateur refuse, quelle que soit leur forme (exigence de l'utilisateur, #409).
- **C — l'écart est justifié** : le `.speckit/` en donne la raison. Rien n'est fait.

Le contrôle lui-même ne modifie ni le `.speckit/` ni le code, et n'a pas de Pull Request : ne pouvant rien corriger lui-même, il fait de chacune de ses suites un ticket, réalisé par sa propre Pull Request ([Issues](issues.md#décision-de-créer-un-ticket)). Plusieurs écarts d'une même cause font un seul ticket, qui porte cette cause ([Qualité du code](../gouvernance/qualite-du-code.md), la cause de fond). Il se termine quand la date de sa prise en compte est écrite dans la description de son ticket (§ Trace). Dans un lot de chantiers en parallèle, il n'est pas compté comme un chantier du lot, mais exécuté comme tel : la session qui le mène, avec les autres harnais qui ne font que cataloguer en tickets ce qu'ils identifient, occupe une des places des chantiers menés en même temps ; ses suites, elles, y sont candidates comme tout ticket ouvert ([Chantiers en parallèle](../gouvernance/chantiers-en-parallele.md#harnais)).

**Jalon d'une suite** (exigence de l'utilisateur) : un ticket créé par le contrôle est rattaché, dès sa création, au jalon le plus récent des tickets à l'origine de l'écart ; si ce jalon est déjà fermé, au jalon en cours, celui de la première version non publiée ([Versions et releases](../depot/versions-et-releases.md)) ; si aucun jalon n'est relevé parmi ces tickets, le ticket ne reçoit pas non plus de jalon.

Une raison qui manque ou qui faillit fait d'un écart un B, jamais un C : une question de trop coûte une réponse à l'utilisateur, un écart réel classé C reste dans l'application sans que personne le voie.

- **Décrit n'est pas justifié** : un concept qui décrit le comportement d'un élément sans dire pourquoi il diffère de sa famille ne justifie rien.
- **Raison jugée** : la raison doit viser exactement cet écart, et non un cas voisin ou une généralité, et les faits sur lesquels elle repose doivent tenir encore. Une raison douteuse, imprécise ou périmée fait de l'écart un B, dont le ticket cite le passage.
- **Aucun C silencieux** : chaque C est présenté à l'utilisateur dans le message qui conclut le contrôle, avec le passage cité et ce qui, selon l'agent, le fait couvrir l'écart, et non dans le ticket de suivi, qui ne porte que ce qui reste à corriger (§ Trace) ; un C que l'utilisateur conteste devient un B.
- **Revu au changement** : un C est revu dès que change le concept qui porte sa raison, ou l'un des éléments en cause ; il n'est pas signalé de nouveau tant que rien ne change.

## Cohérence tenue dans la durée

Une règle commune confirmée (A corrigé, B tranché) est mise en œuvre **une seule fois**, par un composant ou un mécanisme partagé de tous les éléments concernés ([Frontend](../../choix-implementation/socle/frontend/index.md), composants communs ; [Erreurs métier, fonctionnelles et techniques](../../choix-implementation/ecritures/erreurs-metier-fonctionnelles-et-techniques.md), points centraux) : écrite une fois, elle ne peut plus diverger. Les tests propres à chaque élément fixent son usage de ce mécanisme ([Outillage de développement](../../choix-implementation/outillage.md), règle d'un chantier d'écran). Une règle qui ne se partage pas est fixée par les tests de chaque élément, et c'est le contrôle suivant qui détecte une divergence.

- **Alternative écartée (test paramétré sur toute une famille, énumérée depuis les routes)** : les familles se recouvrent, un élément en ayant plusieurs ; un tel test devient un cadre de test, avec un adaptateur par élément, les écarts C en conditions, et une énumération qui casse dès qu'un élément nouveau n'a pas encore le sien (KISS, [Qualité du code](../gouvernance/qualite-du-code.md)).

## Moment et proportion

- **Dû** chaque semaine calendaire (du lundi au dimanche, ISO 8601), à la reprise du travail ([Harnais à la reprise du travail](../gouvernance/harnais-a-la-reprise-du-travail.md)), ou à la demande de l'utilisateur, qui vaut le contrôle de la semaine.
- **Proportion** ([Budget IA](../gouvernance/budget-ia.md)) : le contrôle porte sur ce qui a changé sur `main` depuis le **début du jour** de la dernière prise en compte (§ Trace), dans le code comme dans le `.speckit/`. La date ne dit pas quel état de `main` le contrôle précédent a revu, quand d'autres Pull Requests ont été fusionnées le même jour : repartir du début de ce jour fait au pire revoir une famille déjà revue, jamais omettre une famille changée. Chaque famille dont un élément a changé est revue entière ; chaque axe transversal dont une occurrence a changé est revu partout où il apparaît. Le premier contrôle, sans prise en compte précédente, porte sur toute l'application. Sans aucun changement, il se réduit à le constater, et à mettre à jour la date de la prise en compte.

## Trace

Le ticket de suivi du harnais fonctionnel (étiquettes `ergonomy-audit` et `harness`, [Issues](issues.md#tickets-de-suivi-des-harnais)), sans jalon, que ne réalise aucune Pull Request ([Versions et releases](../depot/versions-et-releases.md)), porte dans sa **description**, que l'agent réécrit, un état, pas un historique ([Issues](issues.md#tickets-de-suivi-des-harnais)) : traitement acquis par la fermeture du ticket d'une suite. Un écart C est présenté à l'utilisateur à la fin du contrôle, une décision consignée dans le ticket de son écart. En propre à ce harnais, pendant le contrôle, « Contrôle en cours » tient la place de la ligne `Dernière prise en compte : <date>`, écrit **avant** lui : une autre session qui reprend le travail la même semaine le voit, et ne le refait pas.

Le ticket reste ouvert.
