---
type: Choix d'implémentation
title: 'Couleurs du jour'
description: 'Couleurs d''un thème peint par la couverture du jour : posées sur la racine de la page, dérivées par le frontend, albums mis en avant en volume, fixées dans les tests ; à lire pour « La couverture du jour », l''édition à la une ou un album en volume.'
applies_to:
  - 'src/Bdtheque.Frontend/Theming/DayColors.cs'
  - 'src/Bdtheque.Frontend/Theming/DayPalette.cs'
  - 'src/Bdtheque.Frontend/Theming/PageDayColors.cs'
  - 'src/Bdtheque.Frontend/wwwroot/themes/couverture.css'
  - 'src/Bdtheque.Frontend/Components/App.razor'
  - 'tests/Bdtheque.EndToEnd.Tests/Theming/CouvertureThemeTests.cs'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T09:28:26Z }
---

# Couleurs du jour

- **Couleurs d'un thème peint par la couverture du jour posées sur la racine de la page**, à chaque requête, en propriétés personnalisées (`--day-…`) que lit sa feuille ([La couverture du jour](../../visuel/dashboard/la-couverture-du-jour.md)) : connues seulement avec l'édition à la une, elles sont un contrat du thème de base sans valeur, que seul ce thème lit. Le frontend les lit au point d'accès des couleurs du jour ([Visuels : stockage et traitement](../domaine/visuels-stockage-et-traitement.md)) ; sans elles (collection vide, édition du jour sans couverture, date du navigateur pas encore connue, API qui ne répond pas), le thème garde ses propres couleurs : elles ne font jamais échouer une page. Une navigation améliorée les reçoit avec le thème, Blazor synchronisant les attributs de `<html>`.
  - **Lues avant le rendu de la page**, par la requête qui la rend, réexécutée comprise : la racine de la page ne les attend jamais. Blazor n'attend pas l'initialisation asynchrone d'une page réexécutée pour son code de statut (la page introuvable), qu'il envoie dès son premier rendu : la page arrivait sans elles, ses fonds et son en-tête transparents (constaté à la validation, #437). Les tests reçoivent de même leurs couleurs du jour de façon asynchrone, comme de l'API.
    - **Alternative écartée (couleurs lues par l'initialisation de la racine de la page)** : perdues par toute page réexécutée, ce que des couleurs reçues de façon synchrone dans les tests cachaient.
    - **Alternative écartée (page introuvable rendue par une route attrape-tout plutôt que réexécutée)** : l'écran d'accueil de la première requête, rendu à la place de la page, répondait alors 200 à une adresse qui ne mène à rien, et toute autre page réexécutée perdait encore ses couleurs.
  - **Alternative écartée (couleurs calculées dans le navigateur)** : la page arriverait dans d'autres couleurs, puis changerait, comme le tirage du thème écarté pour la même raison.
- **Toute couleur lue avec une autre dérivée par le frontend**, en notation hexadécimale, plutôt que mélangée par la feuille : fonds teintés de la dominante, liens et textes assombris jusqu'au contraste attendu, accent dont le texte est blanc ou presque noir (un accent de ton moyen étant assombri jusqu'à ce que le blanc l'atteigne, un accent pâle d'une couverture pâle ou grise jusqu'à ce qu'il se distingue de la teinte de la possession, [Composants et contrastes des thèmes](composants-et-contrastes-des-themes.md)), champ et reflet sur la couleur profonde. Le test des contrastes vérifie ainsi le thème sur des couvertures de toute sorte (pâle, de ton moyen, sombre, grise, couleur profonde trop claire), et non sur une seule palette.
  - **Alternative écartée (`color-mix()` dans la feuille)** : aucun test ne lirait les couleurs obtenues, et la lisibilité d'une couverture pâle ne serait vérifiée que par l'œil.
- **Album en volume, un seul dessin à plat tourné d'un bloc** ([Composants et contrastes des thèmes](composants-et-contrastes-des-themes.md), albums mis en avant) : le dos est dessiné dans le plan de la couverture, comme le lecteur le voit quand l'album est tourné, et la perspective s'applique à l'ensemble. Tourné de 22°, un album ne montre que son dos, une bande étroite le long de sa couverture, que le dessin à plat rend aussi, en trapèze : son bord arrière, plus éloigné, est plus court que le bord de la couverture, comme la perspective le montrait ; une bande de hauteur égale se lirait à plat. La tranche de ses pages est tournée vers l'arrière.
  - **Alternative écartée (contexte 3D, `transform-style: preserve-3d`, couverture et côtés tournés chacun dans l'espace)** : Firefox dessine les éléments d'un contexte 3D sans lisser leurs bords et les découpe selon leurs plans en morceaux dont les jointures clignotent quand l'album flotte (bugzilla.mozilla.org, bugs 1737904, 1399268 et 1698988 ; constaté par l'utilisateur sur l'édition à la une, le bord de la couverture en escalier et un trait vertical qui clignotait).
- **Couleurs du jour fixées dans les tests** par l'application qui porte ses propres données (accueil, administration, fiches) ; celle que partagent les autres tests garde les couleurs propres au thème, l'édition à la une de sa base dépendant de l'ordre des écritures de ces tests.
