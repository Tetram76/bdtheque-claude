---
title: 'Déploiement et environnement de validation'
description: 'Cette page explique comment l''application est publiée et installée sur le NAS, comment plusieurs versions y cohabitent, comment la version d''une Pull Request se lance sur le poste pour sa validation, et comment le guide de validation d''un thème et son parcours sont produits ; à lire pour toute question de mise en service, de ports ou de validation.'
code:
  - 'docker-compose.yml'
  - '.env.example'
  - 'docker/**'
  - 'scripts/Start-Validation.ps1'
  - 'scripts/Stop-Validation.ps1'
  - 'scripts/ValidationEnvironment.psm1'
  - 'scripts/Update-ThemeValidationPath.ps1'
  - 'src/Bdtheque.ValidationGuide/**'
  - 'src/Bdtheque.ValidationPath/**'
  - '.github/workflows/docker-publish.yml'
  - '.github/scripts/New-DeploymentPackage.ps1'
  - '.github/deployment/**'
---

# Déploiement et environnement de validation

L'application se déploie toujours à partir du même fichier, [`docker-compose.yml`](../../../docker-compose.yml). En production, Docker Compose l'utilise tel quel et télécharge les images publiées sur Docker Hub, ou bien la version qu'en donne le paquet de déploiement d'une release, qui télécharge celles de GitHub Container Registry. Pour la validation d'une Pull Request sur le poste du développeur, un second fichier vient le surcharger et les images sont construites localement. Les exigences que ces deux usages respectent sont dans [Déploiement](../../../.speckit/contraintes-techniques/architecture-deploiement/deploiement.md) et [Hébergement](../../../.speckit/contraintes-techniques/architecture-deploiement/hebergement.md) ; la procédure d'installation pas à pas est dans le [`README.md`](../../../README.md).

## Les images et leur publication

L'application est livrée sous la forme de deux images Docker, `tetram76/bdtheque-api` et `tetram76/bdtheque-frontend`. Chacune est construite en deux étapes par son Dockerfile ([`docker/api/Dockerfile`](../../../docker/api/Dockerfile), [`docker/frontend/Dockerfile`](../../../docker/frontend/Dockerfile)) : une première image, celle du SDK .NET, compile le code, puis seul le résultat est copié dans une image d'exécution ASP.NET Core *chiseled*, c'est-à-dire réduite au strict nécessaire, sans shell ni gestionnaire de paquets. La base de données n'a pas d'image propre au projet : `db` utilise l'image officielle de PostgreSQL, à une version épinglée dans `docker-compose.yml`.

Le workflow [`docker-publish.yml`](../../../.github/workflows/docker-publish.yml) publie ces images sur Docker Hub, jamais à chaque fusion. Il s'exécute chaque nuit sur `main` et publie alors les images sous le seul tag `nightly`, en remplaçant les précédentes. Il peut aussi être lancé à la demande, sur une branche ou sur le tag d'une version ; les images reçoivent alors le nom de la branche, le tag `sha-<commit>`, qui désigne exactement le commit construit, et, pour une version, son numéro.

Le schéma suivant, tracé à la main d'après le workflow, répond à la question : quel déclenchement produit quels tags sur Docker Hub ?

```mermaid
flowchart LR
    nightly["Exécution de chaque nuit,<br/>sur main"]
    demand["Exécution à la demande,<br/>sur une branche ou une version"]
    tagNightly["Tag nightly<br/>(remplacé chaque nuit)"]
    tagBranch["Tag du nom de la branche"]
    tagSha["Tag sha-commit"]
    tagVersion["Tag du numéro de version"]

    nightly --> tagNightly
    demand --> tagBranch
    demand --> tagSha
    demand -- "sur le tag d'une version" --> tagVersion
```

