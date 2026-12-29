---
type: Choix d'implémentation
title: 'Tests de bout en bout'
description: 'Tests de bout en bout par Playwright : application complète, attentes permises, heure et fuseau fixes, mouvement réduit, thème imposé et exécution dans chaque thème, pages propres aux tests ; à lire pour tout test dans un navigateur.'
applies_to:
  - 'tests/Bdtheque.EndToEnd.Tests/**/*.cs'
  - 'tests/Bdtheque.EndToEnd.Tests/*.csproj'
  - 'tests/Bdtheque.Testing/TestClock.cs'
  - 'src/Bdtheque.Frontend/Navigation/PageAssemblies.cs'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T10:05:43Z }
---

# Tests de bout en bout

- **Tests de bout en bout par Playwright pour .NET** (Apache 2.0), qui pilote Chromium sur l'**application complète** : `frontend` sur un vrai port (un navigateur ne joint pas un serveur en mémoire), en environnement `Production`, appelant `api` sur sa base. Ils vérifient ce que seul un navigateur exerce, dont chaque comportement des scripts du frontend.
  - **Alternative écartée (Selenium)** : attentes à écrire à la main, cause usuelle de tests instables.
  - **Alternative écartée (application en conteneurs `docker compose`)** : une construction des images à chaque exécution, et des tests qui ne pourraient plus régler l'horloge ni les données de l'application.
  - **Seul le navigateur sans interface** est installé (prescription de la documentation de Playwright), par les tests eux-mêmes s'il manque.
  - **Alternative écartée (cache des navigateurs dans le CI)** : la documentation de Playwright le déconseille, sa restauration prenant autant que le téléchargement, et les bibliothèques système ne se mettent pas en cache.
- **Pilotage du navigateur selon sa documentation** ([Qualité du code](../../gestion-projet/gouvernance/qualite-du-code.md)) :
  - chaque test ferme les contextes qu'il ouvre : ouverts, ils accumuleraient connexions et circuits interactifs ;
  - une page est jugée prête sur **son propre état** (document complet, feuilles appliquées, polices disposées, dessin du thème achevé, puis deux images), jamais sur le silence du réseau, que la documentation déconseille, ni sur une attente fixe ; une feuille non chargée fait échouer le test, et un délai dépassé nomme les requêtes en échec et celles en cours ;
  - **seules les attentes que le pilote vérifie en un seul appel** sont permises (adresse atteinte, condition dans la page, navigation) : le client .NET vérifie un état puis s'abonne aux suivants, et perd celui qui arrive entre les deux ([`microsoft/playwright-dotnet` #3364](https://github.com/microsoft/playwright-dotnet/issues/3364), [#3399](https://github.com/microsoft/playwright-dotnet/issues/3399), constaté #298). Ses attentes en deux temps sont refusées par le compilateur (analyseur des API interdites), jusqu'à une version qui corrige le défaut.
    - **Alternative écartée (attente répétée par tranches courtes)** : elle retrouve l'état perdu, mais garde sous une relance une attente qui en perd.
    - **Alternative écartée (test du dépôt qui cherche ces noms dans les sources)** : il confondrait un appel avec sa mention dans un commentaire.
  - **Fiche de saisie interactive attendue sur sa propre marque** : rendue d'abord par le prérendu, une fiche ne répond à la frappe ni aux clics qu'une fois rendue par son circuit, ce que le cadre des fiches marque (`data-interactive`, d'après `RendererInfo.IsInteractive`) ; une interaction qui change la fiche est suivie de l'attente de son effet avant la suivante, le circuit la traitant après l'aller-retour.
    - **Alternative écartée (attendre le script du choix d'une fiche)** : il ne signale le circuit que pour une fiche qui cite d'autres fiches par leur nom, ce que ne fait pas la saisie d'un éditeur.
- **Tests indépendants du moment où ils s'exécutent** : une application de bout en bout vit à une heure fixe, la même pour `frontend` et `api`, qui avance d'une milliseconde à chaque lecture, jamais avec le temps réel ; son navigateur a un fuseau fixé (`Europe/Paris`), et non celui de la machine. Cette heure est en pleine nuit, quand la date du navigateur est déjà le lendemain de celle du temps universel : tout ce qui deviendrait la date du jour en temps universel s'y voit à chaque exécution (#340). Un test lit l'heure de l'application, jamais celle de la machine ; les scripts du frontend ne lisant aucune date, l'horloge du navigateur n'est pas fixée. Les données de validation, chargées dans leur test à une heure fixe, le sont de même.
  - **Alternative écartée (heure du système, comme en production)** : le rendu d'une capture et le résultat d'un test changeaient selon l'heure de l'exécution (échecs chaque soir entre 23 h et minuit en temps universel, #318, #327, #340).
  - **Alternative écartée (horloge figée)** : des écritures successives auraient la même date, leur ordre retombant sur des identifiants que `Guid.CreateVersion7` n'ordonne qu'à la milliseconde du temps réel.
  - **Alternative écartée (heure fixe qui suit ensuite le temps réel)** : un test plus long que prévu, ou interrompu au débogueur, franchirait minuit et changerait de date.
- **Navigateur des tests en mouvement réduit**, sauf test qui demande le mouvement : l'écran d'accueil de la première requête de chaque contexte laisse ainsi place à la page aussitôt, au lieu d'attendre la fin de son animation ([Internationalisation](../socle/transverse/internationalisation.md)), ce qui retiendrait chaque test un peu plus d'une seconde ; un test propre à l'écran vérifie cette attente, en mouvement.
- **Thème imposé par chaque test de bout en bout, exécuté dans chaque thème proposé** ([Qualité du code](../../gestion-projet/gouvernance/qualite-du-code.md)) : le thème est un paramètre du test, dont les lignes viennent du catalogue des thèmes, si bien qu'un thème ajouté ou retiré est couvert sans retoucher les tests ; chaque contexte du navigateur est ouvert dans le thème de son test, qu'impose aux requêtes un sélecteur de l'hôte des tests, absent de l'application. Le compilateur refuse toute autre ouverture d'un contexte (analyseur des API interdites), sauf aux tests du tirage lui-même, seuls laissés au thème tiré. Un test de ce qu'un thème a en propre (son script, ses couleurs du jour, ses polices) s'exécute dans ce seul thème, qu'il impose ; un comportement qui diffère d'un thème à l'autre (ex. une page de « La couverture du jour » rendue de nouveau quand le navigateur a changé de fuseau) est attendu selon le thème du test.
  - **Alternative écartée (boucle sur les thèmes dans le test)** : le premier thème en échec masque les suivants, et un test qui les parcourt tous ne se répartit pas entre les jobs du CI.
  - **Alternative écartée (classe de tests paramétrée par le thème)** : xunit 2 n'en connaît pas ; il faudrait un découvreur de tests sur mesure pour un résultat que le paramètre donne.
  - **Alternative écartée (thème fixe par défaut)** : un seul thème couvert, les autres jamais exercés.
- **Composants partagés testés sur des pages propres aux tests**, avant qu'un écran les emploie, et fixés dans chaque thème par les captures ([Captures de référence](captures-de-reference.md)) ; l'application ne route ces pages que dans les tests.
- **Un écran qui dépend de toute la collection** (ex. l'accueil) a sa propre application de test par état présenté : la base partagée reçoit les données des autres tests, qui changeraient son rendu selon l'ordre d'exécution.
