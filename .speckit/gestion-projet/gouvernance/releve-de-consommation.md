---
type: Gouvernance
title: 'Relevé de consommation d''une session'
description: 'Relevé que toute session publie à la fin de son chantier ou de sa tâche : qui et quand, nature de la session, jugement (utile, inutile, induit en erreur), publication ; à lire avant de publier son relevé.'
applies_to:
  - 'scripts/Submit-SessionConsumption.ps1'
  - 'scripts/ConsumptionJudgement.psm1'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-28T13:40:00Z }
---

# Relevé de consommation d'une session

**Amélioration continue** (exigence de l'utilisateur) : les tokens consommés par les sessions sont optimisés, pour que chaque token consommé serve vraiment à quelque chose. Chaque session fournit pour cela un relevé de ce qu'elle a consommé. Elle n'optimise rien elle-même : le but du relevé n'est pas d'optimiser immédiatement, mais de collecter des informations, pour les traiter plus tard, plusieurs sources ensemble, à intervalle régulier ([Traitement des relevés de consommation](traitement-des-releves-de-consommation.md)).

Ce harnais est distinct du [Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md) (décision de l'utilisateur) : celui-ci mesure le coût fixe du `.speckit/` et d'`AGENTS.md`, quand le relevé porte sur ce que les sessions consomment réellement, code, documentation technique, skills, mémoire et sorties des outils compris.

## Qui et quand

- **Toute session** (exigence de l'utilisateur) : chantier ou non, orchestrateur et sessions des harnais d'un lot compris ([Chantiers en parallèle](chantiers-en-parallele.md)), sur le poste comme dans le cloud.
- **À la fin de son chantier**, une fois la clôture et le ménage faits, ou à son abandon ; pour une session sans chantier, à la fin de sa tâche. Une session qui enchaîne plusieurs tâches publie un relevé par tâche : chacun couvre ce qui suit le précédent.
- **L'orchestrateur d'un lot**, à la fin de chacune des tâches qu'il orchestre (décision de l'utilisateur) : chaque fois qu'un chantier ou une session de harnais du lot se termine, il publie son relevé, ou le complète, et non seulement à la fin de ses propres tâches, pour que ce qu'il a consommé pour chacune soit relevé avec elle.
- **Une tâche découpée en sous-tâches** (exigence de l'utilisateur), parce qu'elle a une grande quantité du `.speckit/` à lire (`AGENTS.md`, quantité à lire) : la tâche devient l'orchestrateur de ses sous-tâches, mais sa consommation reste mesurée en globalité, celle de ses sous-tâches incluse. Elle mène donc chaque sous-tâche par un sous-agent qu'elle lance, et publie un seul relevé, qui couvre la tâche entière. Un sous-agent convient à une sous-tâche si le relevé en donne le même détail que pour la session (exigence de l'utilisateur), ce qu'il fait : la partie chiffrée le détaille dans son propre contexte, avec les mêmes tableaux ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#partie-chiffrée)), et le coût estimé compte ses requêtes ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#coût-estimé-en-dollars)).
  - **Alternative écartée (sous-tâche menée dans une session à part)** : chaque session publie son propre relevé, et la consommation de la tâche se trouverait éclatée entre plusieurs, qu'aucun outil ne réunit.
- **Proportionné** : le relevé d'une session courte est court. Il est un constat, pas une analyse : l'analyse est celle du traitement, sur plusieurs relevés.

## Contenu

### Partie chiffrée

Produite par `scripts/Get-SessionConsumption.ps1`, d'après ce que le hook du dépôt a enregistré de la session ([Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md#outillage)). Chaque appel d'outil y est rangé dans l'une de deux familles (exigence de l'utilisateur) :

- **Imposé** : ce qu'on a forcé la session à consommer, c'est-à-dire `AGENTS.md` et les instructions du dépôt, la carte, le socle et les autres concepts du `.speckit/`, la documentation technique, les skills ;
- **Découvert** : ce qu'elle a dû découvrir par elle-même, c'est-à-dire le code et les tests, les autres fichiers, les recherches, les commandes, le web, les sous-agents.

Ce que la partie chiffrée mesure, et comment (rangement des fichiers, coût estimé en dollars, coût de la Pull Request), est dans [Relevé de consommation : mesure et outillage](releve-de-consommation-mesure-et-outillage.md).

### En-tête

L'en-tête du relevé dit ce que la session a fait, pour que le traitement compare les sessions de même nature et rattache chaque relevé au travail qu'il mesure, ce que ne fait plus la branche, une fois le ménage de la session fait :

- la **nature** de la session, d'après ce qu'elle a fait, avec ou sans Pull Request :
  - `chantier` : elle a réalisé un ou plusieurs tickets ;
  - `harnais` : elle a mené un harnais, ou modifié l'outillage d'un harnais ;
  - `orchestrateur` : elle a orchestré un lot de chantiers ;
  - `question` : toute autre tâche, y compris une demande de l'utilisateur sans ticket qui aboutit à une Pull Request (ex. une règle du `.speckit/` qu'il fait préciser) ;
- ses **tickets**, exigés pour un chantier, et sa **Pull Request**.

### Jugement de la session

Écrit par la session, en cinq sections, dans cet ordre, que `Submit-SessionConsumption.ps1` exige :

- **`## Utile`** : ce qui lui a servi, imposé ou découvert, et à quoi ;
- **`## Inutile`** : ce qu'elle a lu ou reçu sans qu'il lui serve, chaque point commençant par ce qui le lui a imposé, puis sa raison en une ligne : `[socle]`, `[carte]`, `[moment : <moment de la table d'AGENTS.md>]`, `[applies_to : <fichier modifié>]`, `[renvoi]` (un passage lu qui y renvoyait), `[instructions]`, `[hook]` ou `[choix]` (la session elle-même). C'est ce qui désigne la règle qui impose trop ;
- **`## Découvert faute de l'avoir reçu`** : ce qu'elle a dû chercher par elle-même alors qu'on aurait pu le lui donner, et où cela aurait dû se trouver ;
- **`## Induit en erreur`** (exigence de l'utilisateur) : chaque erreur ou fausse piste, un point par erreur, qui dit ce qui s'est passé (hypothèse fausse, code repris, question inutile, commande inadaptée) et comment elle s'en est aperçue (test ou CI en échec, retour de revue, correction de l'utilisateur, contradiction trouvée dans une lecture), suivi de quatre champs, un par ligne, que le traitement réunit d'un relevé à l'autre :
  - `Source :` la source, désignée précisément (fichier et section, outil, commande), ou `propre à l'agent` ;
  - `Nature :` `fausse ou périmée`, `ambiguë`, `contradictoire` (avec une autre source), `manquante`, `trompeuse` (une sortie d'outil qui a mal orienté), `inadaptée à l'environnement` (juste sur le poste, fausse dans le cloud, ou l'inverse) ou `propre à l'agent` ;
  - `Règle qui aurait dû l'éviter :` la règle du `.speckit/`, du skill ou de l'outil qui, appliquée, l'aurait évitée, ou `aucune` ;
  - `Coût :` tours, tokens, travail repris, pushes, exécutions du CI, revues.

  Chaque champ tient sur sa propre ligne, en sous-point ou non : la soumission et le traitement le lisent ainsi, par la même définition (`scripts/ConsumptionJudgement.psm1`), si bien qu'un champ accepté à la soumission est toujours compté au traitement.

  Une erreur n'est dite induite par une source que si la session cite le passage de cette source qui la justifiait ; sinon, elle est propre à l'agent, et relevée comme telle. Une erreur propre que plusieurs sessions répètent montre un cadre qui ne les en protège pas, ce que le champ `Règle qui aurait dû l'éviter` désigne ([Issues](../revue-tickets/issues.md#décision-de-créer-un-ticket), raison d'être d'un ticket) ;
- **`## Détours`** : hypothèses invalidées, essais, commandes en échec, et ce qu'ils ont coûté. La partie chiffrée aide à les retrouver (relectures, résultats les plus lourds).

Le jugement s'en tient aux faits, chacun vérifié dans la session elle-même ([Règles de travail de l'agent](regles-de-travail-de-l-agent.md), vérifier avant d'affirmer) : chaque point désigne ce qu'il juge, et une section sans objet le dit (« Rien. »).

**Un relevé est public**, comme tout artefact d'un dépôt public : il ne porte ni secret ni donnée personnelle. Les scripts remplacent par `~` le dossier personnel de l'utilisateur, qui porte son nom, dans tout le relevé.

## Publication

1. `pwsh ./scripts/Get-SessionConsumption.ps1 -Scratchpad <dossier scratchpad de la session>` donne la partie chiffrée, que la session lit pour écrire son jugement.
2. Le jugement est écrit dans un fichier du scratchpad.
3. `pwsh ./scripts/Submit-SessionConsumption.ps1 -Scratchpad <dossier scratchpad> -Judgement <fichier du jugement> -Kind <nature> [-Issue <tickets>] [-PullRequest <numéro>]` réunit les deux parties, vérifie la forme du jugement (sections, champs des erreurs, ce qui a imposé chaque lecture inutile) et les soumet.

Un relevé que GitHub refuse, ou trop volumineux, reste dans `consumption/report.md` du scratchpad, et les enregistrements restent au relevé suivant : la session le dit à l'utilisateur, avec la cause.