Une version publiée a deux particularités. Ses images sont poussées aussi sur GitHub Container Registry, sous `ghcr.io/tetram76/bdtheque-api` et `ghcr.io/tetram76/bdtheque-frontend`, où elles sont publiques ; elles n'y reçoivent que le numéro de la version, et y sont poussées par la même étape que leurs tags Docker Hub, si bien que les deux registres reçoivent la même image. Ensuite, la publication joint à la release de la version un paquet de déploiement, `bdtheque-<version>.zip`, pour installer l'application sans ses sources. Le script [`New-DeploymentPackage.ps1`](../../../.github/scripts/New-DeploymentPackage.ps1) le construit à partir des fichiers du dépôt au tag de la version : il reprend `docker-compose.yml` en faisant pointer ses images sur `ghcr.io`, au numéro de la version, et en retirant les sections `build`, qui exigeraient les sources ; il reprend `.env.example` sans la variable du tag des images, que le fichier Compose fixe désormais ; il y ajoute la procédure [`DEPLOIEMENT.md`](../../../.github/deployment/DEPLOIEMENT.md), dont les liens mènent aux sources du tag de la version, que le script substitue à `{{VERSION}}`, et les notes de la release, que le workflow lit sur la release publiée et que le script refuse vides. Ces notes sont suivies de l'historique : le workflow liste les releases publiées, et le script ajoute la section des changements de celles qui précèdent la version, de la plus récente à la plus ancienne, sous le titre de chaque release et ses propres titres abaissés d'un niveau, refusant une release qui n'en a pas, sans les versions 0 à partir de 1.0.0. Si l'un de ces fichiers n'a plus la forme que le script attend, celui-ci échoue au lieu de produire un paquet qui déploierait autre chose, ce que vérifie [`DeploymentPackageTests`](../../../tests/Bdtheque.Infrastructure.Tests/DeploymentPackageTests.cs). Ces tests vérifient aussi que la procédure nomme chacun des réglages du `.env.example` du paquet : elle est la seule explication que reçoit celui qui déploie, si bien qu'un réglage ajouté au `.env.example` sans être décrit dans la procédure fait échouer les tests.

## La production et les pré-versions sur le NAS

Le NAS peut faire tourner plusieurs versions de l'application en même temps : la production, mais aussi une version candidate ou une version de développement. Chaque version y est un **projet Compose** distinct, c'est-à-dire un dossier qui contient le `docker-compose.yml` de cette version et son propre fichier `.env`. Docker Compose nomme les conteneurs, les réseaux et le volume de la base d'après le nom du projet ; deux versions n'ont donc rien en commun, ni base, ni réseau, ni secret interne. C'est pour cette raison que `docker-compose.yml` ne fixe aucun nom de conteneur, de réseau ou de volume. Les raisons de ce choix sont dans [Plusieurs versions sur le NAS](../../../.speckit/choix-implementation/deploiement/plusieurs-versions-sur-le-nas.md).

Seule la production est publiée sur Internet, derrière le reverse proxy du NAS, qui reçoit les requêtes en HTTPS et les retransmet en HTTP au `frontend` de la production. Les pré-versions sont jointes directement en HTTP, sur le réseau local, chacune sur son propre port.

Le schéma suivant, tracé à la main d'après la procédure du `README.dev.md`, répond à la question : comment le navigateur atteint-il chacune des versions installées sur le NAS ? Les noms des projets y sont des exemples, que rien n'impose.

```mermaid
flowchart TB
    internet["Navigateur, depuis Internet"]
    local["Navigateur, sur le réseau local"]
    proxy["Reverse proxy du NAS"]

    subgraph nas["NAS Synology"]
        prod["Projet bdtheque<br/>production"]
        rc["Projet bdtheque-rc<br/>version candidate"]
        dev["Projet bdtheque-dev<br/>version de développement"]
    end

    internet -- "HTTPS" --> proxy
    proxy -- "HTTP" --> prod
    local -- "HTTP, port propre" --> rc
    local -- "HTTP, port propre" --> dev
```

