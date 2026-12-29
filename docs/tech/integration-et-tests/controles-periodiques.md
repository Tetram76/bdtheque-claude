---
title: 'Contrôles périodiques'
description: 'Cette page explique les quatre contrôles planifiés de main, le contrôle qualité hebdomadaire, le contrôle documentaire hebdomadaire, le test d''intrusion hebdomadaire et le contrôle de sécurité quotidien, comment ils tiennent leur ticket de suivi et quand ils échouent, ainsi que le relevé des versions que mène l''agent et le workflow qui relie la dette au fil de l''eau aux Pull Requests ; à lire pour comprendre un échec de ces contrôles, une entrée de leur ticket, ou modifier ce qu''ils relèvent.'
code:
  - '.github/workflows/quality-audit.yml'
  - '.github/workflows/harness-notification.yml'
  - '.github/workflows/harness-tracking-issue.yml'
  - '.editorconfig'
  - '.github/workflows/security-audit.yml'
  - '.github/scripts/Update-SecurityAudit.ps1'
  - 'scripts/Get-DependencyUpdates.ps1'
  - 'scripts/DependencyUpdates.psm1'
  - 'scripts/Invoke-DependencyUpdates.ps1'
  - '.github/workflows/dependency-updates.yml'
  - '.github/workflows/quality-debt.yml'
  - '.github/scripts/QualityDebt.psm1'
  - '.github/scripts/Test-QualityDebtHandled.ps1'
  - '.github/scripts/Remove-QualityDebt.ps1'
  - '.github/scripts/Format-DebtAlongTheWay.ps1'
  - '.github/scripts/GitHub.psm1'
  - '.github/workflows/documentation-audit.yml'
  - '.github/scripts/Measure-Speckit.ps1'
  - '.github/scripts/Update-DocumentationAudit.ps1'
  - '.github/workflows/pentest-audit.yml'
  - '.github/pentest/**'
  - '.github/scripts/Get-PentestFindings.ps1'
  - '.github/scripts/Update-PentestAudit.ps1'
---

# Contrôles périodiques

Le CI ne voit que ce que change une Pull Request. Or la qualité du code de `main` et la sécurité de ses dépendances évoluent aussi sans qu'aucune Pull Request n'y touche : une règle d'analyse change, une vulnérabilité est publiée pour un package déjà utilisé. Des workflows planifiés surveillent donc `main` à intervalles réguliers. [`quality-audit.yml`](../../../.github/workflows/quality-audit.yml) contrôle la qualité du code chaque semaine, et [`security-audit.yml`](../../../.github/workflows/security-audit.yml) contrôle la sécurité chaque jour. Un troisième, [`documentation-audit.yml`](../../../.github/workflows/documentation-audit.yml), mesure chaque semaine ce que coûte à l'agent la lecture du `.speckit/` et d'`AGENTS.md`, et un quatrième, [`pentest-audit.yml`](../../../.github/workflows/pentest-audit.yml), attaque chaque semaine l'application de `main` pour en éprouver la sécurité.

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
2. Il lit les entrées déjà connues, que la description du ticket porte entre des marqueurs HTML invisibles (`<!-- list -->` … `<!-- end -->`, pour la qualité `<!-- critical -->` et `<!-- to-treat -->`, et pour la sécurité `<!-- to-treat -->` et `<!-- corrections -->`). Une entrée actuelle absente de cette liste est une entrée nouvelle.
3. Il réécrit la description en entier, avec la ligne `Dernier contrôle : <date>`. Cette réécriture fait disparaître la ligne `Dernière prise en compte` que l'agent ajoute après chaque traitement, ce qui signale, pour la qualité, qu'un nouveau traitement est dû ; pour la sécurité, c'est une section de la description qui le dit, comme l'explique la partie qui lui est consacrée ([Harnais à la reprise du travail](../../../.speckit/gestion-projet/gouvernance/harnais-a-la-reprise-du-travail.md)).
4. Il crée le ticket s'il n'existe pas, et le rouvre s'il le trouve fermé, même quand il ne reste aucune entrée : un ticket de suivi n'est jamais fermé. Le ticket qu'il crée reçoit, en plus de ses deux étiquettes, l'étiquette `agent`, que porte tout ticket créé sans demande de l'utilisateur ; le workflow crée lui-même ses trois étiquettes, avec leur description, si elles manquent. Il reçoit aussi dès sa création le type `Task`, celui de tout ticket de suivi : le workflow le crée donc par l'API REST de GitHub, car `gh issue create` ne sait pas poser de type.

