---
title: 'Contrôles périodiques'
description: 'Cette page explique les trois contrôles planifiés de main, le contrôle qualité hebdomadaire, le contrôle documentaire hebdomadaire et le contrôle de sécurité quotidien, comment ils tiennent leur ticket de suivi et quand ils échouent, ainsi que le relevé des versions que mène l''agent, le workflow qui relie la dette au fil de l''eau aux Pull Requests et le relevé de consommation que publie chaque session ; à lire pour comprendre un échec de ces contrôles, une entrée de leur ticket, ou modifier ce qu''ils relèvent.'
code:
  - '.github/workflows/quality-audit.yml'
  - '.github/workflows/security-audit.yml'
  - 'scripts/Get-DependencyUpdates.ps1'
  - '.github/workflows/quality-debt.yml'
  - '.github/scripts/QualityDebt.psm1'
  - '.github/scripts/Test-QualityDebtHandled.ps1'
  - '.github/scripts/Remove-QualityDebt.ps1'
  - '.github/scripts/Format-DebtAlongTheWay.ps1'
  - '.github/scripts/GitHub.psm1'
  - '.github/workflows/documentation-audit.yml'
  - '.github/scripts/Measure-Speckit.ps1'
  - '.github/scripts/Update-DocumentationAudit.ps1'
  - '.claude/hooks/Write-ConsumptionRecord.ps1'
  - 'scripts/Get-SessionConsumption.ps1'
  - 'scripts/Submit-SessionConsumption.ps1'
  - 'scripts/Get-ConsumptionReports.ps1'
  - 'scripts/ConsumptionJudgement.psm1'
  - '.github/workflows/consumption-report.yml'
---

# Contrôles périodiques

Le CI ne voit que ce que change une Pull Request. Or la qualité du code de `main` et la sécurité de ses dépendances évoluent aussi sans qu'aucune Pull Request n'y touche : une règle d'analyse change, une vulnérabilité est publiée pour un package déjà utilisé. Des workflows planifiés surveillent donc `main` à intervalles réguliers. [`quality-audit.yml`](../../../.github/workflows/quality-audit.yml) contrôle la qualité du code chaque semaine, et [`security-audit.yml`](../../../.github/workflows/security-audit.yml) contrôle la sécurité chaque jour. Un troisième, [`documentation-audit.yml`](../../../.github/workflows/documentation-audit.yml), mesure chaque semaine ce que coûte à l'agent la lecture du `.speckit/` et d'`AGENTS.md`.

Aucun de ces contrôles n'est un check requis : ils ne bloquent aucune fusion. Ce qu'ils relèvent est consigné dans un ticket de suivi, un ticket GitHub par contrôle qui décrit l'état courant de ce qui reste à corriger, et c'est l'agent qui traite ensuite ces entrées. Les règles de ces contrôles sont fixées par [Contrôle qualité hebdomadaire](../../../.speckit/gestion-projet/depot/controle-qualite-hebdomadaire.md) et [Mises à jour des dépendances](../../../.speckit/gestion-projet/depot/mises-a-jour-des-dependances.md), et la forme de leur ticket par [Issues](../../../.speckit/gestion-projet/revue-tickets/issues.md#tickets-de-suivi-des-harnais).

## Le déroulement d'une exécution

Les deux workflows suivent le même déroulement. Plusieurs jobs de relevé s'exécutent en parallèle, chacun pour une source (SonarQube Cloud, les packages NuGet, les images…), et produisent chacun un fichier d'entrées. Une entrée est une ligne de texte qui désigne un problème de façon stable d'une exécution à l'autre, sans numéro de ligne ni version, par exemple `sonar <règle> <fichier>` ou `nuget <package>: <avis>`. Le job `Report` rassemble ensuite ces fichiers et met à jour le ticket de suivi.

Le schéma suivant, tracé à la main et commun aux deux workflows, répond à une seule question : par où passent les entrées relevées, des jobs de relevé jusqu'au ticket de suivi ?