Chaque projet choisit dans son `.env` le tag des images qu'il utilise : le numéro de la version pour la production, `sha-<commit>` pour une pré-version. Au démarrage, `api` applique lui-même les migrations du schéma à sa base avant de servir la moindre requête ; aucune étape d'installation séparée n'est nécessaire pour mettre la base à jour.

Le fichier [`.env.example`](../../../.env.example) sert de modèle à ce `.env`. Certaines valeurs n'ont pas de défaut : le mot de passe de la base, le secret interne partagé entre `frontend` et `api`, et le compte de l'administrateur. Si l'une d'elles manque, `docker compose` refuse de démarrer. Une fois lancés, `api` et `frontend` valident à leur tour leur configuration et s'arrêtent si elle est incorrecte ; `frontend` s'arrête en particulier quand `PUBLIC_URL` est une adresse `https` sans le secret du second facteur de l'administrateur, `ADMIN_TOTP_SECRET` ([Authentification et appels internes](../mecanismes/authentification-et-appels-internes.md)) ; `api` refuse aussi de démarrer si le dossier des visuels n'est pas accessible en écriture. Ce dossier est le seul que l'application écrive sur le NAS. Pour qu'un dossier créé depuis l'interface du NAS convienne tel quel, la variable facultative `API_USER` fait tourner `api` sous un utilisateur (`uid:gid`) qui peut y écrire, sans en être forcément le propriétaire ; sans elle, Compose n'impose aucun utilisateur et `api` tourne sous celui de son image. Les deux autres conteneurs gardent toujours l'utilisateur de leur image.

Le fichier Compose ne déclare de bilan de santé que pour `db`. Ceux d'`api` et de `frontend` sont portés par leurs images, dont le Dockerfile exécute une petite sonde .NET, faute de shell et de `curl` ; `frontend` attend qu'`api` soit en bonne santé pour démarrer, comme `api` attend `db`.

## L'environnement de validation sur le poste

Avant de fusionner une Pull Request qui change ce que voit l'utilisateur, celui-ci la valide en la faisant tourner sur son propre poste. Une seule commande, [`Start-Validation.ps1`](../../../scripts/Start-Validation.ps1), lance la version complète de la Pull Request (ou de n'importe quel commit), avec des données fictives, la documentation technique du même commit et le guide de validation d'un thème. Elle n'exige que `git` et un service Docker démarré ; ni le SDK .NET ni aucun fichier à modifier ne sont nécessaires. Les raisons de ce dispositif sont dans [Environnement de validation fonctionnelle](../../../.speckit/choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md), et la marche à suivre dans le [`README.dev.md`](../../../README.dev.md).

Le script procède dans l'ordre suivant. Il prend d'abord le verrou de l'environnement, qu'il garde jusqu'à sa dernière étape ; si un autre lancement ou un arrêt le tient, il s'arrête aussitôt en le disant. Il interroge ensuite le service Docker, par un processus qu'il abandonne et tue au bout de 15 secondes, si bien qu'un service absent, arrêté ou figé arrête le lancement avec un message qui dit de démarrer Docker Desktop ou Rancher Desktop, au lieu de le laisser attendre sans fin. Il récupère ensuite le commit de tête de la Pull Request, puis refuse de continuer si l'environnement exécute déjà une autre version. Il en extrait alors les sources par `git archive` dans un dossier temporaire : les modifications non commitées de la copie de travail ne jouent donc aucun rôle dans ce qui est validé. Il supprime ensuite l'environnement précédent avec ses données, sauf si l'option `-KeepData` demande de les garder, si bien que chaque validation repart d'une base vide. Il construit alors les images et démarre les services, en attendant qu'ils soient en bonne santé. Il charge enfin les données de validation, sauf avec les options `-Empty` ou `-KeepData`.