Un ticket de suivi peut aussi être fermé hors de ces contrôles, à la main ou par le mot-clé de fermeture d'une Pull Request. Le workflow [`harness-tracking-issue.yml`](../../../.github/workflows/harness-tracking-issue.yml) s'exécute donc à chaque fermeture d'un ticket : si le ticket porte l'étiquette `harness`, que seuls les tickets de suivi portent, il le rouvre aussitôt, en tentant l'appel jusqu'à trois fois ; pour tout autre ticket, il ne fait rien. Il fixe l'état du ticket à « ouvert » plutôt que d'appeler `gh issue reopen`, qui échouerait sur un ticket déjà rouvert entre-temps. Une fermeture faite avec le jeton d'un workflow ne déclencherait pas ce workflow, mais aucun workflow du dépôt ne ferme de ticket de suivi, et les contrôles rouvrent eux-mêmes celui qu'ils trouvent fermé.

Un contrôle échoue pour deux raisons très différentes : une étape s'est mal passée, ou il a trouvé des points à traiter dont il veut prévenir l'utilisateur. GitHub notifie l'échec d'un workflow planifié à l'utilisateur qui l'a créé, mais sa notification ne montre que le nom et le statut de chaque job, ni la sortie ni le texte des annotations. Chaque contrôle réserve donc le second cas à un job à part, `Findings to treat`, qui ne s'exécute que s'il y a quelque chose à notifier. Les jobs qui relèvent les entrées et tiennent le ticket n'échouent plus que sur un problème technique : un job en échec autre que `Findings to treat` est une panne, jamais un rapport.

Le job de relevé qui tient le ticket écrit les entrées à notifier dans la sortie `findings` de son job, une par ligne, et `Findings to treat` les passe au workflow réutilisable [`harness-notification.yml`](../../../.github/workflows/harness-notification.yml). Ce dernier écrit les entrées dans le résumé de l'exécution, avec le lien vers le ticket de suivi retrouvé par ses étiquettes, et les annonce par une annotation en tête de la page de l'exécution, puis échoue. Le job de notification s'exécute même si une étape postérieure à la tenue du ticket a échoué, puisqu'une entrée écrite dans le ticket ne serait plus nouvelle à l'exécution suivante. Les conditions de notification, propres à chaque contrôle, sont décrites plus bas. Chaque workflow ne s'exécute qu'une fois à la fois, grâce à un groupe de concurrence qui fait attendre une exécution plutôt que de l'annuler, et chacun peut aussi être lancé à la demande (`workflow_dispatch`).

## Le contrôle qualité hebdomadaire

Ce contrôle s'exécute chaque lundi à 4 h 23 en temps universel, sur `main`. Trois jobs relèvent les entrées, et un quatrième en fait la synthèse :

| Job | Ce qu'il relève | Forme de ses entrées |
| --- | --- | --- |
| `SonarQube Cloud` | Il interroge l'API Web de SonarQube Cloud, sans jeton, sur la branche `main`. Il relève les problèmes ouverts et les points sensibles de sécurité à revoir. Pour chaque condition de la porte de qualité en échec, il relève les problèmes du nouveau code qui la font échouer, ou la condition elle-même si aucun problème ne la désigne. Il relève enfin les problèmes de gravité `BLOCKER` ou `HIGH`. | `sonar`, `hotspot`, `gate` |
| `Style rules` | Il construit la solution avec un fichier `.globalconfig` écrit sur l'exécuteur, qui change en avertissements une liste de règles de style `IDE…` tenue dans le workflow, sans faire échouer la construction. Il relève les avertissements de son journal. Le code des migrations, déclaré généré par le `.editorconfig` de la racine, n'en reçoit aucun. | `style <règle> <fichier>` |
| `Mutation tests` | Il exécute des tests de mutation avec Stryker.NET (outil local de [`dotnet-tools.json`](../../../dotnet-tools.json)) sur les tests de `Bdtheque.Domain.Tests`. Un test de mutation modifie le code, par exemple en inversant une condition, puis vérifie qu'au moins un test échoue ; une modification qui ne fait échouer aucun test, un mutant survivant, révèle un comportement que les tests ne vérifient pas. Le job relève les mutants survivants et ceux qu'aucun test n'exécute, en rejouant tous les mutants à chaque fois. | `mutant <fichier> <mutateur>: <code> → <remplacement>` |
| `Report` | Il met à jour le ticket, mais seulement sur `main` : une exécution lancée sur une autre branche laisse ses relevés dans son journal et ses artefacts, sans toucher au ticket. | — |