```mermaid
flowchart TB
    jobs["Jobs de relevé,<br/>en parallèle"]
    artifacts[("Artefacts<br/>findings-* ou vulnerabilities-*")]
    report["Job Report"]
    issue["Ticket de suivi"]

    jobs -- "un fichier d'entrées par job" --> artifacts
    artifacts -- "entrées actuelles" --> report
    issue -- "entrées déjà connues" --> report
    report -- "description réécrite" --> issue
```

Le job `Report` procède en quatre temps :

1. Il retrouve le ticket de suivi par ses deux étiquettes, `quality-audit` ou `security-audit` d'une part, et `harness` d'autre part, qu'il crée au besoin. Il ne se fie jamais au titre du ticket, que l'utilisateur peut changer.
2. Il lit les entrées déjà connues, que la description du ticket porte entre des marqueurs HTML invisibles (`<!-- list -->` … `<!-- end -->`, et pour la qualité `<!-- critical -->` et `<!-- to-treat -->`). Une entrée actuelle absente de cette liste est une entrée nouvelle.
3. Il réécrit la description en entier, avec la ligne `Dernier contrôle : <date>`. Cette réécriture fait disparaître la ligne `Dernière prise en compte` que l'agent ajoute après chaque traitement, ce qui signale qu'un nouveau traitement est dû ([Harnais à la reprise du travail](../../../.speckit/gestion-projet/gouvernance/harnais-a-la-reprise-du-travail.md)).
4. Il crée le ticket s'il n'existe pas, le rouvre tant qu'une entrée reste, et le ferme quand il n'en reste plus. Le ticket qu'il crée reçoit, en plus de ses deux étiquettes, l'étiquette `agent`, que porte tout ticket créé sans demande de l'utilisateur ; le workflow crée lui-même ses trois étiquettes, avec leur description, si elles manquent. Il reçoit aussi dès sa création le type `Task`, celui de tout ticket de suivi : le workflow le crée donc par l'API REST de GitHub, car `gh issue create` ne sait pas poser de type.

Ces workflows n'échouent pas parce qu'une étape s'est mal passée, mais pour prévenir : GitHub notifie l'échec d'un workflow planifié à l'utilisateur qui l'a créé. Les conditions d'échec, propres à chaque contrôle, sont décrites plus bas. Chaque workflow ne s'exécute qu'une fois à la fois, grâce à un groupe de concurrence qui fait attendre une exécution plutôt que de l'annuler, et chacun peut aussi être lancé à la demande (`workflow_dispatch`).

## Le contrôle qualité hebdomadaire

Ce contrôle s'exécute chaque lundi à 4 h 23 en temps universel, sur `main`. Trois jobs relèvent les entrées, et un quatrième en fait la synthèse :

| Job | Ce qu'il relève | Forme de ses entrées |
| --- | --- | --- |
| `SonarQube Cloud` | Il interroge l'API Web de SonarQube Cloud, sans jeton, sur la branche `main`. Il relève les problèmes ouverts et les points sensibles de sécurité à revoir. Pour chaque condition de la porte de qualité en échec, il relève les problèmes du nouveau code qui la font échouer, ou la condition elle-même si aucun problème ne la désigne. Il relève enfin les problèmes de gravité `BLOCKER` ou `HIGH`. | `sonar`, `hotspot`, `gate` |
| `Style rules` | Il construit la solution avec un fichier `.globalconfig` écrit sur l'exécuteur, qui change en avertissements une liste de règles de style `IDE…` tenue dans le workflow, sans faire échouer la construction. Il relève les avertissements de son journal. | `style <règle> <fichier>` |
| `Mutation tests` | Il exécute des tests de mutation avec Stryker.NET (outil local de [`dotnet-tools.json`](../../../dotnet-tools.json)) sur les tests de `Bdtheque.Domain.Tests`. Un test de mutation modifie le code, par exemple en inversant une condition, puis vérifie qu'au moins un test échoue ; une modification qui ne fait échouer aucun test, un mutant survivant, révèle un comportement que les tests ne vérifient pas. Le job relève les mutants survivants et ceux qu'aucun test n'exécute, en rejouant tous les mutants à chaque fois. | `mutant <fichier> <mutateur>: <code> → <remplacement>` |
| `Report` | Il met à jour le ticket, mais seulement sur `main` : une exécution lancée sur une autre branche laisse ses relevés dans son journal et ses artefacts, sans toucher au ticket. | — |