Le script n'est jamais silencieux. Sa toute première ligne, écrite avant le chargement du module, annonce ce qu'il lance : un lancement qui n'affiche même pas cette ligne n'a donc pas exécuté le script. Il nomme ensuite chaque étape au moment où il l'entreprend. Lorsqu'il ne lance rien, il le dit sur la sortie d'erreur et se termine avec le code 1 : un refus (verrou tenu, service Docker sans réponse, autre version en cours) donne sa raison et ce qu'il faut faire, tandis que l'échec d'une étape, par exemple un numéro de Pull Request inconnu ou une construction qui échoue, nomme l'étape, reprend le message de l'outil et invite à relancer la commande une fois la cause corrigée. Le module [`ValidationEnvironment.psm1`](../../../scripts/ValidationEnvironment.psm1) écrit ces messages lui-même plutôt que de laisser PowerShell présenter l'erreur, qui l'encadrerait de sa catégorie et d'une ligne du script sans rien dire de plus à l'utilisateur.

Le schéma suivant, tracé à la main d'après le script, répond à la question : par quelles étapes passe la commande de validation, quand refuse-t-elle de démarrer, et quelles étapes ses options sautent-elles ?

```mermaid
flowchart TB
    lock["Prise du verrou<br/>de l'environnement"]
    busy(["Refus : autre lancement<br/>ou arrêt en cours"])
    docker["Interrogation du service<br/>Docker, 15 secondes au plus"]
    silent(["Refus : service Docker<br/>absent ou sans réponse"])
    fetch["Récupération du commit<br/>de tête de la Pull Request"]
    other(["Refus : autre version<br/>en cours d'exécution"])
    extract["Extraction des sources<br/>par git archive"]
    down["Suppression de l'environnement<br/>précédent et de ses données"]
    up["Construction des images<br/>et démarrage des services"]
    load["Chargement des<br/>données de validation"]
    done(["Adresses affichées,<br/>verrou rendu"])

    lock -- "déjà tenu" --> busy
    lock -- "obtenu" --> docker
    docker -- "pas de réponse" --> silent
    docker -- "réponse" --> fetch
    fetch -- "autre version démarrée" --> other
    fetch -- "environnement arrêté<br/>ou même version" --> extract
    extract -- "sans -KeepData" --> down --> up
    extract -- "avec -KeepData" --> up
    up -- "sans -Empty ni -KeepData" --> load --> done
    up -- "avec -Empty ou -KeepData" --> done
```

Le projet Compose de validation, nommé `bdtheque-validation`, combine `docker-compose.yml` et la surcharge [`docker/validation/compose.yaml`](../../../docker/validation/compose.yaml). Les valeurs de configuration, fixes et fictives, sont lues dans [`validation.env`](../../../docker/validation/validation.env), si bien qu'il n'y a rien à générer. Les images y sont construites sous des noms propres à la validation (`bdtheque-validation-*`) et ne remplacent jamais, sur le poste, celles de Docker Hub. Les conteneurs `api` et `frontend` y tournent dans l'environnement ASP.NET Core `Validation`, qui se comporte comme la production à deux ajouts près : `api` sert la documentation de son contrat HTTP, et `frontend` accepte qu'une page impose son thème par le paramètre `?theme=` de son adresse. Le compte de l'administrateur n'y a pas de second facteur : comme sur un déploiement interne en HTTP, l'identifiant et le mot de passe suffisent à la connexion.

Le schéma suivant, tracé à la main d'après les deux fichiers Compose, répond à la question : quels services le projet de validation démarre-t-il, et lesquels le navigateur du poste peut-il joindre, sur quel port ?

