# Choix d'Implémentation

* [Outil pour agents IA](agents-ia.md) - Outil pour agents IA (Phase 6) : MCP, conteneur mcp, outils, jetons d'accès et de session, relevé de l'utilisation, archivage et réarmement.
* [API](api/index.md) - Organisation de l'API, navigation par initiale et recherche simple.
* [Déploiement](deploiement/index.md) - Images de base des conteneurs, frontend derrière le reverse proxy du NAS, réseaux des conteneurs, plusieurs versions sur le NAS, publication des images Docker, version de PostgreSQL, application du schéma au démarrage, environnement de validation fonctionnelle et guide de validation d'un thème.
* [Règles du domaine](domaine/index.md) - Intention d'acquisition, valeur d'une édition, devises, journal des modifications, paramétrage de l'application, édition « À la une », validation de l'ISBN et visuels.
* [Erreurs, suppressions et fusions](ecritures/index.md) - Erreurs métier, fonctionnelles et techniques, suppression des entités, fusion de deux fiches et déplacement d'une édition.
* [Choix d'Implémentation](perimetre.md) - Ce que recense choix-implementation/ : choix de l'agent, leur raison et les alternatives écartées, rien de ce que le code montre ; remis en cause s'il le faut.
* [Organisation du code](organisation-du-code.md) - Projets de la solution et leur rôle, projets de tests ; à lire pour ajouter un projet ou placer du code.
* [Versions et bibliothèques](versions-et-bibliotheques.md) - .NET et EF Core 10 LTS, montée suivante vers .NET 12, Npgsql, ML.NET pour l'estimation.
* [Documentation technique : mise en œuvre](documentation-technique.md) - Markdown sous docs/tech en cartes et pages, diagrammes Mermaid et leur style commun, site DocFX publié sur GitHub Pages, contrôles (structure, impact par trailer Git, références générées, rendu dans Chromium), job du CI, service de l'environnement de validation ; à lire pour modifier l'outillage de la documentation technique.
* [Mesure d'audience](mesure-audience/index.md) - Mise en œuvre de la mesure d'audience de l'interface web : enregistrement des visites et des utilisations, compteurs mensuels, conservation et lecture des indicateurs, relevé par le frontend (visite, écrans et actions, appareil, information et opposition).
* [Outillage de développement](outillage/index.md) - Packages et compilation, tests (communs, de composant, de bout en bout, captures de référence), CI et contrôle qualité, scripts du cycle d'une Pull Request, un concept par sujet ; à lire pour tout test, build ou workflow.
* [Persistance](persistance/index.md) - Conventions EF Core, identifiants, cohérence entre tables, collation, migrations, concurrence d'accès, dates renseignées automatiquement et collections de navigation du domaine.
* [Recherche avancée](recherche-avancee/index.md) - Mise en œuvre de la recherche avancée et des recherches enregistrées.
* [Reprise des données](reprise-donnees/index.md) - Accès à la base existante (Firebird) et reprise des prix antérieurs à l'euro.
* [Socle applicatif](socle/index.md) - Frontend et thèmes (un concept par sujet, dont le chantier d'un thème) et services transverses (internationalisation, authentification, documentation de l'API, journalisation) ; à lire pour tout écran.