Le job `Report` range chaque entrée dans l'une des sections de la description, selon son urgence :

- La section **Critique** reçoit les problèmes qui font échouer la porte de qualité, les conditions en échec sans problème désigné, et les problèmes bloquants ou de gravité haute.
- La section **Prioritaire** reçoit tous les autres problèmes de SonarQube Cloud, problèmes ou points sensibles.
- Le reste, c'est-à-dire les écarts de style et les mutants, forme la dette au fil de l'eau, que [`Format-DebtAlongTheWay.ps1`](../../../.github/scripts/Format-DebtAlongTheWay.ps1) répartit en trois sections. Chaque ligne y commence par la date à laquelle le contrôle a relevé l'entrée pour la première fois, que le script reprend de la description précédente : la date du jour pour une entrée nouvelle, ou dont la ligne n'a pas de date. La section **Hors délai** reçoit une entrée relevée depuis un mois ou plus ; la section **Au fil de l'eau**, les autres ; la section **Reportées**, une entrée dont la ligne porte, après sa date, le numéro du ticket auquel elle a été reportée (`<date> #<ticket> <entrée>`), tant que ce ticket est ouvert. Le script lit l'état de ce ticket par `gh issue view` ; ticket fermé, l'entrée retourne dans l'une des deux autres sections, selon sa date.

Le contrôle notifie, par l'échec de `Findings to treat`, chaque entrée critique à chaque exécution tant qu'elle demeure, et chaque entrée prioritaire nouvelle une seule fois ; il ne notifie jamais une entrée au fil de l'eau. Lors de la toute première exécution, faute de ticket, aucune entrée n'est tenue pour nouvelle.

### La dette au fil de l'eau d'une Pull Request

Les entrées au fil de l'eau sont corrigées par les chantiers qui modifient leurs fichiers, et, hors délai, par une session dédiée ([Dette qualité au fil de l'eau des fichiers modifiés](../../../.speckit/gestion-projet/depot/dette-qualite-au-fil-de-l-eau.md)). Le workflow [`quality-debt.yml`](../../../.github/workflows/quality-debt.yml) relie pour cela le ticket de suivi aux Pull Requests. Comme il s'exécute dans le CI, il fonctionne de la même façon quel que soit l'environnement de la session qui a ouvert la Pull Request, dans le cloud ou sur le poste. Ses deux jobs partagent les fonctions de [`QualityDebt.psm1`](../../../.github/scripts/QualityDebt.psm1), qui retrouvent le ticket par ses deux étiquettes, comme le job `Report`, et lisent ses sections « Hors délai », « Au fil de l'eau » et « Reportées », chaque ligne débarrassée de sa date et, le cas échéant, de son ticket.

Sur une Pull Request, le job `Quality debt along the way` exécute [`Test-QualityDebtHandled.ps1`](../../../.github/scripts/Test-QualityDebtHandled.ps1) à chaque push et à chaque modification de la description. Le script lit les fichiers que la Pull Request modifie, y compris l'ancien chemin d'un fichier déplacé, où le contrôle a relevé ses entrées, puis retrouve le fichier de chaque entrée d'après sa forme : il est en deuxième position pour un mutant et en troisième pour un écart de style. Chaque entrée hors délai ou au fil de l'eau qui porte sur un fichier modifié doit avoir sa ligne dans la description, une entrée reportée n'étant pas celle de la Pull Request mais de son ticket, entre les marqueurs `<!-- quality-debt -->` et `<!-- end-quality-debt -->`, sous la forme `fixed <entrée>`, `rejected <entrée>` ou `deferred #<ticket> <entrée>`. Le job échoue tant qu'il en manque une, et son journal comme son résumé donnent les lignes à ajouter. Comme il s'exécute de nouveau quand la description change, ajouter les lignes suffit, sans nouveau commit. Il échoue aussi s'il ne peut lire ni le ticket ni la Pull Request, pour ne pas laisser croire qu'il n'y a pas de dette. Ce job est un check requis du Ruleset.