```mermaid
flowchart LR
    browser["Navigateur du poste"]

    subgraph project["Projet Compose bdtheque-validation"]
        frontend["frontend"]
        api["api"]
        db[("db")]
        docs["docs<br/>documentation technique"]
        guide["validation-guide<br/>guide de validation d'un thème"]
        data["validation-data<br/>chargement ponctuel"]
    end

    browser -- "127.0.0.1:8180<br/>application" --> frontend
    browser -- "127.0.0.1:8181<br/>documentation de l'API" --> api
    browser -- "127.0.0.1:8182" --> docs
    browser -- "127.0.0.1:8183" --> guide
    frontend --> api
    data --> api
    api --> db
```

Tous les ports ne sont ouverts que sur l'adresse locale du poste, `127.0.0.1`, et ne sont donc pas joignables depuis le réseau. Le port de l'application est donné par `FRONTEND_PORT`, celui de la documentation de l'API (Scalar, sous `/scalar/v1`) par `API_PORT`, et celui de la documentation technique par `DOCS_PORT`, celui du guide de validation d'un thème par `GUIDE_PORT`. Le service `validation-data` n'est démarré qu'à la demande du script : il charge les données une fois, en appelant l'API d'administration, puis s'arrête.

Le service `docs` sert la documentation technique du commit validé. Son image, construite par [`docker/validation-docs/Dockerfile`](../../../docker/validation-docs/Dockerfile), part du dossier `docs/tech/` de ce commit, dont l'empreinte est inscrite au pied de chaque page. Son fonctionnement est détaillé dans [Consulter, construire, vérifier et maintenir](../documentation/consulter-et-maintenir.md).

Le service `validation-guide` sert le guide de validation d'un thème, décrit plus bas. Il appartient au profil Compose `theme`, que le script n'active qu'avec l'option `-Theme` : une validation habituelle ne le démarre pas, alors que chaque lancement supprime les services de tous les profils. Il ne joint aucun autre service : c'est le navigateur du poste qui ouvre les écrans de `frontend` que le guide lui désigne. Le guide lit seulement, dans le volume `landmarks` que le chargement des données remplit, les identifiants des fiches que ses étapes ouvrent.

Pour arrêter l'environnement, [`Stop-Validation.ps1`](../../../scripts/Stop-Validation.ps1) supprime les conteneurs, les réseaux, les données (sauf avec `-KeepData`) et les sources extraites, puis affiche la version qu'il a arrêtée, ou dit qu'il n'y avait rien à arrêter lorsque l'environnement ne tournait pas. Il prend le même verrou, interroge le service Docker de la même façon et nomme ses étapes comme le lancement. Il garde les images construites, si bien que la validation suivante ne reconstruit que ce que sa Pull Request a changé.

### Un seul environnement par poste

Le nom du projet, les ports, les noms des images et le dossier des sources extraites sont fixes : tous les clones et worktrees du dépôt lancent donc le même environnement. Sans précaution, deux lancements proches se mélangeraient, car le second supprimerait et réécrirait les sources pendant que le premier construit ses images, et un arrêt supprimerait les conteneurs et les sources d'un lancement en cours. Les deux scripts partagent pour l'éviter le module [`ValidationEnvironment.psm1`](../../../scripts/ValidationEnvironment.psm1), qui leur donne deux protections.

La première est un verrou du poste. Chaque lancement et chaque arrêt ouvre en exclusivité le fichier `bdtheque-validation.lock` du dossier temporaire de l'utilisateur, à côté des sources extraites, et le garde ouvert jusqu'à sa dernière étape. Une seconde opération échoue aussitôt à l'ouvrir et s'arrête sans rien toucher, en citant celle qui le tient, que décrit le fichier voisin `bdtheque-validation.holder` : son objet, son heure de début, le dossier du dépôt et le processus qui l'a lancée. Le système rend le verrou à la fin du processus, même interrompu ou tué, si bien qu'aucun lancement avorté ne laisse l'environnement bloqué.

