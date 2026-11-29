---
type: Choix d'implémentation
title: 'Documentation technique : mise en œuvre'
description: 'Markdown sous docs/tech en cartes et pages, diagrammes Mermaid et leur style commun, site DocFX publié sur GitHub Pages, contrôles (structure, impact par trailer Git, références générées, rendu dans Chromium), job du CI, service de l''environnement de validation ; à lire pour modifier l''outillage de la documentation technique.'
applies_to:
  - 'docs/tech/docfx.json'
  - 'docs/tech/template/**'
  - 'scripts/Build-TechnicalDocumentation.ps1'
  - 'scripts/Get-TechnicalDocumentationImpact.ps1'
  - 'scripts/Update-TechnicalReferences.ps1'
  - 'docker/validation-docs/**'
  - '.github/workflows/technical-documentation.yml'
  - 'tests/Bdtheque.Documentation.Tests/**'
  - 'tests/Bdtheque.Api.Tests/OpenApiContractTests.cs'
  - 'tests/Bdtheque.Infrastructure.Tests/DatabaseSchemaReference*.cs'
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T16:00:00Z }
---

# Documentation technique : mise en œuvre

Mise en œuvre de [Documentation technique](../gestion-projet/gouvernance/documentation-technique.md).

## Forme

- **Markdown sous `docs/tech/`**, lu tel quel par les agents et sur GitHub, organisé comme le `.speckit/` : une **carte** (`index.md`) par dossier, qui liste ses pages avec leur description, et des **pages** courtes, chacune avec un en-tête (titre, description, motifs des fichiers qu'elle décrit). Une forme déjà familière à tout agent du projet, que les mêmes tests savent vérifier, et qui ne fait charger que ce que le sujet exige. `docs/` laisse la place, à côté, à une documentation utilisateur dont rien n'est fixé.
  - **Alternative écartée (documentation technique dans le `.speckit/`)** : elle y mêlerait la description de l'exécution aux exigences et aux raisons, que [Choix d'Implémentation](perimetre.md) réserve.
  - **Alternative écartée (pages sans carte, découvertes par recherche)** : chaque question chargerait les pages pour savoir lesquelles lire.
  - **Alternative écartée (index de recherche sémantique, base vectorielle)** : un service de plus, sans besoin démontré, pour un corpus que ses cartes parcourent.
- **Correspondance fichier → pages** par les motifs de l'en-tête et par les liens vers le code de chaque page, sans annuaire à tenir à côté : un fichier modifié désigne les pages qui le décrivent.

## Diagrammes

- **Mermaid**, seul (MIT, maintenu) : GitHub le rend dans le Markdown, DocFX l'embarque dans son site, et un agent l'écrit et le relit comme du texte.
  - **Alternative écartée (Structurizr DSL, modèle C4)** : un modèle riche, mais ni GitHub ni DocFX ne le rendent ; il exigerait Java ou un conteneur pour produire des images à versionner.
  - **Alternative écartée (PlantUML)** : rendu par Java et Graphviz, ou par un serveur ; GitHub ne le rend pas.
  - **Alternative écartée (D2)** : non rendu par GitHub, un binaire de plus à épingler.
  - **Alternative écartée (images SVG ou PNG versionnées)** : une seconde source à tenir alignée sur le texte, et un diff illisible.
- **Style commun des diagrammes, déclaré une fois dans le modèle du site** : le thème `base` de Mermaid, avec une palette sobre déclinée en clair et en sombre et la police du site, passé à Mermaid par l'option `mermaid` du `main.js` d'un modèle propre au projet, que DocFX applique par-dessus `modern` (documentation de DocFX, *Template*). DocFX relit cette option à chaque rendu, y compris au changement de thème du lecteur : la palette suit le mode clair ou sombre. Le thème par défaut de Mermaid, aux nœuds lavande et à la police Trebuchet, détonne sur le site et nuit à la lecture, celle des références générées en particulier.
  - **Alternative écartée (directive `%%{init: …}%%` ou `classDef` dans chaque diagramme)** : un style à répéter dans chaque diagramme et dans chaque générateur, que rien ne garderait identique, et une palette fixe qui ne suivrait pas le mode sombre.
  - **Alternative écartée (thèmes livrés par Mermaid, `neutral` ou `forest`)** : `neutral` ne se décline pas en sombre, et aucun ne reprend la police du site.

