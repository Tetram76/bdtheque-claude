---
type: Gouvernance
title: 'Issues'
description: 'Tickets GitHub : type, effort, étiquettes et leur description, tickets de suivi des harnais, décision de créer un ticket à l''initiative d''un agent, recherche d''un ticket existant ; à lire pour créer un ticket ou en décider.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T19:12:01Z }
---

# Issues

Les Issues GitHub (« tickets ») servent à :

- tracer **chaque chantier** du plan d'implémentation (cf. [Suivi par tickets](suivi-par-tickets.md) ci-dessous) ;
- tracer ponctuellement des **bugs** à corriger ou des **fonctionnalités** à implémenter dans le futur, hors plan d'implémentation ;
- porter l'état d'un **harnais**, contrôle périodique de l'application ou du dépôt (§ Tickets de suivi des harnais).

## Type d'un ticket

Tout ticket reçoit, dès sa création, un **type** GitHub (*issue type*), parmi les trois du dépôt (exigence de l'utilisateur) :

- **`Bug`** : un élément de l'**application** déjà réalisé se comporte ou s'affiche autrement qu'attendu, au regard du `.speckit/`, des maquettes, du reste de l'application (ex. un formulaire qui ne pose pas le focus que posent les autres) ou de ce que l'utilisateur en attend sans avoir à le demander. Le ticket décrit un constat ou une cause, sans changement d'exigence.
  - **Le type suit le problème, pas la solution** : un défaut reste un `Bug` même si sa correction ajoute un mécanisme ou retravaille un texte.
  - Qu'un ticket soit une demande de l'utilisateur n'en fait pas une `Feature` : seule compte la nature du travail.
  - `Bug` est réservé à l'application : un défaut de l'outillage du dépôt (test instable, workflow, script) est une `Task`.
- **`Feature`** : un comportement ou une capacité de l'application, visible de l'utilisateur, que le `.speckit/` ne prévoit pas encore : un changement d'exigence, que l'utilisateur décide et qui est écrit dans `fonctionnel/` ou `visuel/` avant sa réalisation ([Gouvernance documentaire](../gouvernance/gouvernance-documentaire.md#qui-décide-du-contenu)).
- **`Task`** : tout ce qui ne change pas le comportement visible de l'application : ticket de suivi d'un harnais, toujours ; chantier technique (outillage, CI, harnais, déploiement, exploitation, sécurité, montée de version) ; travail technique interne, comme celui de la reprise des données.

Un chantier fonctionnel du plan est un `Bug` ou une `Feature` selon la nature du travail à faire ; un chantier technique du plan est une `Task`. Un sous-ticket reçoit le type de son propre contenu, qui peut différer de celui de son ticket parent.

Depuis une session cloud, que son proxy limite à l'API REST, le type et les champs personnalisés d'un ticket se renseignent d'après [Types et champs personnalisés des tickets](types-et-champs-des-tickets.md), qui porte leurs définitions.

## Effort d'un ticket

Tout ticket reçoit, dès sa création, une valeur dans son champ personnalisé `Effort` (exigence de l'utilisateur) : `High`, `Medium` ou `Low`, selon l'ampleur du travail que demande sa réalisation, estimée par l'agent qui crée le ticket. Un ticket de suivi d'un harnais (§ Tickets de suivi des harnais), que ne réalise aucune Pull Request, n'en reçoit pas.

## Étiquettes de sujet

Tout ticket qui porte **directement** sur l'un des sujets ci-dessous reçoit son étiquette dès sa création (exigences de l'utilisateur). Ces étiquettes se cumulent entre elles et avec l'étiquette d'un harnais (§ Tickets de suivi des harnais), sans tenir lieu du type du ticket : un ticket qui porte directement sur plusieurs sujets les reçoit toutes.

| Étiquette | Sujet du ticket |
| --- | --- |
| `documentation` | la documentation, utilisateur ou technique ([Documentation technique](../gouvernance/documentation-technique.md)) : rédaction ou correction de ses pages, références générées, construction, publication ou consultation de son site |
| `ci` | l'intégration continue ([Intégration continue (CI)](../depot/integration-continue-ci.md)) : workflows GitHub Actions, leurs jobs, leurs étapes et leurs scripts, checks requis, quotas et échecs du CI |
| `tests` | les tests : leur écriture ou leur correction (test instable compris), leurs projets, leur outillage, leur couverture et leur exécution |
| `ui` | le visuel de l'application, c'est-à-dire tout ce que son utilisateur voit à l'écran, et non son seul aspect graphique : textes (libellés, formulations, messages), éléments présentés et leur disposition, contrôles et leur parcours au clavier, thèmes, charte graphique, maquettes ([`fonctionnel/`](../../fonctionnel/index.md), [`visuel/`](../../visuel/index.md)) ; un ticket qui ne change que l'API, le domaine ou la base, sans rien changer à ce qui s'affiche, ne la reçoit pas |

Un ticket parent ([Suivi par tickets](suivi-par-tickets.md), découpage au démarrage d'un chantier) porte toutes les étiquettes de ses sous-tickets, et suit celles qu'ils reçoivent (exigence de l'utilisateur).

Seul le sujet propre du ticket compte : un ticket qui change l'application et, au passage, met sa documentation à jour, ajoute ses tests ou adapte un workflow ne reçoit pas l'étiquette correspondante.

## Étiquette `agent`

Tout ticket créé **à l'initiative d'un agent** reçoit l'étiquette `agent` dès sa création (exigence de l'utilisateur) : problème relevé par une session, retour de revue reporté, ticket de suivi ou suite d'un harnais (§ Tickets de suivi des harnais), écart d'un contrôle ergonomique, découpage décidé par l'agent… Un ticket qui porte une **demande de l'utilisateur** ne la reçoit pas, même s'il est rédigé et créé par un agent : une demande de l'utilisateur n'a pas d'étiquette particulière. L'étiquette décrit l'origine du ticket, et se cumule avec ses étiquettes de sujet et de harnais.

## Étiquette `needs-local`

L'étiquette `needs-local` dit une seule chose, sur un ticket comme sur une Pull Request (exigence de l'utilisateur) : le chantier a besoin d'un environnement local, parce qu'une limitation de l'environnement cloud empêche de l'y mener à son terme ([Chantiers en parallèle](../gouvernance/chantiers-en-parallele.md#environnement-dune-session)).

- **Sur un ticket** : à sa création, ou dès que ce besoin est connu. Elle ne dit pas qu'une Pull Request est commencée.
- **Sur une Pull Request** : dès qu'elle ne peut pas être finalisée dans le cloud, où que son chantier ait commencé, sur le poste compris : si la session qui le mène est interrompue, la Pull Request dit ainsi qui est en mesure de la reprendre.
- **Ni un état, ni une priorité** : elle ne dit pas qu'un chantier est en stand-by, ce que dit son rapport d'état, et ne change pas son rang.
- **Retrait** : elle reste tant que le besoin existe, reprise du chantier sur le poste comprise. Les limitations du cloud évoluant, un agent qui constate que le besoin a disparu le signale à l'utilisateur, qui a pu poser l'étiquette lui-même.

## Description des étiquettes

Chaque étiquette que pose le projet porte sur GitHub une description qui résume en une phrase sa règle de pose : qui parcourt la liste des étiquettes, ou en choisit une, sait sans lire ce concept à quels tickets elle va. Elle est en anglais, comme tout contenu technique ([Écriture du code](../gouvernance/ecriture-du-code.md#commentaires-et-langue)), et c'est celle-ci :

| Étiquette | Description sur GitHub |
| --- | --- |
| `documentation` | `Directly about the user or technical documentation` |
| `ui` | `Directly about what the user sees on screen: texts, layout, controls, themes` |
| `tests` | `Directly about the tests: writing, fixing, tooling, coverage, execution` |
| `ci` | `Directly about CI: workflows and their scripts, required checks, quotas, failures` |
| `agent` | `Ticket created on an agent's own initiative, not on a request of the user` |
| `needs-local` | `Ticket or pull request that needs a local environment: it cannot be completed in the cloud` |
| `harness` | `Tracking issue of a harness, never any other ticket` |
| `security-audit` | `Security and dependency-updates harness: tracking issue and tickets opened from it` |
| `quality-audit` | `Code quality harness: tracking issue and tickets opened from it` |
| `ergonomy-audit` | `Ergonomics harness: tracking issue and tickets opened from it` |
| `documentation-audit` | `Documentation harness: tracking issue and tickets opened from it` |
| `consumption-audit` | `Session consumption harness: tracking issue and tickets opened from it` |
| `pentest-audit` | `Penetration testing harness: tracking issue and tickets opened from it` |

- **Workflow qui crée une étiquette** : il lui donne la même description. `gh label create --force` réécrit la description d'une étiquette existante à chaque exécution : une autre description, sur GitHub, serait rétablie par le contrôle suivant.
- Une étiquette ajoutée ou dont la règle change met à jour ce tableau et sa description sur GitHub dans le même mouvement. Les étiquettes par défaut de GitHub, que ce concept ne régit pas, gardent la description que GitHub leur donne.

## Tickets de suivi des harnais

Chaque harnais tient **un** ticket de suivi, que ne réalise aucune Pull Request et qui n'a pas de jalon ([Rattachement à un jalon](../depot/rattachement-a-un-jalon.md)). Il est désigné par ses étiquettes, jamais par son titre, que l'utilisateur peut changer :

| Harnais | Ce que suit son ticket | Étiquette du harnais |
| --- | --- | --- |
| Sécurité et mises à jour ([Mises à jour des dépendances](../depot/mises-a-jour-des-dependances.md)) | vulnérabilités connues | `security-audit` |
| Intrusion ([Test d'intrusion hebdomadaire](../depot/test-d-intrusion-hebdomadaire.md)) | failles relevées par le test d'intrusion de `main` | `pentest-audit` |
| Ergonomie ([Contrôle ergonomique hebdomadaire](controle-ergonomique-hebdomadaire.md)) | état du contrôle ergonomique | `ergonomy-audit` |
| Qualité ([Contrôle qualité hebdomadaire](../depot/controle-qualite-hebdomadaire.md)) | dette qualité du code de `main` | `quality-audit` |
| Documentation ([Contrôle documentaire hebdomadaire](../gouvernance/controle-documentaire-hebdomadaire.md)) | coût de lecture du `.speckit/` et d'`AGENTS.md` | `documentation-audit` |
| Consommation ([Traitement des relevés de consommation](../gouvernance/traitement-des-releves-de-consommation.md)) | points à corriger d'après les relevés de consommation des sessions | `consumption-audit` |

- **Étiquette du harnais** : elle réunit **tous** les tickets d'un harnais, son ticket de suivi comme les chantiers qui le créent ou le font évoluer (exigence de l'utilisateur).
  - **Tickets ouverts par un harnais** : tout ticket qu'ouvre un harnais, ou l'agent qui traite ce qu'il relève (suite d'un contrôle ergonomique, correction d'une dette qualité ou d'une vulnérabilité reportée, montée de version, chantier d'amélioration issu d'une revue de l'existant), reçoit l'étiquette de ce harnais dès sa création, quel que soit le harnais (exigence de l'utilisateur) : le ticket de suivi et ses suites se retrouvent ensemble, sans que l'étiquette `harness` leur soit posée.
- **Étiquette `harness`** : commune aux tickets de suivi, elle n'est portée **que** par eux (exigence de l'utilisateur), jamais par un chantier, fût-il celui d'un harnais : elle les réunit en une liste, à part des chantiers.
- **Jamais fermé** (exigence de l'utilisateur, #801) : un ticket de suivi reste ouvert, même quand il n'a plus rien à suivre ; il n'est fermé ni par le CI ni par personne, quel que soit le harnais. Le contrôle automatique d'un harnais ne le ferme jamais, et rouvre celui qu'il trouve fermé ; un ticket de suivi fermé par qui que ce soit (à la main, par le mot-clé de fermeture d'une Pull Request) est aussitôt rouvert par le workflow `.github/workflows/harness-tracking-issue.yml`, qui le reconnaît à l'étiquette `harness`.
- **Un état, pas un historique** (exigences de l'utilisateur) : la description d'un ticket de suivi se compose de trois parties, dans cet ordre, et de rien d'autre :
  1. la **description du ticket et de son objectif** ;
  2. les **dates utiles au traitement**, l'une sous l'autre : `Dernier contrôle : AAAA-MM-JJ`, écrite par le contrôle automatique du harnais, qui réécrit la description en entier à chaque exécution ; puis `Dernière prise en compte : AAAA-MM-JJ`, ajoutée par l'agent à chaque traitement, que cette réécriture retire. Le harnais sécurité y ajoute le mois de la dernière montée demandée, qu'écrit son contrôle ;
  3. les **points relevés à corriger**.

  Ni décompte, ni compte rendu, ni justification, ni Pull Request, ni point déjà traité : la raison d'un rejet est portée par le mécanisme de l'outil qui l'a relevé (ex. commentaire du marquage dans SonarQube Cloud), celle d'une correction par sa Pull Request ou son ticket.
  - **Alternative écartée (commentaire du ticket à chaque traitement)** : les commentaires s'accumuleraient sans fin sur un ticket qui reste toujours ouvert, alors que seule compte la date du dernier traitement.
  - **Alternative écartée (trace dans un fichier du dépôt)** : elle exigerait un commit sur `main` à chaque traitement, ce qu'interdit [Règle absolue : interdiction de pousser directement sur `main`](../depot/regle-absolue-interdiction-de-pousser-directement-sur-main.md).
  - **Traitement dû** quand la description ne porte pas la ligne `Dernière prise en compte` : aucun traitement n'a suivi le dernier contrôle. [Harnais à la reprise du travail](../gouvernance/harnais-a-la-reprise-du-travail.md) précise ce qui, en outre, rend dû chaque harnais. Le harnais sécurité, seul, ne dépend pas de cette ligne : son traitement est dû tant que sa section « À traiter » n'est pas vide ([Mises à jour des dépendances](../depot/mises-a-jour-des-dependances.md)).
  - **Point traité, aussitôt retiré** : un point corrigé ou rejeté n'est plus à corriger. Dès que son traitement est acquis, c'est-à-dire dès que le contrôle ne le relèverait plus (marquage dans l'outil, fusion sur `main` de la Pull Request qui le corrige ou porte son rejet dans le code), l'agent le retire de la description, sans attendre le contrôle suivant ; ou, quand le contrôle seul sait ce qui reste (ex. vulnérabilités d'une image après une montée de version), il relance le contrôle, qui réécrit la description, puis remet la ligne de sa prise en compte. Retiré plus tôt, un point encore relevé reviendrait au contrôle suivant comme nouveau, et le ferait échouer pour lui.
  - **Harnais sans contrôle automatique** (ergonomie, consommation) : seule la date de la dernière prise en compte y figure. Les points relevés du harnais ergonomique sont les tickets ouverts de ses suites, listés chacun sur sa ligne par leur numéro et leur titre (`- #<numéro> <titre>`), et le CI retire un point à la fermeture de son ticket ([Tenue des tickets par le CI](../../choix-implementation/outillage/tenue-des-tickets.md)) ; ceux du harnais consommation sont les constats de son traitement ([Traitement des relevés de consommation](../gouvernance/traitement-des-releves-de-consommation.md#ticket-de-suivi)).
  - **Dans le concept de chaque harnais**, la trace renvoie à cette règle, sans la redire : il ne précise que ce qui est propre au harnais.
- **Ticket de suivi retrouvé par ses deux étiquettes** : un harnais, comme l'agent, le retrouve par l'étiquette du harnais **et** `harness`, jamais par la première seule, qui désigne aussi ses chantiers. Qui crée un ticket de suivi, harnais ou agent, lui pose les deux, ainsi que `agent` (§ Étiquette `agent`), un ticket de suivi n'étant jamais une demande de l'utilisateur.

## Avant de créer un ticket

### Décision de créer un ticket

L'objectif du projet n'est pas de créer des tickets, mais de produire une application (exigence de l'utilisateur). Avant toute création d'un ticket à l'initiative d'un agent sur un problème ou une amélioration qu'il relève (problème relevé en cours de chantier, retour de revue, suite d'un harnais, revue de l'existant…), l'agent décide d'abord s'il faut un ticket, et seulement ensuite cherche s'il en existe déjà un (§ Recherche d'un ticket existant) :

- **Raison d'être du ticket, établie en premier** (exigence de l'utilisateur) : avant de décider d'un ticket, l'agent se demande pourquoi il en faudrait un. Le besoin d'un ticket a deux origines principales :
  - **la demande a évolué** ;
  - **le code d'origine n'a pas été écrit correctement dès le départ** : c'est alors que le cadre donné à la session responsable de ce code n'était pas bon. Il faut donc que les prochaines sessions aient un cadre qui corresponde mieux au travail qu'on leur demande : l'agent l'améliore, selon [Qui décide du contenu](../gouvernance/gouvernance-documentaire.md#qui-décide-du-contenu).

  L'agent établit aussi dans le code que le problème existe réellement, au lieu de s'en tenir au constat qu'on lui rapporte : un problème que le code gère déjà n'appelle ni correction ni ticket (ex. #565, qui annonçait une panne que le code gérait déjà, fermé sans réalisation).
- **La session qui relève un problème le corrige elle-même**, dans sa Pull Request, même un peu en dehors de son objectif, dès que la correction est à sa portée et reste raisonnable : cette Pull Request porte alors la correction, dite dans sa description.
- **Un ticket seulement quand elle ne peut vraiment pas corriger** : correction trop grosse pour sa Pull Request, décision qui revient à l'utilisateur ([Prise de décision](../gouvernance/prise-de-decision.md)), ou dépendance non remplie (un autre chantier, une version, un déploiement à attendre). Un ticket alors nécessaire est créé sans hésiter, et porte l'analyse de la cause ([Qualité du code](../gouvernance/qualite-du-code.md), la cause de fond).
- **Un constat sans effet réel**, sur l'application ou sur le travail, n'est ni corrigé ni mis en ticket : il est dit dans la Pull Request, ou consigné dans le concept qu'il concerne quand il éclaire un choix (ex. #569, devenu une remarque de [Navigation par initiale : mise en œuvre](../../choix-implementation/api/navigation-par-initiale-mise-en-oeuvre.md)).
- **Revue de l'existant d'une montée de version** : elle se fait dans la Pull Request de la montée, jamais dans un ticket ouvert à sa fusion ([Mises à jour des dépendances](../depot/mises-a-jour-des-dependances.md)).
- **Lot de chantiers en parallèle** : un problème qu'une session signale est soumis à cette règle ; l'orchestrateur ne le transforme pas d'office en ticket ([Sessions d'un lot](../gouvernance/sessions-d-un-lot.md#ce-que-fait-chaque-session), ticket à l'initiative d'une session). Un problème que l'**utilisateur** signale reste un ticket.

Les tickets du plan (découpage d'une phase, sous-tickets d'un chantier découpé, chantiers d'une consolidation, [Suivi par tickets](suivi-par-tickets.md), [Découpage d'une phase et contenu d'un ticket](decoupage-d-une-phase-et-contenu-d-un-ticket.md)) et le ticket de suivi d'un harnais ne relèvent pas de cette décision : leurs propres règles les prescrivent.

### Recherche d'un ticket existant

**Aucun ticket n'est créé sans avoir d'abord cherché s'il en existe déjà un** sur le même sujet, ouvert ou fermé : un doublon disperse le suivi d'un même problème entre plusieurs tickets, et oblige l'utilisateur à le relever.

- La recherche porte sur les tickets du dépôt, **ouverts et fermés**, par plusieurs mots-clés tirés du sujet : nom du test, du fichier ou du symbole en cause, symptôme, écran ou fonctionnalité, numéro du ticket ou de la Pull Request d'origine.
- Un ticket **ouvert** sur le sujet est complété (commentaire : nouvelle occurrence, élément nouveau de la cause ou de la correction) et cité là où le nouveau ticket l'aurait été, au lieu d'en créer un autre.
- Un ticket **fermé** sur le sujet est relu : un problème qui revient après sa correction est un ticket nouveau, qui le cite ; un problème écarté (*not planned*) n'est pas recréé sans élément nouveau.
- La recherche et ce qu'elle a trouvé sont signalés à l'utilisateur avec la création, ou le complément, du ticket.