Le job `Report` range chaque entrée dans l'une des sections de la description, selon son urgence :

- La section **Critique** reçoit les problèmes qui font échouer la porte de qualité, les conditions en échec sans problème désigné, et les problèmes bloquants ou de gravité haute.
- La section **Prioritaire** reçoit tous les autres problèmes de SonarQube Cloud, problèmes ou points sensibles.
- Le reste, c'est-à-dire les écarts de style et les mutants, forme la dette au fil de l'eau, que [`Format-DebtAlongTheWay.ps1`](../../../.github/scripts/Format-DebtAlongTheWay.ps1) répartit en trois sections. Chaque ligne y commence par la date à laquelle le contrôle a relevé l'entrée pour la première fois, que le script reprend de la description précédente : la date du jour pour une entrée nouvelle, ou dont la ligne n'a pas de date. La section **Hors délai** reçoit une entrée relevée depuis un mois ou plus ; la section **Au fil de l'eau**, les autres ; la section **Reportées**, une entrée dont la ligne porte, après sa date, le numéro du ticket auquel elle a été reportée (`<date> #<ticket> <entrée>`), tant que ce ticket est ouvert. Le script lit l'état de ce ticket par `gh issue view` ; ticket fermé, l'entrée retourne dans l'une des deux autres sections, selon sa date.

Le contrôle échoue à chaque exécution tant qu'une entrée critique demeure, et une seule fois pour chaque entrée prioritaire nouvelle ; il n'échoue jamais pour une entrée au fil de l'eau. Lors de la toute première exécution, faute de ticket, aucune entrée n'est tenue pour nouvelle.

### La dette au fil de l'eau d'une Pull Request

Les entrées au fil de l'eau sont corrigées par les chantiers qui modifient leurs fichiers, et, hors délai, par une session dédiée ([Dette qualité au fil de l'eau des fichiers modifiés](../../../.speckit/gestion-projet/depot/dette-qualite-au-fil-de-l-eau.md)). Le workflow [`quality-debt.yml`](../../../.github/workflows/quality-debt.yml) relie pour cela le ticket de suivi aux Pull Requests. Comme il s'exécute dans le CI, il fonctionne de la même façon quel que soit l'environnement de la session qui a ouvert la Pull Request, dans le cloud ou sur le poste. Ses deux jobs partagent les fonctions de [`QualityDebt.psm1`](../../../.github/scripts/QualityDebt.psm1), qui retrouvent le ticket par ses deux étiquettes, comme le job `Report`, et lisent ses sections « Hors délai », « Au fil de l'eau » et « Reportées », chaque ligne débarrassée de sa date et, le cas échéant, de son ticket.

Sur une Pull Request, le job `Quality debt along the way` exécute [`Test-QualityDebtHandled.ps1`](../../../.github/scripts/Test-QualityDebtHandled.ps1) à chaque push et à chaque modification de la description. Le script lit les fichiers que la Pull Request modifie, y compris l'ancien chemin d'un fichier déplacé, où le contrôle a relevé ses entrées, puis retrouve le fichier de chaque entrée d'après sa forme : il est en deuxième position pour un mutant et en troisième pour un écart de style. Chaque entrée hors délai ou au fil de l'eau qui porte sur un fichier modifié doit avoir sa ligne dans la description, une entrée reportée n'étant pas celle de la Pull Request mais de son ticket, entre les marqueurs `<!-- quality-debt -->` et `<!-- end-quality-debt -->`, sous la forme `fixed <entrée>`, `rejected <entrée>` ou `deferred #<ticket> <entrée>`. Le job échoue tant qu'il en manque une, et son journal comme son résumé donnent les lignes à ajouter. Comme il s'exécute de nouveau quand la description change, ajouter les lignes suffit, sans nouveau commit. Il échoue aussi s'il ne peut lire ni le ticket ni la Pull Request, pour ne pas laisser croire qu'il n'y a pas de dette. Ce job est un check requis du Ruleset.