La seconde porte sur la version qui tourne. Chaque conteneur du projet porte le label `bdtheque.validation.version`, qui vaut `pull-request:<numéro>` pour une Pull Request, ou `commit:<empreinte>` pour un commit lancé avec `-Ref`. Ce label ne vient pas des fichiers Compose du commit validé, qui peut être antérieur à ce mécanisme : le script écrit lui-même, à côté des sources extraites, une surcharge `validation-version.yaml` qui le pose sur chacun des services que ces fichiers déclarent. Un lancement lit ce label sur les conteneurs que Compose a créés pour le projet, reconnaissables à leur label `com.docker.compose.oneoff`, et non sur un conteneur créé à la main depuis l'une de ses images, qui hérite seulement du nom du projet. Il refuse de continuer si l'environnement exécute une autre version, jusqu'à ce qu'il soit arrêté. Relancer la même Pull Request reste permis, même après un push : c'est ainsi qu'on remet l'environnement à zéro.

## Le guide de validation d'un thème

Un thème ajouté se décline sur tous les écrans, et l'utilisateur ne peut pas les parcourir tous dans tous leurs états pour le valider. Il le valide donc sur un **parcours** d'écrans réels qui montrent ce qu'un thème change, et non chaque règle de chaque écran : un thème donne ses valeurs aux **contrats** du thème de base, les propriétés personnalisées que lisent les feuilles partagées (celle du thème de base, celle de l'application et les styles propres aux composants), et dessine dans sa propre feuille ce qu'il a en propre. Le parcours compte donc des étapes communes à tous les thèmes, qui montrent chaque contrat qu'un écran lit, puis, pour chaque thème, des étapes propres qui montrent ce que sa feuille dessine et que les étapes communes ne montrent pas dans ce thème. Le projet [`Bdtheque.ValidationGuide`](../../../src/Bdtheque.ValidationGuide/) le présente étape par étape, et le projet [`Bdtheque.ValidationPath`](../../../src/Bdtheque.ValidationPath/) le calcule. Les règles que ce dispositif applique sont dans [Validation fonctionnelle](../../../.speckit/gestion-projet/revue-tickets/validation-fonctionnelle.md) et [Guide de validation d'un thème](../../../.speckit/choix-implementation/deploiement/guide-de-validation-d-un-theme.md).

### Le calcul du parcours

Les écrans candidats sont décrits dans [`Path/states.json`](../../../src/Bdtheque.ValidationGuide/Path/states.json). Chacun de ces **états** est une adresse du frontend dans un état que ses écrans produisent, accompagnée du texte que le guide en dira. Comme les identifiants des fiches sont tirés à chaque chargement des données, une adresse désigne une fiche par un **repère** entre accolades, par exemple `{album.lighthouse}`, que le chargeur des données enregistre en créant la fiche, puis écrit dans le volume `landmarks`.

Le script [`Update-ThemeValidationPath.ps1`](../../../scripts/Update-ThemeValidationPath.ps1) compare d'abord, comme les tests décrits plus bas, le parcours gardé dans le dépôt aux feuilles et aux états de la copie de travail ; s'il est à jour, il s'arrête sans lancer l'environnement de validation, sauf avec l'option `-Force`. Sinon, il lance l'environnement sur le commit courant, puis exécute `Bdtheque.ValidationPath`. Celui-ci ouvre chaque état dans Chromium, par Playwright, dans chaque thème proposé et aux deux largeurs des captures de référence, avec les données puis avec une collection vide. Un état n'est mesuré qu'une fois la page prête : chargée, dessinée, et ses formulaires interactifs (une saisie, un panneau latéral, les critères de la recherche avancée) rendus par leur circuit, qui les redessine à son démarrage et changerait sinon la page pendant la mesure. Pendant l'ouverture, le protocole DevTools de Chromium relève les règles de style que la page applique (`CSS.startRuleUsageTracking`). Les règles qui n'agissent qu'au survol ou au focus du clavier ne s'appliquent d'elles-mêmes sur aucune page : la mesure force donc cet état sur leurs éléments (`CSS.forcePseudoState`), le survol sur grand écran seulement, et note que ces règles demandent une interaction. Les états d'un même thème et d'une même largeur partagent une session du navigateur ; le refus de la mesure d'audience, que l'un d'eux enregistre dans un cookie, est effacé avant chaque état, faute de quoi le pied de tous les suivants le montrerait.

Pour comparer ce que le navigateur reçoit aux sources du dépôt, [`CssInventory`](../../../src/Bdtheque.ValidationPath/CssInventory.cs) nomme chaque règle de la même façon des deux côtés : par son fichier source, par les règles conditionnelles qui l'englobent (`@media`, `@container`) et par son sélecteur. Dans le texte reçu, il retire l'empreinte que portent les noms des ressources statiques, retrouve le composant de chaque règle du bundle des styles isolés grâce au commentaire que la compilation place devant ses règles, et retire les attributs de portée que cette compilation ajoute aux sélecteurs. Une règle dont le sélecteur se répète dans le même fichier et sous les mêmes conditions reçoit son rang.

[`Selection`](../../../src/Bdtheque.ValidationPath/Selection.cs) choisit ensuite le parcours. Un contrat est montré par un état quand une règle partagée qui le lit, dans une déclaration autre que celle d'une propriété personnalisée, s'applique dans cet état. Le choix retient d'abord les écrans de l'identité d'un thème, marqués dans les états, puis, tant qu'un contrat reste à montrer, l'état qui en montre le plus ; pour chaque thème, il choisit de même, parmi les états, ceux qui montrent les règles de sa feuille que les étapes communes ne montrent pas dans ce thème. Les étapes sont rangées dans l'ordre des états, l'identité en tête et la collection vide à la fin, puisqu'elle demande de relancer l'environnement sans ses données. Chaque état laissé de côté est rattaché à l'étape qui montre le plus de ce qu'il montre. Les règles du mouvement réduit et de l'impression ne sont pas à couvrir, et ce qu'aucun état simple ne produit (connexion perdue, conflit d'enregistrement, édition tirée au hasard à la une) est écarté dans `Path/states.json` avec sa raison. Le résultat, écrit dans [`Path/theme-path.json`](../../../src/Bdtheque.ValidationGuide/Path/theme-path.json), donne pour chaque étape le nombre de contrats ou de règles du thème qu'elle montre en premier, les fichiers des règles qui les montrent et les interactions qu'elle demande ; le script affiche ce qu'aucun état ne montre.