Sur un push de `main`, le job `Remove the handled quality debt` exécute [`Remove-QualityDebt.ps1`](../../../.github/scripts/Remove-QualityDebt.ps1). Le script retrouve la Pull Request que le commit a fusionnée, puis retire du ticket les entrées que sa description dit `fixed` ou `rejected`, et elles seules. Une entrée qu'elle dit `deferred #<ticket>` reste, mais il la déplace dans la section « Reportées », avec ce ticket et sa date, ou y remplace le ticket d'une entrée déjà reportée ; une description qui n'a pas encore cette section garde l'entrée où elle est, avec un avertissement. Il relit la description du ticket juste avant de la réécrire. GitHub ne réécrit une description qu'en entier, sans écriture conditionnelle : les retraits partagent donc un groupe de concurrence qui garde en file toutes les exécutions en attente (`queue: max`), si bien qu'ils s'exécutent l'un après l'autre. Un retrait et la réécriture du contrôle hebdomadaire peuvent encore se recouvrir ; une entrée ainsi rétablie disparaît à la réécriture du contrôle suivant.

Les scripts de ce workflow, du contrôle documentaire, du test d'intrusion et de la [tenue des tickets](tenue-des-tickets.md) passent par le même module, [`GitHub.psm1`](../../../.github/scripts/GitHub.psm1), pour chacun de leurs appels à `gh`. Un appel en échec y fait échouer le script, pour ne pas laisser croire qu'il n'y a rien à faire. Comme GitHub refuse de temps à autre un appel (`504 Gateway Timeout`), qu'une seconde tentative fait passer, `Invoke-Gh` tente chaque appel trois fois, à dix secondes d'intervalle, quand une nouvelle tentative ne fait que répéter son effet : une lecture, une description réécrite en entier, une étiquette créée avec `--force`. La création d'un ticket passe au contraire par `Invoke-GhOnce`, qui ne fait qu'une tentative : si GitHub l'avait faite avant de répondre par une erreur, une seconde tentative créerait le ticket en double. Le module décode aussi la sortie de `gh` en UTF-8, car les entrées des mutants contiennent des caractères non ASCII, comme la flèche entre le code muté et son remplacement, qui doivent se retrouver tels que le ticket les porte.

## Le contrôle documentaire hebdomadaire

Ce contrôle s'exécute chaque lundi à 4 h 41 en temps universel. Il ne suit pas le déroulement commun aux deux autres : un seul job, `Documentation audit`, fait la mesure puis met à jour le ticket, car il n'a qu'une source. Ses règles sont celles de [Contrôle documentaire hebdomadaire](../../../.speckit/gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md).

Le job ne récupère du dépôt que le `.speckit/`, `AGENTS.md` et les scripts du CI. [`Measure-Speckit.ps1`](../../../.github/scripts/Measure-Speckit.ps1) mesure la taille en octets de chacun de ces fichiers, sans appeler aucun service. Il lit aussi l'en-tête de chaque fichier Markdown, pour savoir s'il est au socle et quelle est sa description. Seuls les fichiers Markdown ont un budget et des tokens estimés : les maquettes et leurs scripts, que l'utilisateur décide, sont mesurés dans le résumé sans jamais donner d'entrée. Il additionne ensuite ce que lit toute conversation, `AGENTS.md`, les cartes de la racine, de ses dossiers et de `gestion-projet/`, et les concepts du socle, et compare chaque mesure à son budget. Une entrée rejetée par un traitement n'est plus écrite : le script en garde la liste, avec la raison de chaque rejet, et, pour un concept rejeté parce que son contenu sert à qui le lit, au socle ou non, la taille jusqu'à laquelle le rejet vaut ; au-delà, l'entrée revient. Les tailles vont dans le résumé de l'exécution, et les dépassements dans un fichier d'entrées :

| Entrée | Ce qu'elle signale |
| --- | --- |
| `startup` | La lecture imposée à chaque conversation dépasse son budget. |
| `map <fichier>` | Une carte dépasse le budget du socle. |
| `socle <fichier>` | Un concept du socle dépasse le budget du socle. |
| `size <fichier>` | Un autre fichier dépasse le budget d'un concept. |
| `description <fichier>` | La description d'un concept, reprise par la carte, est trop longue. |

Sur `main` seulement, [`Update-DocumentationAudit.ps1`](../../../.github/scripts/Update-DocumentationAudit.ps1) tient ensuite le ticket de suivi, retrouvé par les étiquettes `documentation-audit` et `harness`, de la même façon que le job `Report` des autres contrôles : il réécrit sa description, avec une seule liste d'entrées, puis le crée s'il n'existe pas, ou le rouvre s'il le trouve fermé, quelles que soient ses entrées. Il ne fait que passer au ticket son étiquette, son titre, sa description et ses entrées : la tenue du ticket est la fonction `Update-HarnessIssue` de [`GitHub.psm1`](../../../.github/scripts/GitHub.psm1), qui sert aussi au test d'intrusion, et qui rend les entrées nouvelles ; le script les écrit dans le fichier que lui désigne `-New`, que l'étape passe au job de notification. Le contrôle notifie ainsi une seule fois chaque entrée nouvelle, et rien lors de sa toute première exécution.

