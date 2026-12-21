---
type: Gouvernance
title: 'Relevé de consommation d''une session'
description: 'Relevé que toute session publie à la fin de son chantier ou de sa tâche : consommation imposée ou découverte, utile ou non, coût estimé en dollars et part du relevé lui-même, ce qui l''a induite en erreur ; hook, scripts et conservation en artefact ; à lire avant de publier son relevé.'
applies_to:
  - '.claude/hooks/Write-ConsumptionRecord.ps1'
  - 'scripts/Get-SessionConsumption.ps1'
  - 'scripts/Submit-SessionConsumption.ps1'
  - 'scripts/ConsumptionJudgement.psm1'
  - 'scripts/ConsumptionCost.psm1'
  - 'scripts/consumption-prices.json'
  - '.github/workflows/consumption-report.yml'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-21T12:00:00Z }
---

# Relevé de consommation d'une session

**Amélioration continue** (exigence de l'utilisateur) : les tokens consommés par les sessions sont optimisés, pour que chaque token consommé serve vraiment à quelque chose. Chaque session fournit pour cela un relevé de ce qu'elle a consommé. Elle n'optimise rien elle-même : le but du relevé n'est pas d'optimiser immédiatement, mais de collecter des informations, pour les traiter plus tard, plusieurs sources ensemble, à intervalle régulier ([Traitement des relevés de consommation](traitement-des-releves-de-consommation.md)).

Ce harnais est distinct du [Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md) (décision de l'utilisateur) : celui-ci mesure le coût fixe du `.speckit/` et d'`AGENTS.md`, quand le relevé porte sur ce que les sessions consomment réellement, code, documentation technique, skills, mémoire et sorties des outils compris.

## Qui et quand

- **Toute session** (exigence de l'utilisateur) : chantier ou non, orchestrateur et sessions des harnais d'un lot compris ([Chantiers en parallèle](chantiers-en-parallele.md)), sur le poste comme dans le cloud.
- **À la fin de son chantier**, une fois la clôture et le ménage faits, ou à son abandon ; pour une session sans chantier, à la fin de sa tâche. Une session qui enchaîne plusieurs tâches publie un relevé par tâche : chacun couvre ce qui suit le précédent.
- **L'orchestrateur d'un lot**, à la fin de chacune des tâches qu'il orchestre (décision de l'utilisateur) : chaque fois qu'un chantier ou une session de harnais du lot se termine, il publie son relevé, ou le complète, et non seulement à la fin de ses propres tâches, pour que ce qu'il a consommé pour chacune soit relevé avec elle.
- **Une tâche découpée en sous-tâches** (exigence de l'utilisateur), parce qu'elle a une grande quantité du `.speckit/` à lire (`AGENTS.md`, quantité à lire) : la tâche devient l'orchestrateur de ses sous-tâches, mais sa consommation reste mesurée en globalité, celle de ses sous-tâches incluse. Elle mène donc chaque sous-tâche par un sous-agent qu'elle lance, et publie un seul relevé, qui couvre la tâche entière. Un sous-agent convient à une sous-tâche si le relevé en donne le même détail que pour la session (exigence de l'utilisateur), ce qu'il fait : la partie chiffrée le détaille dans son propre contexte, avec les mêmes tableaux (§ Partie chiffrée), et le coût estimé compte ses requêtes (§ Coût estimé en dollars).
  - **Alternative écartée (sous-tâche menée dans une session à part)** : chaque session publie son propre relevé, et la consommation de la tâche se trouverait éclatée entre plusieurs, qu'aucun outil ne réunit.
- **Proportionné** : le relevé d'une session courte est court. Il est un constat, pas une analyse : l'analyse est celle du traitement, sur plusieurs relevés.

## Contenu

### Partie chiffrée

Produite par `scripts/Get-SessionConsumption.ps1`, d'après ce que le hook du dépôt a enregistré de la session (§ Outillage). Chaque appel d'outil y est rangé dans l'une de deux familles (exigence de l'utilisateur) :

- **Imposé** : ce qu'on a forcé la session à consommer, c'est-à-dire `AGENTS.md` et les instructions du dépôt, la carte, le socle et les autres concepts du `.speckit/`, la documentation technique, les skills ;
- **Découvert** : ce qu'elle a dû découvrir par elle-même, c'est-à-dire le code et les tests, les autres fichiers, les recherches, les commandes, le web, les sous-agents.

Un fichier est rangé d'après ce qu'il est dans le dépôt, pour que la part imposée soit mesurée telle qu'elle est :

- un fichier lu dans un worktree du dépôt (`.claude/worktrees/<nom>/`), le plus souvent supprimé avant le relevé, est le fichier du dépôt dont il est la copie ;
- une commande qui emploie un programme de lecture (`cat`, `Get-Content`…) et nomme le `.speckit/` le lit le plus souvent autrement que par l'outil de lecture de fichiers, qu'exige `AGENTS.md`, mais peut aussi ne faire que le nommer (dans un texte, un chemin passé à un autre programme). Elle est relevée à part, **à vérifier**, avec toute sa sortie, et listée dans le relevé : le traitement dit, en la lisant, si elle est un écart à cette règle. Le relevé ne cherche pas à distinguer ce qu'elle a lu ou lancé d'autre, ce qu'aucune règle d'analyse d'une commande ne fait sûrement ; la lecture d'une copie qu'elle a faite (ex. dans le scratchpad) compte parmi les fichiers lus hors du dépôt ;
- une image, que le modèle lit par carrés de 28 pixels, quelle que soit la taille de son fichier, après l'avoir réduite à la limite du palier de son modèle (documentation de Claude, *Vision* et *Vision coordinates*), est comptée d'après ses dimensions, dans une catégorie à part, et non d'après les octets de ses données, qui la surestiment de plusieurs dizaines de fois.

Pour chaque catégorie, la partie chiffrée donne les tokens estimés et ces tokens multipliés par les requêtes au modèle qui ont suivi le résultat tant qu'il est resté dans le contexte, chaque requête relisant tout le contexte ; le tour encore en cours au moment du relevé compte jusqu'où il est allé. Elle donne le modèle de la session et la durée que couvrent ses enregistrements, et relève aussi les résultats les plus lourds, avec l'outil de chacun (l'outil tient lieu de cible à un appel qui n'en a pas), les appels les plus longs, les appels en échec, les relectures d'un fichier que la session n'a pas modifié entre-temps, comptées sur les seules lignes déjà lues (lire la suite d'une sortie coupée n'est pas une relecture), pour chaque sous-agent, les tokens de sa dernière requête et ses appels d'outils (aucun hook ne reçoit le total de ses tokens, que la documentation de Claude Code réserve à sa télémétrie), puis, dans son propre contexte, le même détail que pour la session : catégories avec leurs tokens multipliés par ses propres requêtes, résultats les plus lourds, commandes à vérifier, appels les plus longs, relectures et appels en échec et, au premier relevé de la session, les fichiers d'instructions chargés à son démarrage. Ce que Claude Code ne donne à aucun script n'y est pas mesuré : l'invite système, les définitions des outils, la liste des skills, le contexte ajouté par les hooks. La session le signale dans son jugement quand elle l'a vu peser (ex. le contexte d'un plugin interdit, injecté par le hook de démarrage de ce plugin).

### Coût estimé en dollars

La partie chiffrée donne enfin le **coût estimé de la session en dollars**, ce qu'exige l'analyse du coût en dollars du traitement ([Traitement des relevés de consommation](traitement-des-releves-de-consommation.md#analyse-du-coût-en-dollars)) ; une estimation suffit, sans précision au centime (exigence de l'utilisateur) :

- **Son calcul** : chaque requête au modèle depuis le relevé précédent de la session, sous-agents compris, une fois chacune, est chiffrée d'après son usage (tokens d'entrée, écrits et lus dans le cache, de sortie, recherches web) au prix public de l'API de son modèle, que tient `scripts/consumption-prices.json` avec la date où il a été relevé. Pour un abonnement, c'est l'équivalent de ce que la session a consommé, pas une facture. Le relevé détaille ce coût par modèle, et celui de ses sous-agents à part.
- **Une requête d'un modèle sans tarif connu** n'y est pas comptée, et le relevé le dit : son tarif est à ajouter au fichier des prix, et le relevé suivant de la session, qui ne l'a pas tenue pour chiffrée, la comptera. Sans usage lisible, le coût est dit indisponible, et le relevé part quand même.
- **Le coût du relevé lui-même** (exigence de l'utilisateur) : le relevé chiffre aussi ce qu'il a coûté à établir, pour que le traitement en établisse le surcoût par rapport au coût de ce qu'a produit la session ([Traitement des relevés de consommation](traitement-des-releves-de-consommation.md#analyse-du-coût-en-dollars)). C'est la part du coût estimé que prennent la requête qui a lancé la première synthèse du relevé (`Get-SessionConsumption.ps1`, étape 1 de la publication), et toutes celles qui l'ont suivie jusqu'à la soumission, sous-agents compris ; le reste est le coût du travail, auquel le relevé rapporte celui du relevé. La synthèse ne se lance que pour publier : la première note l'heure où elle commence, que la soumission efface une fois le relevé envoyé, et le relevé suivant de la session commence à sa propre première synthèse. Une transcription qui ne date pas ses requêtes rend ce coût indisponible, et le relevé part quand même. La requête qui rend compte de la soumission, postérieure au relevé, revient au relevé suivant de la session, s'il y en a un.
  - **Alternative écartée (relevé commencé à la lecture de ce concept)** : cette lecture peut servir à autre chose (un chantier qui modifie le relevé), et son coût, celui d'une lecture, figure déjà dans la partie chiffrée.
- **Sa répartition entre les fichiers du dépôt**, base de l'analyse par partie de l'application : entre les fichiers que la session a modifiés, au prorata de ce que chacun a pesé dans son contexte, lectures, écritures et modifications comprises, multiplié par les requêtes qui l'ont relu, celles d'un sous-agent pour ce qu'il a lu ou écrit dans le sien ; une écriture en échec pèse, mais ne modifie pas son fichier ; une session qui n'a rien modifié le répartit de même entre les fichiers qu'elle a lus. Ce qu'elle a consommé ailleurs (commandes, recherches, instructions) est un coût du travail fait sur ces fichiers, qui le portent.

### En-tête et coût de la Pull Request

L'en-tête du relevé dit ce que la session a fait, pour que le traitement compare les sessions de même nature et rattache chaque relevé au travail qu'il mesure, ce que ne fait plus la branche, une fois le ménage de la session fait :

- la **nature** de la session, d'après ce qu'elle a fait, avec ou sans Pull Request :
  - `chantier` : elle a réalisé un ou plusieurs tickets ;
  - `harnais` : elle a mené un harnais, ou modifié l'outillage d'un harnais ;
  - `orchestrateur` : elle a orchestré un lot de chantiers ;
  - `question` : toute autre tâche, y compris une demande de l'utilisateur sans ticket qui aboutit à une Pull Request (ex. une règle du `.speckit/` qu'il fait préciser) ;
- ses **tickets**, exigés pour un chantier, et sa **Pull Request**.

Pour une Pull Request, le relevé donne ce qu'elle a coûté, d'après GitHub : son délai d'ouverture jusqu'à sa fusion ou sa fermeture, ses commits, les exécutions du CI qu'elle a déclenchées et celles en échec, les revues de Codex avec retours ; et sa complexité, à laquelle le traitement rapporte son coût en dollars : ses fichiers modifiés et ses lignes ajoutées et retirées. C'est le coût réel d'une erreur, que le jugement ne fait qu'estimer ; GitHub injoignable, le relevé part quand même, et le dit.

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

## Outillage

- **Hook du dépôt**, `.claude/hooks/Write-ConsumptionRecord.ps1`, déclaré dans `.claude/settings.json` sur `PostToolUse`, `PostToolUseFailure`, `PostToolBatch`, `UserPromptSubmit` et `SessionStart`, exécuté en arrière-plan (`async`) : il ne ralentit ni ne bloque la session. Chaque appel d'outil, réussi ou en échec (un appel en échec ne déclenche que PostToolUseFailure, sa sortie dans `error`), fin d'un lot d'appels, début de tour ou compactage laisse un enregistrement dans le dossier `consumption` du scratchpad de la session. Une requête au modèle suit chaque lot d'appels (`PostToolBatch`, « before the next model call ») et ouvre chaque tour, d'après la documentation de Claude Code (*Hooks*) : leur compte est celui des requêtes qui relisent un résultat, aucun évènement ne marquant la requête elle-même ; la fin d'un tour (`Stop`) n'en marque aucune. Le hook ne lit que son entrée, que décrit la documentation de Claude Code (*Hooks*) : outil, cible, réponse, durée, ce qu'une écriture ou une modification a écrit, pour un sous-agent, les tokens de sa dernière requête et les appels d'outils de tout son déroulé, et, au démarrage et à chaque tour, le chemin de la transcription de la session (`transcript_path`). La taille d'une réponse est celle de ce que le modèle en reçoit, le contenu de son `tool_result` que donne `PostToolBatch` (et non la sortie structurée de `PostToolUse`, qui porte par exemple tout le fichier qu'écrit un `Write`), ou, pour un appel qu'aucun lot ne donne, celle de sa sortie ; elle se mesure en octets de ses textes, et les tokens en sont estimés à 2,5 octets par token, rapport mesuré sur le `.speckit/` ([Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md#outillage)) ; une image s'y mesure par ses dimensions, que l'en-tête de ses données donne (PNG, JPEG, GIF, WebP), et le démarrage de la session (`SessionStart`, seul évènement qui le reçoive) donne le modèle, dont dépend la limite de ses images. Chaque enregistrement garde l'agent où le hook s'exécute (`agent_id`, champ commun à tous les hooks) : les appels, requêtes et compactages d'un sous-agent restent dans son propre contexte, hors de celui de la session. Les hooks s'exécutant en parallèle, en arrière-plan, l'ordre des enregistrements n'est pas celui des évènements : chacun prend l'heure du démarrage de son hook, et un appel est placé juste avant le lot dont il fait partie, quelle que soit l'heure de son enregistrement. Un enregistrement impossible est remplacé par celui de son échec, que le relevé compte.
  - **Alternative écartée (lecture de toute la transcription de la session)** : elle donnerait tout, mais son format est interne à Claude Code et change d'une version à l'autre (documentation de Claude Code, *Sessions*) : le relevé casserait sans prévenir.
- **Coût en dollars**, `scripts/ConsumptionCost.psm1` : de la transcription, seul est lu l'usage de chaque requête au modèle (`message.usage`, celui de l'API, dans la transcription de la session et celles de ses sous-agents), aucune autre source documentée ne le donnant à un script. Un changement de son format ne casse que le coût, dit alors indisponible, jamais le reste du relevé. `Submit-SessionConsumption.ps1` garde, dans le dossier `consumption` du scratchpad, les requêtes que chaque relevé soumis a chiffrées, pour qu'aucun autre relevé de la session ne les chiffre à nouveau.
  - **Alternative écartée (ligne d'état de Claude Code, qui reçoit le coût de la session)** : l'application de bureau ne l'exécute pas.
  - **Alternative écartée (télémétrie OpenTelemetry de Claude Code)** : seule source documentée de la taille de chaque résultat, mais elle exige un collecteur, sur le poste comme dans le cloud.
  - **Alternative écartée (commande `/context`)** : elle répartit le contexte par catégorie, mais elle est interactive, sans interface pour un script.
- **Conservation en artefact** : `Submit-SessionConsumption.ps1` déclenche, par l'API REST de GitHub, le workflow `.github/workflows/consumption-report.yml`, qui garde le relevé en artefact pendant 30 jours. Le relevé voyage compressé, dans la limite des 65 535 caractères des paramètres d'un workflow (documentation de GitHub, *Workflow syntax*). Un déclenchement accepté deux fois garde deux fois le même relevé, que le traitement compte une fois, par son identifiant.
  - **Alternative écartée (commentaires d'un ticket de suivi)** : ils s'accumuleraient sans fin sur un même ticket (exigence de l'utilisateur).
  - **Alternative écartée (ticket de collecte par semaine)** : un ticket de plus chaque semaine, pour des données que rien n'oblige à garder une fois traitées.
  - **Alternative écartée (commentaire de la Pull Request de la session)** : une session sans Pull Request (orchestrateur, question, contrôle ergonomique) n'aurait nulle part où écrire.
  - **Alternative écartée (fichier du dépôt)** : un commit, donc une Pull Request et une revue Codex, par relevé ([Budget IA](budget-ia.md)).
  - **Alternative écartée (Discussions ou Projects de GitHub)** : leur API est en GraphQL, que le proxy GitHub d'une session dans le cloud refuse (documentation de Claude Code, *Cloud environments*).
- **Dans le cloud** : les hooks du `.claude/settings.json` du dépôt s'y exécutent (documentation de Claude Code, *Settings*) et PowerShell y est installé (constat de l'utilisateur). Seule l'API REST de GitHub y passe, d'où l'emploi de `gh api` pour la soumission.