Sur un push de `main`, le job `Remove the handled quality debt` exécute [`Remove-QualityDebt.ps1`](../../../.github/scripts/Remove-QualityDebt.ps1). Le script retrouve la Pull Request que le commit a fusionnée, puis retire du ticket les entrées que sa description dit `fixed` ou `rejected`, et elles seules. Une entrée qu'elle dit `deferred #<ticket>` reste, mais il la déplace dans la section « Reportées », avec ce ticket et sa date, ou y remplace le ticket d'une entrée déjà reportée ; une description qui n'a pas encore cette section garde l'entrée où elle est, avec un avertissement. Il relit la description du ticket juste avant de la réécrire. GitHub ne réécrit une description qu'en entier, sans écriture conditionnelle : les retraits partagent donc un groupe de concurrence qui garde en file toutes les exécutions en attente (`queue: max`), si bien qu'ils s'exécutent l'un après l'autre. Un retrait et la réécriture du contrôle hebdomadaire peuvent encore se recouvrir ; une entrée ainsi rétablie disparaît à la réécriture du contrôle suivant.

Les scripts de ce workflow et celui du contrôle documentaire passent par le même module, [`GitHub.psm1`](../../../.github/scripts/GitHub.psm1), pour chacun de leurs appels à `gh`. Un appel en échec y fait échouer le script, pour ne pas laisser croire qu'il n'y a rien à faire. Comme GitHub refuse de temps à autre un appel (`504 Gateway Timeout`), qu'une seconde tentative fait passer, `Invoke-Gh` tente chaque appel trois fois, à dix secondes d'intervalle, quand une nouvelle tentative ne fait que répéter son effet : une lecture, une description réécrite en entier, une étiquette créée avec `--force`. La création d'un ticket passe au contraire par `Invoke-GhOnce`, qui ne fait qu'une tentative : si GitHub l'avait faite avant de répondre par une erreur, une seconde tentative créerait le ticket en double. Le module décode aussi la sortie de `gh` en UTF-8, car les entrées des mutants contiennent des caractères non ASCII, comme la flèche entre le code muté et son remplacement, qui doivent se retrouver tels que le ticket les porte.

## Le contrôle documentaire hebdomadaire

Ce contrôle s'exécute chaque lundi à 4 h 41 en temps universel. Il ne suit pas le déroulement commun aux deux autres : un seul job, `Documentation audit`, fait la mesure puis met à jour le ticket, car il n'a qu'une source. Ses règles sont celles de [Contrôle documentaire hebdomadaire](../../../.speckit/gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md).

Le job ne récupère du dépôt que le `.speckit/`, `AGENTS.md` et les scripts du CI. [`Measure-Speckit.ps1`](../../../.github/scripts/Measure-Speckit.ps1) mesure la taille en octets de chacun de ces fichiers, sans appeler aucun service. Il lit aussi l'en-tête de chaque fichier Markdown, pour savoir s'il est au socle et quelle est sa description. Seuls les fichiers Markdown ont un budget et des tokens estimés : les maquettes et leurs scripts, que l'utilisateur décide, sont mesurés dans le résumé sans jamais donner d'entrée. Il additionne ensuite ce que lit toute conversation, `AGENTS.md`, les cartes et les concepts du socle, et compare chaque mesure à son budget. Les tailles vont dans le résumé de l'exécution, et les dépassements dans un fichier d'entrées :

