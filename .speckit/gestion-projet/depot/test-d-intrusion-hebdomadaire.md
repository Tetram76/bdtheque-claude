---
type: Gouvernance
title: 'Test d''intrusion hebdomadaire'
description: 'Test d''intrusion hebdomadaire de l''application de main (ZAP) : surface exposée, sans et avec connexion, attaques actives, fonctions atteintes d''après la mesure d''audience, rien de bloquant, ticket de suivi des failles, faille corrigée ou faux positif écarté, traitement borné à une Pull Request par semaine ; à lire quand le traitement est dû ou pour modifier le contrôle.'
applies_to:
  - '.github/workflows/pentest-audit.yml'
  - '.github/pentest/**'
  - '.github/scripts/Get-PentestFindings.ps1'
  - '.github/scripts/Get-PentestCoverage.ps1'
  - '.github/scripts/Update-PentestAudit.ps1'
  - '.github/scripts/GitHub.psm1'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-07T18:10:00Z }
---

# Test d'intrusion hebdomadaire

L'application est exposée sur Internet derrière le reverse proxy du NAS ([Hébergement](../../contraintes-techniques/architecture-deploiement/hebergement.md)), et l'administration donne l'écriture sur toutes les données. Le test d'intrusion hebdomadaire éprouve sa sécurité par des attaques, comme le ferait un attaquant venu d'Internet.

## Ce qui est éprouvé

