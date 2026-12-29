---
type: Choix d'implémentation
title: 'Thème de la visite'
description: 'Thème de la requête porté par la racine de la page, visite délimitée par un cookie de session, thème tiré par le serveur ; à lire pour le tirage du thème, le cookie de visite ou la visite de la mesure d''audience.'
applies_to:
  - 'src/Bdtheque.Frontend/Theming/IThemeSelector.cs'
  - 'src/Bdtheque.Frontend/Theming/VisitTheme.cs'
  - 'src/Bdtheque.Frontend/Components/App.razor'
  - 'tests/Bdtheque.EndToEnd.Tests/ThemeTests.cs'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T09:28:26Z }
---

# Thème de la visite

- **Thème de la requête porté par un attribut de la racine de la page**, que fixe un sélecteur : le thème de la visite dans l'application, un thème choisi dans l'environnement de validation et dans les tests.
- **Visite délimitée par un cookie de session**, que le navigateur partage entre ses onglets et oublie avec sa session ; c'est la délimitation unique de la visite, que reprend la mesure d'audience ([Relevé par le frontend](../mesure-audience/releve-par-le-frontend.md)). Il n'identifie personne et aucun script ne le lit. Une session qui ne finit jamais (navigateur qui la restaure, smartphone resté ouvert) ne garde pas sa visite au-delà de **13 mois**, durée maximale d'un traceur ([Mesure d'audience de l'interface web](../../fonctionnel/mesure-audience.md)).
  - **Alternative écartée (cookie persistant)** : il survivrait à la fermeture du navigateur ; une visite ne serait plus une session de navigation.
  - **Alternative écartée (`sessionStorage`)** : propre à chaque onglet, il ferait d'un nouvel onglet une nouvelle visite, et le serveur, qui rend la page, ne le lit pas.
- **Thème tiré par le serveur**, uniformément, au début d'une visite ([Design et charte graphique](../../fonctionnel/design-et-charte-graphique.md)), puis de nouveau à la première page d'une nouvelle date du navigateur ([Internationalisation](transverse/internationalisation.md)) ou si le thème n'est plus proposé. La première page connaît déjà la date du navigateur, que l'écran d'accueil de la première requête lui donne ([Internationalisation](transverse/internationalisation.md)) ; un navigateur qui ne donne pas son fuseau (cookie refusé, aucun script) a un thème tiré sans date, qui prend, sans nouveau tirage, la première date qu'il donnerait ensuite (scripts ou cookies autorisés en cours de visite) : le thème ne change pas en pleine journée. Le cookie est écrit avant le début de la réponse, comme le prévoit ASP.NET Core (*IHttpContextAccessor/HttpContext in ASP.NET Core Blazor apps*) ; une navigation améliorée reçoit l'attribut et la feuille de son thème, Blazor synchronisant les attributs de `<html>` (source de Blazor, `DomSync.ts`).
  - **Alternative écartée (tirage dans le navigateur)** : la page arriverait dans un thème, puis changerait d'apparence une fois le script exécuté.