## Site

- **DocFX** (MIT, .NET Foundation, outil .NET local épinglé dans `dotnet-tools.json` comme les autres) : navigation, recherche et rendu de Mermaid embarqués dans son modèle `modern`, sans requête vers Internet ; un lien cassé est un avertissement, que la construction tient pour une erreur. Aucun nouvel environnement : le SDK .NET et PowerShell, déjà requis.
  - **Alternative écartée (Material for MkDocs)** : en maintenance depuis novembre 2025, ses correctifs mêmes arrêtés en novembre 2026, son équipe passée à un nouvel outil encore jeune (Zensical) ; et une chaîne Python à installer partout.
  - **Alternative écartée (Docusaurus, VitePress, Astro Starlight)** : une chaîne Node.js, absente du projet.
  - **Alternative écartée (Hugo)** : Mermaid n'y est pas embarqué, son script serait à fournir et à tenir à jour.
  - **Alternative écartée (docsify, rendu à la volée)** : sans version publiée depuis longtemps.
- **Outils locaux restaurés par le script de construction**, avant d'appeler DocFX : `dotnet tool run` ne restaure jamais un outil, et refuse de le lancer sur un poste où il ne l'a pas été. La commande documentée suffit ainsi sur un poste neuf ; la restauration est sans effet une fois faite.
  - **Alternative écartée (`dotnet tool exec`, exécution ponctuelle de .NET 10, qui suit la version du manifeste)** : il ne télécharge que DocFX, mais il est fait pour un outil que le dépôt ne déclare pas ; la restauration est la voie que la documentation de .NET donne pour les outils d'un manifeste, celle du CI et de l'image de validation, et les autres outils qu'elle restaure sont ceux de tout poste de développement du projet.
- **Navigation générée depuis les cartes**, à chaque construction, sur une copie : les cartes restent la seule table des matières écrite.
  - **Alternative écartée (`toc.yml` versionnés)** : une seconde table des matières à tenir alignée sur les cartes.
- **Liens qui sortent de `docs/tech/` menés au même fichier sur GitHub, au commit documenté**, inscrit au pied de chaque page : le site ne contient que la documentation, et aucun lien n'y mène à une autre version.
  - **Alternative écartée (sources et `.speckit/` copiés dans le site)** : un site plusieurs fois plus gros, pour des fichiers que GitHub présente déjà.

## Site publié

