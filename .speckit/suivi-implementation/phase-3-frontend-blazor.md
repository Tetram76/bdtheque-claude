---
type: Plan d'implémentation
title: 'Phase 3 — Frontend Blazor'
description: 'Phase 3, frontend Blazor : ce que ses parties ont en commun (pages non implémentées, validation, thèmes), objet des parties suivantes (documentation utilisateur, reste éventuel) et leurs notes ; chaque partie découpée a son concept.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T09:19:58Z }
---

# Phase 3 — Frontend Blazor

Pages de consultation (public) et d'administration (authentifié), composants partagés, aide contextuelle. Le rendu repose sur un thème de base neutre, qui définit les contrats des thèmes ; aucune alternative des maquettes n'en sert de base ([Thème de base](../visuel/charte-graphique/theme-de-base.md)).

La phase est réalisée en quatre parties, ou cinq si nécessaire, découpées l'une après l'autre ; les parties 1 à 3 le sont à ce stade. La **première version livrable** de l'application vient à l'issue de la Phase 4 ([Phase 4 — Statistiques, devises et estimation de valeur](phase-4-statistiques-devises-et-estimation-de-valeur.md)).

- **Pages non implémentées** : tant qu'une page n'est pas implémentée, tout lien qui y mène affiche une page « Pas encore implémenté » (#238). Le chantier qui réalise une page remplace par le vrai lien tous les liens qui y mènent.
- **Validation fonctionnelle** : les chantiers qui réalisent ce que l'utilisateur voit et utilise sont validés par lui avant fusion ([Validation fonctionnelle](../gestion-projet/revue-tickets/validation-fonctionnelle.md)), avec l'environnement de validation (#214), réalisé avant le premier d'entre eux ; la session de chaque chantier établit s'il y est soumis, d'après ce que réalise sa Pull Request.
- **Thèmes** : la partie 1 réalise le thème de base et trois thèmes. « La planche encrée » et « La gazette » sont retenus pour s'opposer sur presque tout (blocs encadrés et ouverts, une couleur par bloc et une seule surface, bords dessinés et filets, titre en bulle et mention au-dessus du titre, désordre ponctuel et sobriété), pour que les contrats du thème de base couvrent ces extrêmes. « La couverture du jour » l'est pour ses couleurs, tirées chaque jour de la couverture de l'édition à la une, que les contrats accueillent sans les connaître d'avance ; il est réalisé avant les écrans qui restent, écrits ainsi sur des contrats qui le couvrent déjà. La partie 3 réalise les cinq autres alternatives des maquettes (décision de l'utilisateur). Un thème ajouté après des écrans déjà réalisés, dans la partie 1 comme dans une partie ultérieure, est décliné sur chacun d'eux.

## Parties découpées

- [Partie 1 — Éléments de base](phase-3-partie-1-elements-de-base.md) (`v0.1.0`)
- [Partie 2 — Consultation](phase-3-partie-2-consultation.md) (`v0.2.0`)
- [Partie 3 — Recherche avancée et thèmes restants](phase-3-partie-3-recherche-avancee-et-themes-restants.md) (`v0.3.0`)

## Parties suivantes

L'objet de chaque partie est fixé (décision de l'utilisateur) ; son contenu détaillé et sa version sont établis à son découpage, qui intègre les notes ci-dessous qui la concernent.

- **Partie 4 — Documentation utilisateur** :
  - rédaction des pages nécessaires ;
  - liens vers elles dans l'application (aide contextuelle, [Structure de l'application](../fonctionnel/structure-de-l-application.md)) ;
  - harnais « documentation utilisateur », hebdomadaire ;
  - règle du `.speckit/` : tout ajout ou toute modification d'une fonction visible dans l'application entraîne la création ou la modification de la documentation utilisateur correspondante.
- **Partie 5 — Le reste, si nécessaire** : ce qui manquerait encore à la première version livrable, à inventorier, dont déjà la recherche d'une édition par son ISBN dans les sources externes, qui crée ou complète les fiches à partir d'elles ([Contenu](../visuel/administration/contenu.md), « Saisir à partir d'un ISBN » ; [Structure de l'application](../fonctionnel/structure-de-l-application.md)) (décision de l'utilisateur).

- **Note — style des contrôles** : dans chaque thème, le texte indicatif (*placeholder*) des champs garde un contraste d'au moins 4,5:1, et l'indicateur de focus clavier contraste à la fois avec le contrôle et avec la surface qui l'entoure, y compris sur un bouton à fond coloré. Les maquettes de l'administration (`visuel/maquettes/administration/`) ne respectent pas ces deux points (texte indicatif atténué par une opacité, contour de focus dans la couleur du texte du contrôle). Le style des contrôles relève des contrats du thème de base (#194, réalisé par #256), que tout thème ajouté respecte.
- **Note — paramétrage de l'application** : le modèle de domaine et l'API du paramétrage sont réalisés par la partie 1 (#193), dont la page d'accueil de l'administration présente les valeurs ; l'écran qui le modifie est réalisé par la partie 2 (#610).
- **Note — mesure d'audience de l'interface web** : la partie 1 réalise le relevé, les visites, l'information des visiteurs et leur opposition (#197), et chaque écran ajoute ses fonctions à la liste des fonctions suivies ; l'écran de l'administration qui présente les indicateurs est réalisé par la partie 2 (#611).