Le schéma suivant, tracé à la main d'après le code, répond à la question : de quoi le parcours est-il calculé, et par quelles étapes ?

```mermaid
flowchart LR
    states["Path/states.json<br/>états candidats"]
    landmarks["Volume landmarks<br/>repères des fiches"]
    measure["Mesure dans Chromium<br/>règles appliquées par état,<br/>thème et largeur"]
    sources["Feuilles du dépôt<br/>contrats lus et règles<br/>de chaque thème"]
    select["Choix du parcours<br/>identité, puis plus de<br/>contrats nouveaux ;<br/>étapes de chaque thème"]
    path["Path/theme-path.json"]

    states --> measure
    landmarks --> measure
    measure --> select
    sources --> select
    select --> path
```

Les tests de [`Bdtheque.ValidationPath.Tests`](../../../tests/Bdtheque.ValidationPath.Tests/) gardent ce fichier à jour. Ils comparent l'empreinte des règles, des contrats qu'elles lisent et des états dont le parcours a été calculé à celle des sources : un sélecteur, une règle conditionnelle, un contrat lu, une règle de la feuille d'un thème ou un état ajouté, changé ou retiré les fait échouer jusqu'à ce que le parcours soit calculé de nouveau, alors qu'une autre déclaration changée ne change pas cette empreinte. Ils vérifient aussi que chaque page du frontend est ouverte par un état ou écartée avec sa raison, que le parcours ne laisse aucun contrat ni aucune règle d'un thème sans étape, que ce qui est écarté existe encore, et que les règles du bundle compilé se nomment comme dans leurs sources. Un test de `Bdtheque.ValidationData.Tests` vérifie enfin que le chargement des données enregistre chaque repère qu'un état nomme.