## Le test d'intrusion hebdomadaire

Ce contrôle s'exécute chaque lundi à 5 h 07 en temps universel, après les deux autres contrôles hebdomadaires. Il attaque l'application de `main` comme le ferait un attaquant venu d'Internet ; ses règles sont celles de [Test d'intrusion hebdomadaire](../../../.speckit/gestion-projet/depot/test-d-intrusion-hebdomadaire.md). Un seul job, `Pentest audit`, enchaîne les étapes suivantes :

1. Il construit et démarre l'application dans un projet Compose à part, `bdtheque-pentest`, à partir de trois fichiers : `docker-compose.yml`, celui de l'environnement de validation, dont il reprend les valeurs fictives et le chargement des données, et [`.github/pentest/compose.yaml`](../../../.github/pentest/compose.yaml). Ce dernier remet `api` et `frontend` en environnement `Production`, et ajoute le service `zap`. Le second facteur de l'administrateur est activé par un secret fictif, que donne [`pentest.env`](../../../.github/pentest/pentest.env), pour que la page de connexion soit attaquée telle qu'elle est sur un déploiement exposé.
2. Il charge les données de validation par le service `validation-data`.
3. Il lance le service `zap`, qui exécute ZAP (*Zed Attack Proxy*) dans son image officielle de GHCR. ZAP rejoint le seul réseau `frontend`, que déclare ce fichier : il joint `frontend` par son nom, sans port publié, et ne voit ni `api` ni `db`. Il suit le plan [`zap.yaml`](../../../.github/pentest/zap.yaml) de son *Automation Framework* : d'abord l'administration, connecté comme administrateur, puis tout le site sans connexion. Les attaques de la page de connexion déclenchent en effet sa limitation des échecs, qui empêcherait ensuite la connexion. Pour chaque partie, il explore le site avec un robot classique puis avec un robot qui pilote un navigateur sans interface, attend la fin de l'analyse passive des réponses, puis attaque. Chaque exploration et chaque attaque a sa durée maximale. La connexion se fait dans le même navigateur, en remplissant les champs de la page de connexion, dont le code du second facteur, que ZAP calcule à partir du secret. Pour savoir si la session est toujours ouverte, ZAP relit l'accueil de l'administration, qui ne montre le formulaire de déconnexion qu'à l'administrateur connecté. Si l'exploration de l'administration trouve moins de dix adresses, la connexion a échoué, et le plan échoue plutôt que de laisser croire à une administration sans faille. Les identifiants d'une fiche dans une adresse sont traités comme une donnée, pour que toutes les fiches d'un type ne soient pas attaquées une à une. ZAP écrit trois rapports : l'un en JSON, l'autre en HTML, le dernier sur le déroulement de sa connexion.
4. [`Get-PentestFindings.ps1`](../../../.github/scripts/Get-PentestFindings.ps1) lit le rapport JSON. Il écrit une entrée par règle et par page, `<risque> <règle> <alerte>: <page>`, par exemple `Medium 10038 Content Security Policy (CSP) Header Not Set: /albums/{id}`. La page perd sa requête, que remplit l'attaque, et l'identifiant d'une fiche y devient `{id}`, car chaque exécution crée de nouvelles fiches : une entrée reste ainsi la même d'une semaine à l'autre. Les alertes informatives et les faux positifs ne donnent pas d'entrée. Un faux positif, c'est une alerte qu'un filtre du plan (`alertFilter`) a marquée comme telle, avec sa raison en commentaire. Le script écrit aussi dans le résumé de l'exécution le nombre d'entrées par risque. Un rapport sans aucun site le fait échouer, car l'attaque n'a rien atteint.
5. Il lit dans l'API de l'application attaquée, que l'environnement de validation expose au seul poste, les indicateurs de sa mesure d'audience : ceux de l'administrateur, puis ceux des visiteurs. La mesure a relevé chaque écran et chaque action qu'a utilisés ZAP, comme pour tout utilisateur. La requête porte la clé interne fictive de l'environnement de validation.
6. [`Get-PentestCoverage.ps1`](../../../.github/scripts/Get-PentestCoverage.ps1) confronte ces indicateurs aux fonctions que suit la mesure. Il lit ces fonctions dans [`AudienceFunction.cs`](../../../src/Bdtheque.Frontend/Audience/AudienceFunction.cs), qui en est la seule liste, car l'API ne connaît que les fonctions utilisées. Il écrit dans `coverage.md` le nombre d'utilisations de chaque fonction, connecté et sans connexion, et dans le résumé de l'exécution les comptes et les fonctions jamais atteintes. Des indicateurs sans aucune utilisation le font échouer, car on ne sait plus alors ce que l'attaque a atteint. Ni cette étape ni la précédente n'empêchent de tenir le ticket de suivi.
7. Il garde les rapports et la couverture en artefact (`pentest-reports`) pendant trente jours, même si une étape précédente a échoué.
8. Sur `main` seulement, [`Update-PentestAudit.ps1`](../../../.github/scripts/Update-PentestAudit.ps1) tient le ticket de suivi, retrouvé par les étiquettes `pentest-audit` et `harness`, par la même fonction `Update-HarnessIssue` que le contrôle documentaire, et passe les failles nouvelles au job de notification.
9. Il arrête l'application et supprime ses volumes, quoi qu'il soit arrivé.