- **GitHub Pages, publié par un workflow GitHub Actions** (`.github/workflows/technical-documentation.yml`), à chaque push sur `main` et à la demande : un job construit le site par le script de construction, comme le CI et l'image de validation, l'autre le déploie dans l'environnement `github-pages`. GitHub Pages est gratuit pour un dépôt public, n'ajoute ni compte ni service, et le site, que DocFX produit en liens relatifs, se sert tel quel sous l'adresse du projet.
  - **Moindre privilège** : seul le job du déploiement reçoit les droits `pages: write` et `id-token: write` qu'exige le déploiement ; celui de la construction, qui exécute le code du dépôt, ne lit que son contenu. Le workflow ne s'exécute jamais sur une Pull Request.
  - **Une publication à la fois, jamais interrompue** : une publication en cours se termine, la plus récente attendant son tour, la plus ancienne en attente étant abandonnée.
  - **Alternative écartée (branche `gh-pages`, que Pages publie)** : une branche persistante de plus, que la [Stratégie de branches](../gestion-projet/depot/strategie-de-branches.md) exclut, et un commit du site généré à chaque fusion, qui alourdit le dépôt de fichiers que personne ne relit.
  - **Alternative écartée (construction par Pages, Jekyll depuis `docs/`)** : Jekyll ignore les cartes, la navigation, la recherche et le rendu de Mermaid de DocFX, et le site ne serait plus celui que construit et vérifie le script.
  - **Alternative écartée (publication par le job de la documentation du CI)** : le CI est le check requis des Pull Requests ; il devrait recevoir les droits de déploiement, et l'échec d'une publication ferait échouer celui de `main` pour une raison étrangère à la non-régression ([Intégration continue (CI)](../gestion-projet/depot/integration-continue-ci.md)).
  - **Alternative écartée (publication limitée aux push qui modifient la documentation, filtre `paths`)** : le commit inscrit au pied des pages, et les liens vers le code qu'il désigne, resteraient en arrière de `main` après chaque fusion de code, qui peut rendre une page fausse sans la modifier ; une publication coûte une minute d'exécuteur, sans quota de Docker Hub ni secret.
  - **Alternative écartée (action `configure-pages`)** : elle ne sert qu'à donner l'adresse du site aux générateurs qui en ont besoin, ce que DocFX, en liens relatifs, ignore ; et elle ne sait activer Pages qu'avec un jeton autre que celui du workflow. Une action de moins à épingler et à surveiller ([Mises à jour des dépendances](../gestion-projet/depot/mises-a-jour-des-dependances.md)).
  - **Alternative écartée (hébergement tiers : Read the Docs, Netlify…)** : un compte et un service extérieurs de plus, pour ce que GitHub fait gratuitement.
  - **Alternative écartée (un site par version ou par Pull Request)** : sans besoin ; la documentation d'une Pull Request se consulte dans son environnement de validation (ci-dessous).

## Contrôles

- **Structure, dans les tests du dépôt** (`Bdtheque.Infrastructure.Tests`, catégorie `Repository`), qui s'exécutent à chaque Pull Request : un fichier de code supprimé ou renommé par n'importe quel changement fait échouer le lien ou le motif qui le désigne.
- **Impact d'un changement par un *trailer* Git** : le CI liste les pages qui décrivent un fichier modifié par la Pull Request ; l'une d'elles inchangée, il exige qu'un commit de la Pull Request porte `Documentation-technique:` avec sa raison. La trace vit dans l'historique de la branche, avec le changement, et ne coûte aucune exécution de plus.
  - **Alternative écartée (toute Pull Request modifie `docs/tech/`)** : une contrainte artificielle, contournée par des modifications de pure forme.
  - **Alternative écartée (mention dans la description de la Pull Request)** : la modifier ne relance pas le CI, sauf à le déclencher à chaque modification de la description, chaque fois en entier ([Intégration continue (CI)](../gestion-projet/depot/integration-continue-ci.md), quotas).