### Le guide

Le guide est une petite application ASP.NET Core, construite par [`docker/validation-guide/Dockerfile`](../../../docker/validation-guide/Dockerfile), dont les pages sont rendues par le serveur dans [`GuidePages`](../../../src/Bdtheque.ValidationGuide/GuidePages.cs). Il compile tels quels les fichiers du catalogue des thèmes du frontend, si bien que chaque thème proposé a son guide sans rien d'autre à écrire ; référencer le projet du frontend tout entier lui apporterait ses réglages et ses ressources statiques. Le guide d'un thème enchaîne les étapes communes, celles du thème, puis celles d'une collection vide. Ce qu'un thème a en propre et que la mesure ne voit pas s'ajoute dans un fichier facultatif, `Themes/<clé>.json`, qui peut donner son nom, des notes sur les étapes et des étapes supplémentaires.

La page d'accueil explique le parcours, donne les identifiants de l'administration et liste les thèmes, chacun avec son nombre d'étapes ; un thème mène droit à sa première étape, l'adresse d'un thème seule y redirigeant. Chaque étape dit ce qu'elle fait découvrir, ce qu'elle couvre aussi et, au besoin, ce qu'il faut faire sur l'écran. Ses deux boutons ouvrent l'écran réel dans une fenêtre à part, de la taille d'un grand écran ou d'un smartphone : le frontend refuse d'être affiché dans un cadre, et le guide ne lève pas cette protection. Ces boutons mènent à une adresse du guide qui redirige vers celle du frontend, après avoir remplacé les repères par les identifiants lus dans le volume. À côté de chaque bouton, l'étape dit si l'écran a été ouvert à cette largeur sur le commit en validation. En tête de chaque étape et du récapitulatif, une barre présente toutes les étapes du parcours, chacune un lien numéroté vers elle, que le script marque vue, vue à une seule largeur, avec une remarque ou avec une remarque d'une version précédente, avec le compte des étapes vues et des remarques. Sous le champ de la remarque, un bouton l'efface, quand l'étape en porte une, et y replace le curseur. Quand l'environnement tourne sans les données, l'étape donne à la place la commande qui les charge, et l'étape d'une collection vide donne celle qui s'en passe ; chaque commande que donne le guide a un bouton qui la copie.

Le script [`guide.js`](../../../src/Bdtheque.ValidationGuide/wwwroot/guide.js) garde les remarques dans le stockage local du navigateur, une série par thème, chacune avec le commit sur lequel elle a été faite, et compose le récapitulatif à copier : les remarques étape par étape, ou la validation explicite du thème lorsque toutes les étapes ont été vues sans remarque. Une étape est vue quand son écran a été ouvert aux deux largeurs, sur le commit en validation : le script retient chaque ouverture par ses boutons, et non le chargement de la page de l'étape, et l'écrit à côté du bouton. Il copie aussi une commande ou le récapitulatif dans le presse-papiers ; si le navigateur le refuse à la page, il sélectionne le texte, à copier au clavier. Après une correction, `Start-Validation.ps1` transmet au guide les fichiers changés depuis le commit que la même Pull Request lançait auparavant ; il garde ce commit dans le fichier `bdtheque-validation.commit`, à côté du verrou, et le reprend quand le même commit est relancé avec ou sans les données. Une étape dont un fichier qu'elle montre en premier a changé, ou dont le thème a changé de feuille ou de script, est alors marquée à revoir. Le guide reçoit aussi ce commit : les ouvertures faites sur lui restent acquises pour les étapes qui ne sont pas à revoir, et celles à revoir sont à rouvrir.