Le contrôle notifie une seule fois chaque faille nouvelle, rien lors de sa toute première exécution, et son job `Pentest audit` échoue chaque fois que l'attaque n'a pas pu se faire, ce qui est un problème technique. Les pages interactives de Blazor échangent avec le serveur par un circuit SignalR, que ZAP n'attaque pas : il en attaque le rendu initial et les paramètres de l'adresse. Les actions de ce circuit figurent donc parmi les fonctions jamais atteintes.

Le test d'intrusion se lance aussi sur le poste, pour essayer une modification du plan. Il suffit de reprendre les commandes du workflow avec les mêmes fichiers Compose et les mêmes fichiers de valeurs, et de donner dans `PENTEST_REPORTS` le dossier où ZAP écrit ses rapports. Les ports de l'environnement de validation se changent alors par les variables `FRONTEND_PORT` et `API_PORT`, pour que l'essai ne gêne pas un environnement de validation déjà lancé.

## Le contrôle de sécurité quotidien

Ce contrôle s'exécute chaque jour à 6 h 11 en temps universel. Trois jobs relèvent les vulnérabilités connues, un quatrième relève les versions disponibles, et un dernier en fait la synthèse :

| Job | Ce qu'il relève | Forme de ses entrées |
| --- | --- | --- |
| `NuGet packages` | Il exécute `dotnet list package --vulnerable --include-transitive` sur la solution, qui confronte chaque package, y compris ceux qu'on n'utilise qu'indirectement, aux avis de la *GitHub Advisory Database*, la base des vulnérabilités publiées que tient GitHub. | `nuget <package>: <avis>` |
| `Docker image (api, frontend, db)` | Il analyse avec Docker Scout, sous le compte `tetram76`, les images publiées `tetram76/bdtheque-api:nightly` et `tetram76/bdtheque-frontend:nightly`, ainsi que l'image de `db` qu'il lit dans `docker-compose.yml`. Il relève toutes leurs vulnérabilités connues, qu'une correction existe ou non. | `image <image>: <CVE>` |
| `GitHub Actions` | Pour chaque action utilisée par les workflows, à la version qu'indique le commentaire placé à côté de son empreinte, il interroge la *GitHub Advisory Database* (`/advisories?ecosystem=actions&affects=…`). Une action située dans un sous-dossier compte comme le dépôt qui la contient. | `action <action>: <avis>` |
| `Available versions` | Il exécute le relevé des versions décrit plus bas, et en garde le résultat en JSON (`updates.json`). | — |
| `Report` | Il met à jour le ticket par [`Update-SecurityAudit.ps1`](../../../.github/scripts/Update-SecurityAudit.ps1), mais seulement sur `main`. Il s'exécute même si un autre job a échoué. | — |

Les jobs `NuGet packages` et `GitHub Actions` relèvent aussi les corrections disponibles : pour chaque vulnérabilité, ils lisent dans son avis la première version qui la corrige, et l'écrivent sous la forme `nuget <package>: <version> (<avis>)` ou `action <action>: <version> (<avis>)`. Une image n'a pas d'avis de ce genre. Le script tient donc pour une correction possible toute version plus récente, de la même version majeure, de l'image dont elle dépend : l'image officielle de PostgreSQL pour `db`, et l'image `aspnet` de .NET pour `api` et `frontend`. Il ne le fait que si l'image a au moins une vulnérabilité connue.