- **Références générées** par un script, versionnées, et vérifiées par sa régénération comparée au dossier lui-même, fichiers non suivis compris. Générées aujourd'hui : les références entre projets, depuis les fichiers de projet, le contrat OpenAPI de l'API et le schéma de la base.
  - **Contrat OpenAPI produit par l'hôte de test de l'API et comparé par un test de l'API** : l'hôte, celui de tous les tests de l'API, demande le document à la génération native d'ASP.NET Core ([Documentation de l'API](socle/transverse/documentation-de-l-api.md)) sans requête HTTP, si bien que le contrat versionné est exactement celui que sert `/openapi/v1.json`, sans la liste `servers` qui reprend l'adresse de la requête. Ce démarrage applique les migrations ([Application du schéma au démarrage](deploiement/application-du-schema-au-demarrage.md)) et exige donc PostgreSQL : la comparaison vit dans le job des tests, qui l'exécute dès qu'une source change ; le fichier du contrat compte lui-même comme source ([Intégration continue (CI)](../gestion-projet/depot/integration-continue-ci.md)), pour qu'une modification à la main soit comparée aussi. Le script des références le régénère en exécutant ce test, Docker étant déjà requis pour les tests ([Outillage de développement](outillage.md)).
    - **Alternative écartée (génération à la construction, `Microsoft.Extensions.ApiDescription.Server`)** : elle lance le point d'entrée de l'application avec un serveur factice, si bien que toute sa logique de démarrage s'exécute (documentation ASP.NET Core, *Generate OpenAPI documents*, *Customizing run-time behavior during build-time document generation*) : migrations, contrôle du volume des visuels, provision du paramétrage. Il faudrait les conditionner au nom de l'assembly d'entrée, comme le propose cette documentation : du code de l'application écrit pour l'outil ([Qualité du code](../gestion-projet/gouvernance/qualite-du-code.md)), et un package de plus.
    - **Alternative écartée (comparaison dans le job de la documentation)** : il devrait compiler l'API et démarrer PostgreSQL à chaque Pull Request, ce que le job des tests fait déjà quand le contrat peut changer.
    - **Alternative écartée (document lu sur `/openapi/v1.json`)** : servi hors production seulement, et sa liste `servers` porte l'adresse de l'hôte de test, propre à chaque exécution.
  - **Schéma de la base lu dans le catalogue de PostgreSQL et comparé par un test de l'infrastructure**, sur une base clonée de la base modèle migrée que prépare déjà le serveur des tests ([Outillage de développement](outillage.md)) : ce que les migrations produisent sur le moteur de production est la seule source qui fasse autorité sur le schéma. Comme pour le contrat, la comparaison vit dans le job des tests, et la page compte comme source : une Pull Request qui ne modifie aucune source ne démarre aucune base, une autre aucune de plus que celle de ses tests ; le script des références la régénère par le même test. La page est une page Markdown de la documentation ; les relations y sont des `erDiagram` Mermaid, un par question, sur les seules tables dont il trace les clés et celles qu'elles référencent. Le générateur place chaque table : il déclare les tables d'un diagramme de gauche à droite, avant ses relations, ordre dont part Mermaid ; une table référencée est au-dessus de celle qui la référence, ou en dessous quand une table en référence trop pour qu'elles tiennent côte à côte. Il refuse une table qu'il ne place pas, une clé qu'aucun diagramme ou plusieurs tracent et un objet du schéma qu'il ne sait pas présenter, plutôt que de les omettre. Chaque diagramme porte en tête l'espacement de ses tables (`er.nodeSpacing`, `er.rankSpacing`), que Mermaid fixe par défaut à 140 pixels entre deux tables voisines : écrit dans le diagramme et non dans le modèle du site, il vaut aussi sur GitHub, qui rend la page sans ce modèle. C'est une mise en page, et non un style : rien n'y dépend du mode clair ou sombre. Rien de ce qui dépend du serveur n'y figure (version, base, propriétaire, version d'ICU des collations), et le générateur trie lui-même chaque liste, sans collation du serveur : la page ne change qu'avec le schéma.
    - **Alternative écartée (tbls)** : open source (MIT) et maintenu, avec des diagrammes Mermaid, mais il écrit un fichier par table, sans l'en-tête des pages de cette documentation ; sa sortie serait à retravailler par un script, et l'outil (binaire ou image) à épingler et à surveiller en plus ([Mises à jour des dépendances](../gestion-projet/depot/mises-a-jour-des-dependances.md)).
    - **Alternative écartée (`pg_dump --schema-only`)** : du SQL, sans schéma des relations, que PostgreSQL 18 marque d'une clé `\restrict` tirée au hasard à chaque exécution, sauf à la fixer par une option faite pour les tests.
    - **Alternative écartée (SchemaSpy)** : un site HTML à part, hors des cartes de cette documentation, et Java à installer.
    - **Alternative écartée (étape du job de la documentation, avec sa propre base, déclenchée par les fichiers du modèle et des migrations)** : une compilation et un téléchargement de l'image PostgreSQL de plus ([Intégration continue (CI)](../gestion-projet/depot/integration-continue-ci.md), quotas) pour une base que le job des tests a déjà, et un déclencheur à tenir aligné sur tout ce qui façonne le schéma (entités, configurations, générateur SQL des migrations, version de Npgsql, image du serveur), que le classement des sources couvre déjà.
    - **Alternative écartée (un seul schéma des relations)** : toutes les tables dans un schéma, que Mermaid réduirait à la largeur de la page jusqu'à le rendre illisible ([Rédaction de la documentation technique](../gestion-projet/gouvernance/redaction-de-la-documentation-technique.md#diagrammes), découpé quand il ne l'est plus).
    - **Alternative écartée (un schéma par partie du schéma : catalogue, genres et univers…)** : une partie réunit plusieurs questions et trop de clés ; Mermaid y croise les liens et superpose leurs libellés, et une table référencée par beaucoup d'autres, disposée de gauche à droite pour tenir dans la largeur de la page, les empile en une colonne de plus de deux mille pixels, leurs liens confondus à son bord (constaté, #540).
    - **Alternative écartée (disposition ELK de Mermaid)** : elle limite les croisements, mais n'est pas dans le Mermaid que DocFX embarque ; il faudrait servir à part son paquet (`@mermaid-js/layout-elk`), à épingler et à surveiller ([Mises à jour des dépendances](../gestion-projet/depot/mises-a-jour-des-dependances.md)).