| Entrée | Ce qu'elle signale |
| --- | --- |
| `startup` | La lecture imposée à chaque conversation dépasse son budget. |
| `map <fichier>` | Une carte, que lit toute conversation, dépasse le budget du socle. |
| `socle <fichier>` | Un concept du socle dépasse le budget du socle. |
| `size <fichier>` | Un autre fichier dépasse le budget d'un concept. |
| `description <fichier>` | La description d'un concept, reprise par la carte, est trop longue. |

Sur `main` seulement, [`Update-DocumentationAudit.ps1`](../../../.github/scripts/Update-DocumentationAudit.ps1) tient ensuite le ticket de suivi, retrouvé par les étiquettes `documentation-audit` et `harness`, de la même façon que le job `Report` des autres contrôles : il réécrit sa description, avec une seule liste d'entrées, puis le crée, le rouvre ou le ferme selon ce qui reste. Le contrôle échoue une seule fois pour chaque entrée nouvelle, et jamais lors de sa toute première exécution.

## Le contrôle de sécurité quotidien

Ce contrôle s'exécute chaque jour à 6 h 11 en temps universel. Trois jobs relèvent les vulnérabilités connues, et un quatrième en fait la synthèse :

| Job | Ce qu'il relève | Forme de ses entrées |
| --- | --- | --- |
| `NuGet packages` | Il exécute `dotnet list package --vulnerable --include-transitive` sur la solution, qui confronte chaque package, y compris ceux qu'on n'utilise qu'indirectement, aux avis de la *GitHub Advisory Database*, la base des vulnérabilités publiées que tient GitHub. | `nuget <package>: <avis>` |
| `Docker image (api, frontend, db)` | Il analyse avec Docker Scout, sous le compte `tetram76`, les images publiées `tetram76/bdtheque-api:nightly` et `tetram76/bdtheque-frontend:nightly`, ainsi que l'image de `db` qu'il lit dans `docker-compose.yml`. Il relève toutes leurs vulnérabilités connues, qu'une correction existe ou non. | `image <image>: <CVE>` |
| `GitHub Actions` | Pour chaque action utilisée par les workflows, à la version qu'indique le commentaire placé à côté de son empreinte, il interroge la *GitHub Advisory Database* (`/advisories?ecosystem=actions&affects=…`). Une action située dans un sous-dossier compte comme le dépôt qui la contient. | `action <action>: <avis>` |
| `Report` | Il réunit toutes les entrées en une seule liste dans le ticket. | — |

Ce contrôle échoue une seule fois pour chaque vulnérabilité nouvelle, et non chaque jour tant qu'elle reste connue. Les images de l'application qu'il analyse sont celles de la dernière publication `nightly` ([Déploiement et environnement de validation](../architecture/deploiement.md)) : une correction fusionnée n'y apparaît qu'après la publication suivante.

## Le relevé des versions

Le contrôle de sécurité dit quelles vulnérabilités sont connues, mais pas quelles nouvelles versions existent. C'est l'objet du relevé des versions, que l'agent mène lui-même avec [`Get-DependencyUpdates.ps1`](../../../scripts/Get-DependencyUpdates.ps1). Le script demande `dotnet` et un `gh` authentifié ; il ne lit que les sources officielles et ne modifie rien. Il liste chaque version disponible avec sa portée et sa date :

- Pour les packages NuGet, les outils .NET locaux et les actions des workflows, il donne la version la plus récente de la version majeure en usage et, à part, la version majeure la plus récente.
- Pour les images de .NET, qu'il lit dans [`docker/api/Dockerfile`](../../../docker/api/Dockerfile), il donne le dernier SDK et le dernier runtime du canal en usage, ainsi que chaque canal LTS plus récent.
- Pour l'image PostgreSQL de `docker-compose.yml`, il donne la version la plus récente de sa version majeure, la version majeure la plus récente, et une version d'Alpine plus récente s'il en existe une.