- **L'application, et non le NAS qui l'héberge** (décision de l'utilisateur) : le contrôle attaque l'application de `main`, lancée pour lui seul, avec des données et un compte administrateur fictifs ; rien n'est attaqué sur le NAS ni sur un déploiement réel.
- **Ce qu'Internet voit** (décision de l'utilisateur) : le conteneur `frontend`, seul exposé ([Architecture des tiers](../../contraintes-techniques/architecture-deploiement/architecture-des-tiers.md)).
- **Sans et avec connexion** (décision de l'utilisateur) : la consultation publique et la page de connexion, sans être connecté ; l'administration, connecté comme administrateur.
- **Attaques actives** (choix le plus sûr, [Qualité du code](../gouvernance/qualite-du-code.md), secure by design ; l'utilisateur s'en remettant à l'agent) : injections, script intersite, contournement de l'authentification, falsification de requêtes, et non une seule observation passive des réponses. Elles peuvent modifier ou supprimer les données de l'instance, qui est jetable.
- **Comme en production** : l'application tourne en environnement `Production`, sans les ajouts de l'environnement de validation, avec ses valeurs fictives et ses données ([Environnement de validation fonctionnelle](../../choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md)), et le second facteur qu'exige un déploiement exposé sur Internet ([Authentification](../../contraintes-techniques/architecture-deploiement/authentification.md)) : la connexion est attaquée telle qu'Internet la voit. Le secret de ce second facteur, fictif comme le reste, est propre au test (`.github/pentest/pentest.env`) : l'environnement de validation, lui, reste sans second facteur.
- **L'administration d'abord, connecté** : les attaques de la page de connexion déclenchent sa limitation des échecs, commune à toute l'application ; menées en dernier, sans connexion, elles ne gênent pas celles de l'administration. Une connexion qui échoue fait échouer le contrôle, au lieu de laisser croire à une administration sans faille.
- **Ce que l'attaque a atteint, d'après la mesure d'audience** (décision de l'utilisateur) : l'application attaquée relève chaque écran et chaque action qu'utilise l'attaque, comme ceux de tout utilisateur ([Mesure d'audience de l'interface web](../../fonctionnel/mesure-audience.md)). Ses indicateurs, connecté et sans connexion, confrontés aux fonctions qu'elle suit, disent fonction par fonction ce que l'attaque a atteint et ce qu'elle n'a jamais atteint : une fonction atteinte a été utilisée, pas forcément attaquée en profondeur ; une fonction jamais atteinte n'a pas été attaquée du tout. Une mesure qui n'a rien relevé fait échouer le contrôle, faute de savoir ce que l'attaque a atteint, sans l'empêcher de tenir le ticket de suivi.

## Traitement de ce qui est relevé

Décisions de l'utilisateur, sur le modèle du [Contrôle qualité hebdomadaire](controle-qualite-hebdomadaire.md) :

- **Ticket de suivi** : il liste chaque faille de risque élevé, moyen ou faible, par sa règle et la page où elle se produit ; les relevés informatifs, observations et non failles, n'y figurent pas. Une entrée (`<risque> <règle> <alerte>: <page>`) reste la même d'une semaine à l'autre : la page omet sa requête, que remplit l'attaque, et écrit `{id}` pour l'identifiant d'une fiche, que chaque exécution crée à nouveau.
- **À corriger ou non pertinente**, comme pour tout harnais : une faille réelle se corrige dans l'application, à sa cause ; un faux positif est écarté dans la configuration du test (filtre d'alerte de `.github/pentest/zap.yaml`, qui le marque faux positif), avec sa raison en commentaire, pour que le contrôle suivant ne le relève plus. Le rapport complet garde le faux positif, marqué comme tel.
- **Ordre et volume** : les risques élevés en tête, au même titre qu'une vulnérabilité connue ([Mises à jour des dépendances](mises-a-jour-des-dependances.md)), puis les moyens, puis les faibles ; un traitement par semaine au plus, en une seule Pull Request, ce qu'elle ne couvre pas attendant le traitement suivant.
- **Risque faible, aussi au passage** : une Pull Request en cours qui touche la page d'une faille de risque faible peut la corriger, si la correction y entre ; ce n'est ni une obligation ni un check.
- **Notification** : le job de notification du contrôle échoue, et GitHub le notifie à l'utilisateur, quand il trouve une faille absente de la liste, une seule fois par faille ([Intégration continue (CI)](integration-continue-ci.md), notification d'un harnais).
- **Dû à la reprise du travail** (décision de l'utilisateur) : quand le ticket de suivi liste au moins une faille et que sa description ne porte pas la ligne `Dernière prise en compte` ; deuxième harnais lu, juste après le relevé des versions, les deux harnais de la sécurité passant en tête ([Harnais à la reprise du travail](../gouvernance/harnais-a-la-reprise-du-travail.md)). Dans un lot, son traitement a sa propre session, son traitement pouvant modifier le dépôt ([Chantiers en parallèle](../gouvernance/chantiers-en-parallele.md#harnais)).
- **Report** : seulement pour une faille que la Pull Request du traitement ne peut vraiment pas corriger (décision de l'utilisateur, dépendance), par un ticket étiqueté `pentest-audit` dès sa création ([Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais), tickets ouverts par un harnais).

## Rien ne bloque

- Le contrôle (`.github/workflows/pentest-audit.yml`) n'est **pas un check requis**, et ne s'exécute pas sur une Pull Request : chaque semaine, et à la demande. Son job de notification n'échoue qu'une fois pour une faille nouvelle, absente de la liste précédente ; son job d'attaque, que sur un problème technique, quand l'attaque n'a pas pu se faire (application qui ne démarre pas, connexion refusée, rapport sans le site). La première exécution pose la référence, sans rien de nouveau.
- **Aucun outil n'écrit dans le dépôt ni n'ouvre de Pull Request** ([Budget IA](../gouvernance/budget-ia.md)) : le contrôle ne tient qu'un ticket ; une correction est une Pull Request de l'agent.

## Ticket de suivi

Le contrôle tient ses entrées dans le ticket de suivi du harnais intrusion (étiquettes `pentest-audit` et `harness`, type `Task`, [Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais)), dont il réécrit la description à chaque exécution, ouvert tant que la liste n'est pas vide, par le même script que le contrôle documentaire (`Update-HarnessIssue`, [Contrôle documentaire hebdomadaire](../gouvernance/controle-documentaire-hebdomadaire.md#ticket-de-suivi), appels retentés sauf la création). Seule une exécution sur `main` tient le ticket : une exécution lancée sur une autre branche, pour essayer une modification du contrôle, ne laisse ses relevés que dans son résumé et son artefact. Le rapport complet de ZAP (JSON, lu par le contrôle, et HTML, lu par l'agent) et la couverture des fonctions sont l'artefact de l'exécution, gardé 30 jours : le ticket ne porte que les entrées, le résumé de l'exécution les comptes et les fonctions jamais atteintes.

## Outillage

- **ZAP** (*Zed Attack Proxy*, projet de l'OWASP puis de Checkmarx, licence Apache 2.0) : scanner d'application web libre et gratuit, piloté par un plan déclaratif (*Automation Framework*, `.github/pentest/zap.yaml`) et exécuté dans son image officielle (`ghcr.io/zaproxy/zaproxy`), épinglée et suivie par le relevé des versions ([Mises à jour des dépendances](mises-a-jour-des-dependances.md)). Il explore le site (robot classique et robot dans un navigateur sans interface, qui exécute le JavaScript), observe chaque réponse, puis l'attaque (injections, script intersite, inclusion de fichiers, falsification de requêtes, en-têtes de sécurité…), en suivant le jeton anti-falsification de chaque formulaire. Il se connecte comme l'administrateur dans ce même navigateur, par les champs de la page de connexion, code du second facteur compris, qu'il calcule du secret.
  - **Image lue sur GHCR** : aucun téléchargement de Docker Hub de plus pour elle ([Intégration continue (CI)](integration-continue-ci.md), quotas).
  - **Alternative écartée (scans empaquetés de ZAP, `zap-baseline.py`, `zap-full-scan.py`)** : un seul contexte, sans connexion par navigateur ni ordre entre les attaques.
  - **Alternative écartée (Burp Suite, Nuclei)** : le scanner de Burp Suite n'est que dans son édition payante ; Nuclei rejoue des signatures de vulnérabilités connues de produits, sans explorer ni attaquer les formulaires d'une application propre.
- **Lancé par le CI**, dans un projet Compose à part (`bdtheque-pentest`) : le fichier de production, l'environnement de validation et `.github/pentest/compose.yaml`, qui ajoute ZAP sur le seul réseau de `frontend` ([Réseaux des conteneurs](../../choix-implementation/deploiement/reseaux-des-conteneurs.md)). Aucun port n'est utile : ZAP joint `frontend` par ce réseau.
- **Durées bornées** : chaque exploration et chaque attaque a sa durée maximale dans le plan, pour que le contrôle tienne dans le délai de son job.
- **Limite connue** : les pages interactives de Blazor échangent par un circuit SignalR, que ZAP n'attaque pas ; il en attaque le rendu initial, ses paramètres d'adresse, les formulaires statiques (connexion, déconnexion) et les autres points d'entrée HTTP (médias). Ce que le circuit reçoit reste protégé par la validation du domaine et de l'API, que leurs tests couvrent. Les actions du circuit (ex. l'enregistrement d'une fiche de saisie) figurent ainsi parmi les fonctions jamais atteintes.
- **Couverture lue dans l'API** : les indicateurs de la mesure, lus par le CI dans l'API de l'application attaquée avec sa clé interne fictive, avant son arrêt ; les fonctions suivies, dans leur seule liste, celle du `frontend` (`src/Bdtheque.Frontend/Audience/AudienceFunction.cs`), l'API ne connaissant que les fonctions utilisées ([Relevé par le frontend](../../choix-implementation/mesure-audience/releve-par-le-frontend.md)).
  - **Alternative écartée (page des indicateurs de l'administration)** : la lire exigerait une seconde connexion, second facteur compris, pour une page faite pour être lue par une personne.