Traiter ce ticket demande une session d'agent, inutile les jours où rien n'a changé. Le script compare donc les relevés à la description précédente, et range dans la section « À traiter » ce qui justifie un traitement. Chaque point y commence par un mot qui dit sa nature :

| Point | Quand le script l'ajoute |
| --- | --- |
| `vulnerability <entrée>` | La vulnérabilité ne figurait pas dans la liste précédente. |
| `correction <entrée>` | La correction ne figurait pas dans la liste précédente des corrections disponibles. |
| `upgrade <mois>` | Une version publiée depuis au moins sept jours est disponible, et la montée de ce mois n'a pas encore été demandée. La ligne `Dernière montée mensuelle demandée` de la description garde le dernier mois demandé. |
| `check <relevé> failed` | Le job de ce relevé n'a pas laissé de résultat. Ses entrées précédentes restent alors dans le ticket, pour ne pas passer pour nouvelles quand il réussira de nouveau. |

Un point reste dans cette section d'une exécution à l'autre, jusqu'à ce que l'agent le retire après l'avoir traité, ou jusqu'à ce qu'il n'ait plus d'objet, par exemple parce que la vulnérabilité a disparu. Les deux autres sections, « Corrections disponibles » et « Vulnérabilités connues », restent complètes : elles servent de référence à la comparaison suivante. Si la section « À traiter » manque dans la description, le script ne peut pas savoir ce qui a été traité, et y remet toutes les entrées. Si le job `Report` échoue lui-même, la description n'est pas réécrite, et la date de `Dernier contrôle`, qui vieillit, le révèle à la reprise du travail.

Ce contrôle notifie une seule fois chaque vulnérabilité nouvelle, et non chaque jour tant qu'elle reste connue. Les images de l'application qu'il analyse sont celles de la dernière publication `nightly` ([Déploiement et environnement de validation](../architecture/deploiement.md)) : une correction fusionnée n'y apparaît qu'après la publication suivante.

## Le relevé des versions

Le contrôle de sécurité dit quelles vulnérabilités sont connues, mais pas quelles nouvelles versions existent. C'est l'objet du relevé des versions, que l'agent mène avec [`Get-DependencyUpdates.ps1`](../../../scripts/Get-DependencyUpdates.ps1) quand il traite le ticket, et que le contrôle de sécurité exécute chaque jour pour savoir si un traitement est dû ; `-Json` écrit alors aussi les versions dans un fichier. Le script demande `dotnet`, `git` et un `gh` authentifié ; il ne lit que les sources officielles et ne modifie rien. Il s'exécute sur le poste comme dans une session cloud, dont le proxy refuse GraphQL et l'API des autres dépôts : il lit le dépôt lui-même par l'API REST de GitHub, et les versions des actions par `git`. Il liste chaque version disponible avec sa portée et sa date :

- Pour les packages NuGet, les outils .NET locaux et les actions des workflows, il donne la version la plus récente de la version majeure en usage et, à part, la version majeure la plus récente.
- Pour les images de .NET, qu'il lit dans [`docker/api/Dockerfile`](../../../docker/api/Dockerfile), il donne le dernier SDK et le dernier runtime du canal en usage, ainsi que chaque canal LTS plus récent.
- Pour l'image PostgreSQL de `docker-compose.yml`, il donne la version la plus récente de sa version majeure, la version majeure la plus récente, et une version d'Alpine plus récente s'il en existe une.
- Pour l'image de ZAP du test d'intrusion, qu'il lit dans [`.github/pentest/compose.yaml`](../../../.github/pentest/compose.yaml), il donne les versions plus récentes comme pour une action. ZAP publie en effet chaque image `X.Y.Z` avec la release `vX.Y.Z` de son dépôt.
- Pour PowerShell, Java et Ubuntu, il ne signale qu'une série plus récente. Une série est une version sans son numéro de correctif, comme PowerShell 7.4 ou Java 21 : c'est tout ce que le dépôt en fixe, et l'exécuteur, l'image ou le poste qui fournit la technologie en apporte les correctifs. Seules comptent les séries LTS, celles que leur éditeur maintient à long terme.