La colonne `TooRecent` signale une version publiée depuis moins de sept jours, seuil réglable par `-MinimumAgeDays`. Le script affiche ensuite les vulnérabilités connues des packages NuGet, puis la dernière exécution du contrôle de sécurité sur `main` et les vulnérabilités de son ticket. Il s'arrête si l'empreinte d'une action ne correspond pas au commit de la version indiquée dans son commentaire.

```powershell
./scripts/Get-DependencyUpdates.ps1
```

## Le relevé de consommation des sessions

Les contrôles précédents surveillent le dépôt ; celui-ci observe les sessions de l'agent elles-mêmes. Chaque session publie, à la fin de son chantier ou de sa tâche, un relevé de ce qu'elle a consommé, que le traitement hebdomadaire lit avec ceux des autres sessions pour repérer ce qui revient : une lecture imposée qui ne sert jamais, une information que plusieurs sessions ont dû chercher, une source qui les a induites en erreur. Les règles de ce relevé sont celles de [Relevé de consommation d'une session](../../../.speckit/gestion-projet/gouvernance/releve-de-consommation.md) et de [Traitement des relevés de consommation](../../../.speckit/gestion-projet/gouvernance/traitement-des-releves-de-consommation.md).

La mesure part d'un hook du dépôt, [`Write-ConsumptionRecord.ps1`](../../../.claude/hooks/Write-ConsumptionRecord.ps1), que [`.claude/settings.json`](../../../.claude/settings.json) déclare sur cinq évènements de Claude Code : la fin de chaque appel d'outil réussi (`PostToolUse`) ou en échec (`PostToolUseFailure`, dont la sortie est le message d'erreur), la fin de chaque lot d'appels d'outils lancés ensemble (`PostToolBatch`), le début de chaque tour (`UserPromptSubmit`) et le démarrage de la session (`SessionStart`), dont celui qui suit un compactage du contexte. Une requête au modèle suit chaque lot d'appels et ouvre chaque tour : c'est par ces deux évènements que le relevé compte les requêtes, aucun évènement ne marquant la requête elle-même. Le hook s'exécute en arrière-plan, si bien qu'il ne ralentit pas la session. Il lit l'entrée que Claude Code lui transmet, jamais la transcription de la session, dont le format est interne, et écrit un petit fichier JSON par évènement dans le dossier `consumption` du scratchpad de la session : l'outil, sa cible (fichier lu, commande, motif cherché), la taille en octets des textes de sa réponse, l'agent dans lequel le hook s'exécute, sa durée et, pour un sous-agent, les tokens de sa dernière requête au modèle et le nombre d'appels d'outils de tout son déroulé ; Claude Code ne transmet à aucun hook le total des tokens d'un sous-agent. Une image fait exception à la mesure en octets, car le modèle la lit par carrés de pixels, quelle que soit la taille de son fichier : quand un texte de la réponse est le base64 d'une image PNG, JPEG, GIF ou WebP, le hook en lit la largeur et la hauteur dans l'en-tête de ces données et les note à la place de leurs octets, ou des dimensions nulles s'il ne peut pas les lire. Au démarrage de la session, seul évènement qui le reçoive, il note aussi le modèle. À la fin d'un lot d'appels, le hook note pour chaque appel la taille de ce que le modèle en a reçu, que donne `PostToolBatch` : c'est elle que retient la synthèse, la sortie structurée que reçoit `PostToolUse` pouvant être bien plus grosse (un `Write` y porte tout le fichier écrit, quand le modèle ne reçoit qu'une confirmation). Comme les hooks s'exécutent en arrière-plan, côte à côte, un enregistrement n'est pas toujours écrit dans l'ordre des évènements : le hook prend son heure dès son démarrage, et la synthèse place chaque appel juste avant le lot dont il fait partie, d'après son identifiant `tool_use_id`. Un fichier par évènement évite que des appels d'outils simultanés se disputent un même fichier. Chaque fichier est écrit en entier sous un nom provisoire (`.partial`), puis renommé : une synthèse faite au même moment ne lit jamais un enregistrement à moitié écrit. Si le hook ne peut pas lire son entrée, il écrit un enregistrement d'échec dans le dossier temporaire de la machine plutôt que de ne rien laisser.

[`Get-SessionConsumption.ps1`](../../../scripts/Get-SessionConsumption.ps1) fait la synthèse de ces enregistrements. Il range chaque appel dans une catégorie, d'après l'outil et le chemin du fichier : la carte, le socle et les autres concepts du `.speckit/`, les instructions du dépôt et la documentation technique forment la consommation imposée, tandis que le code, les recherches, les commandes, le web, les images et les sous-agents forment la consommation découverte. Un chemin est d'abord ramené au dépôt, qu'il soit dans la copie de travail de la session, dans la copie principale ou dans un worktree (`.claude/worktrees/<nom>/`), si bien qu'un concept lu dans un worktree supprimé depuis reste un concept. Une commande qui emploie un programme de lecture (`cat`, `Get-Content`…) et nomme le `.speckit/` est rangée à part, dans le groupe « À vérifier », avec toute sa sortie, et listée sous « Commandes à vérifier ». `AGENTS.md` fait lire le `.speckit/` par l'outil de lecture de fichiers : une telle commande en est le plus souvent un écart, mais elle peut aussi ne faire que nommer le `.speckit/`, dans un texte ou un chemin passé à un autre programme. Le script ne cherche pas à le démêler, ce qu'aucune règle d'analyse d'une commande ne ferait sûrement : le traitement le dit en lisant la commande. La lecture d'une copie qu'elle a faite compte parmi les fichiers lus hors du dépôt. Les tokens d'un texte sont estimés à 2,5 octets par token, le rapport mesuré par le contrôle documentaire. Ceux d'une image suivent la règle de la documentation de Claude (*Vision coordinates*) : l'image est réduite, ses proportions gardées, à la plus grande taille qui tient dans les limites du palier de son modèle (1 568 pixels et 1 568 tokens au palier standard, 2 576 pixels et 4 784 tokens au palier haute résolution, celui des modèles Claude 4.7 et suivants, supposé quand le modèle n'est pas connu), puis coûte un token par carré de 28 pixels ; une image aux dimensions illisibles compte pour le plafond du palier. Le script compte aussi les requêtes au modèle qui ont suivi chaque résultat dans le contexte de la session, celles d'un sous-agent restant dans le sien, puisque chacune renvoie tout le contexte, jusqu'au compactage suivant, qui remplace le contexte par son résumé ; le tour encore en cours au moment du relevé compte jusqu'où il est allé. Si aucune fin de lot n'a été enregistrée, le relevé dit que les requêtes ne sont pas mesurées, plutôt que d'afficher des produits nuls. Le modèle, qui appartient à la session et non au relevé, est lu à son démarrage, même quand un relevé précédent l'a déjà couvert ; les totaux, eux, ne portent que sur les enregistrements du relevé. Il donne le modèle de la session et la durée que couvrent les enregistrements, puis liste les résultats les plus lourds avec leur outil, qui tient lieu de cible à un appel qui n'en a pas, les appels les plus longs de la session d'après leur durée, ceux d'un sous-agent restant à part, les appels en échec, les fichiers relus sans avoir été modifiés entre deux lectures, dont il ne compte que les lignes déjà lues, d'après la plage que demande chaque lecture (`offset` et `limit` de l'outil `Read`, 2000 lignes par défaut), si bien que lire la suite d'une sortie coupée n'est pas une relecture, ce que le hook sait des sous-agents et, au premier relevé de la session, les fichiers d'instructions qu'elle a chargés au démarrage. Comme le relevé est publié, le dossier personnel de l'utilisateur y est remplacé par `~`.

[`Submit-SessionConsumption.ps1`](../../../scripts/Submit-SessionConsumption.ps1) joint cette synthèse au jugement que la session a rédigé. Il en vérifie la forme avant tout envoi : les cinq sections, les quatre champs de chaque erreur (`Source`, `Nature`, `Règle qui aurait dû l'éviter`, `Coût`), une nature prise dans la liste prévue, et, en tête de chaque lecture inutile, ce qui l'a imposée. Il écrit en tête du relevé la nature de la session, ses tickets, exigés pour un chantier, et sa Pull Request. Pour une Pull Request, il ajoute ce qu'elle a coûté, qu'il lit par l'API REST de GitHub : le délai jusqu'à sa fusion ou sa fermeture, ses commits, les exécutions du workflow `ci.yml` de sa branche, dont celles en échec, et les revues de Codex. Si GitHub ne répond pas, le relevé le dit et part quand même. Le script déclenche ensuite le workflow [`consumption-report.yml`](../../../.github/workflows/consumption-report.yml) par l'API REST de GitHub, la seule que le proxy d'une session dans le cloud laisse passer. Le relevé voyage compressé en gzip puis encodé en base64, car un paramètre de workflow est limité à 65 535 caractères. Le workflow, qui n'a aucun droit sur le dépôt, décode le relevé, vérifie qu'il porte bien un identifiant de relevé, et le conserve en artefact pendant trente jours. Une fois le relevé accepté, le script ajoute à `reported.txt` les noms des fichiers d'enregistrement qu'il a couverts, fixés avant la synthèse : le relevé suivant de la même session prend tous les autres, y compris un enregistrement qu'un hook encore en cours a écrit après la soumission avec une heure antérieure ; si GitHub refuse le relevé, celui-ci reste dans `report.md` et les enregistrements restent au relevé suivant.

Le traitement hebdomadaire réunit les relevés par [`Get-ConsumptionReports.ps1`](../../../scripts/Get-ConsumptionReports.ps1), qui liste les artefacts `consumption-report-*` créés depuis une date et non expirés, les télécharge par `gh run download` et les écrit dans un seul fichier, du plus ancien au plus récent. Un déclenchement que GitHub aurait accepté deux fois produit deux artefacts du même relevé : le script n'en garde qu'un, d'après l'identifiant que porte chaque relevé. Il écrit en tête du fichier le tableau des sources d'erreur que citent les relevés, d'après le champ `Source :` des points de leur section « Induit en erreur », avec le nombre de relevés et d'erreurs qui citent chacune, la plus citée d'abord. Les deux scripts lisent les points du jugement et leurs champs par le même module, [`ConsumptionJudgement.psm1`](../../../scripts/ConsumptionJudgement.psm1), où un champ est une ligne `Champ : valeur`, en sous-point ou non : un champ que la soumission a accepté est donc toujours compté par le traitement.

## Invariants à préserver

- Aucun de ces contrôles n'écrit dans le dépôt ni n'ouvre de Pull Request : ils ne tiennent que leur ticket. Le workflow de la dette au fil de l'eau n'écrit pas non plus dans le dépôt ; seul son job de retrait modifie le ticket. Celui des relevés de consommation ne touche ni au dépôt ni aux tickets : il ne garde que des artefacts.
- Le hook de relevé ne lit que l'entrée que Claude Code lui transmet, jamais la transcription de la session, dont le format change d'une version à l'autre.
- Une entrée ne porte ni numéro de ligne ni version. Sinon, chaque modification voisine ou chaque montée de version en ferait une entrée nouvelle, et déclencherait une notification.
- Le ticket de suivi est retrouvé par ses deux étiquettes, jamais par son titre, que l'utilisateur peut changer.
- Aucun de ces contrôles n'est un check requis : une vulnérabilité sans correction, une dette de qualité ou un dépassement de budget de lecture ne bloque aucune fusion.