- **Rendu dans Chromium** (`Bdtheque.Documentation.Tests`, Playwright, comme les tests de bout en bout) : le site construit, chaque page est ouverte sur un écran de bureau, chaque diagramme écrit doit être rendu sans erreur de Mermaid, sans être réduit sous 0,75 de sa taille (Mermaid rétrécit un diagramme trop large à la colonne de la page, son texte avec lui), et sans requête hors du poste. Une analyse de la seule syntaxe ne verrait pas cette réduction, cause constatée des diagrammes illisibles ; la disposition elle-même (croisements, libellés), que Mermaid calcule, reste inspectée sur le rendu par l'agent.
  - **Alternative écartée (détection géométrique des chevauchements)** : Mermaid place lui-même les formes sans les superposer ; un tel contrôle serait du code à tenir pour un défaut que l'outil ne produit pas.
- **Job du CI à part** (« Technical documentation »), toujours exécuté, ses étapes omises selon les fichiers modifiés : impact et références à chaque Pull Request ; construction et rendu quand la documentation ou son outillage change. Une Pull Request documentaire seule n'exécute ni les tests de l'application, ni ceux de bout en bout, ni la construction des images.

## Environnement de validation

- **Service `docs` du projet Compose de validation**, image construite sur le poste depuis le commit validé, comme `api` et `frontend` : le SDK construit le site, l'image d'exécution d'`api` (déjà sur le poste) le sert par DocFX, sur `127.0.0.1` seulement. La documentation consultée est donc celle du commit, et disparaît avec l'environnement.
  - **Alternative écartée (site servi par `api` en environnement `Validation`)** : l'image de production devrait embarquer la documentation, ou `api` servir des fichiers qui ne la concernent pas.
  - **Alternative écartée (serveur web dédié, ex. nginx)** : une image de plus à télécharger et à surveiller ([Mises à jour des dépendances](../gestion-projet/depot/mises-a-jour-des-dependances.md)).
- **Scalar conservé**, servi par `api` comme avant ([Documentation de l'API](socle/transverse/documentation-de-l-api.md)) : il explore le contrat réel du commit ; la documentation technique y renvoie, et n'en versionne que le fichier généré (ci-dessus, références générées), sans en offrir l'exploration.
  - **Alternative écartée (contrat OpenAPI rendu par DocFX)** : DocFX ne lit que Swagger 2.0, pas OpenAPI 3 ; et une seconde présentation du même contrat, non interactive, ne remplacerait pas l'essai d'un appel.