Le script lit la série en usage là où les fichiers versionnés l'écrivent : la première ligne de chaque script pour PowerShell (`#Requires -Version`), `java-version` dans les workflows pour Java, `runs-on` pour l'Ubuntu des exécuteurs, et le nom de code qui termine le tag de l'image de Playwright dans [`Test-Captures.ps1`](../../../scripts/Test-Captures.ps1) pour l'Ubuntu des captures. Quand des scripts demandent des séries différentes, chacune donne sa ligne. Si le script ne trouve plus aucune version pour l'une de ces technologies, il s'arrête, car elle sortirait sinon du relevé sans que personne ne le voie. Le test [`VersionWatchCoverageTests`](../../../tests/Bdtheque.Infrastructure.Tests/VersionWatchCoverageTests.cs) complète cette protection : il cherche dans le dépôt les images, les outils installés par les workflows, les actions et les scripts PowerShell, et échoue si le relevé ne lit pas la version de l'un d'eux.

Les versions d'une action sont les tags `vX.Y.Z` de son dépôt, que le module [`DependencyUpdates.psm1`](../../../scripts/DependencyUpdates.psm1) lit par `git ls-remote`, chacun avec le commit qu'il désigne (celui du tag annoté une fois déréférencé). Seule leur release donne leur date de publication, que le module lit par l'API de GitHub pour les versions qu'il signale ; la date d'un tag, ou de son commit, n'en tient pas lieu, car elle peut précéder la publication de plusieurs années. La colonne `TooRecent` signale une version publiée depuis moins de sept jours, seuil réglable par `-MinimumAgeDays`. Elle vaut `unknown`, avec un avertissement, pour une version dont la date de publication ne peut pas être lue, comme le tag d'une action qui n'a pas de release : une telle version n'est jamais présentée comme assez ancienne pour être retenue. Le script affiche ensuite les vulnérabilités connues des packages NuGet, puis la dernière exécution du contrôle de sécurité sur `main` et les vulnérabilités de son ticket. Il s'arrête si l'empreinte d'une action ne correspond pas au commit de la version indiquée dans son commentaire.

```powershell
./scripts/Get-DependencyUpdates.ps1
```

Dans une session cloud, le proxy refuse l'API de GitHub de tout autre dépôt que celui de la session : exécuté là, le script ne pourrait pas dater les releases des actions, et marquerait `unknown` chacune de leurs versions plus récentes. L'agent y lance donc le relevé dans GitHub Actions, où cette API répond. [`Invoke-DependencyUpdates.ps1`](../../../scripts/Invoke-DependencyUpdates.ps1) déclenche le workflow [`dependency-updates.yml`](../../../.github/workflows/dependency-updates.yml), qui exécute `Get-DependencyUpdates.ps1` avec le jeton du workflow et encadre sa sortie de deux marqueurs. Chaque lancement passe au workflow une demande qui lui est propre, que le workflow reprend dans le titre de son exécution : le script reconnaît ainsi sa propre exécution, jamais celle d'un autre lancement, sur une autre branche ou pour une autre session, puis la suit par son identifiant jusqu'à sa fin, et affiche le relevé qu'il lit entre ces marqueurs dans le journal du job. Il ne fait appel qu'à l'API REST du dépôt lui-même, la seule que le proxy laisse passer. Il lit la liste complète des exécutions du dépôt, parce que les listes filtrées par workflow ou par branche peuvent être en retard sur elle. Une exécution en échec, ou qui ne se termine pas dans son délai (quinze minutes par défaut), le fait échouer, avec le journal du job dans le premier cas.

```powershell
./scripts/Invoke-DependencyUpdates.ps1
```

## Invariants à préserver

- Aucun de ces contrôles n'écrit dans le dépôt ni n'ouvre de Pull Request : ils ne tiennent que leur ticket. Le workflow de la dette au fil de l'eau n'écrit pas non plus dans le dépôt ; seul son job de retrait modifie le ticket.
- Une entrée ne porte ni numéro de ligne ni version. Sinon, chaque modification voisine ou chaque montée de version en ferait une entrée nouvelle, et déclencherait une notification.
- Le ticket de suivi est retrouvé par ses deux étiquettes, jamais par son titre, que l'utilisateur peut changer.
- Aucun de ces contrôles n'est un check requis : une vulnérabilité sans correction, une dette de qualité, une faille relevée par le test d'intrusion ou un dépassement de budget de lecture ne bloque aucune fusion.
- ZAP n'atteint que `frontend`, par le seul réseau de celui-ci, comme Internet l'atteint : le test d'intrusion n'éprouve pas ce qui est derrière `frontend` comme s'il était exposé.
