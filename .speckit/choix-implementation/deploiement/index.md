# Déploiement

* [Images de base des conteneurs](images-de-base-des-conteneurs.md) - Images de base épinglées, aspnet chiseled-extra, utilisateur d'api réglable, sonde de santé, contenu publié, connexion à db.
* [Frontend derrière le reverse proxy du NAS](frontend-derriere-le-reverse-proxy-du-nas.md) - Une image pour le reverse proxy et l'accès interne en HTTP, adresse publique déclarée, cookies selon la requête.
* [Réseaux des conteneurs](reseaux-des-conteneurs.md) - Un réseau par conteneur appelé, nommé comme lui, rejoint par ses seuls appelants, dans tous les fichiers Compose ; à suivre pour tout réseau ajouté ou conteneur qui en rejoint un.
* [Plusieurs versions sur le NAS](plusieurs-versions-sur-le-nas.md) - Un projet Compose par version, aucun nom fixé, aucune donnée partagée entre versions.
* [Publication des images Docker](publication-des-images-docker.md) - Images publiées, tags, ghcr.io pour les versions, paquet de déploiement, nightly unique, paire cohérente, analyse des vulnérabilités, architecture, workflow de publication.
* [Version de PostgreSQL](version-de-postgresql.md) - postgres 19 alpine, épinglé, identique en production et dans les tests.
* [Application du schéma au démarrage](application-du-schema-au-demarrage.md) - Migrations appliquées au démarrage d'api.
* [Environnement de validation fonctionnelle](environnement-de-validation-fonctionnelle.md) - Version d'une PR lancée sur le poste en une commande : images construites localement, un seul environnement à la fois, lancement et arrêt jamais silencieux, thème choisi par l'adresse, données de validation fictives, édition à la une laissée au tirage, compte administrateur ; à lire pour demander une validation ou modifier l'environnement ou ses données.
* [Guide de validation d'un thème](guide-de-validation-d-un-theme.md) - Guide de validation d'un thème, sans rien à écrire pour un thème ajouté que son extension facultative ; service du guide, écrans ouverts, remarques et avancement, parcours calculé par la couverture des contrats des thèmes ; à lire pour un thème ajouté, un état du parcours ou le guide.
