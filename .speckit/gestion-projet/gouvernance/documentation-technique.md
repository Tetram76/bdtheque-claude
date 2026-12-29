---
type: Gouvernance
title: 'Documentation technique'
description: 'Documentation technique de docs/tech, descriptive et subordonnée au .speckit : trois périmètres, consultation, mise à jour dans la Pull Request du code, contrôles ; s''applique à tout chantier qui touche le code, la configuration ou l''outillage.'
tags: [socle]
applies_to:
  - 'docs/tech/**'
  - 'scripts/Build-TechnicalDocumentation.ps1'
  - 'scripts/Get-TechnicalDocumentationImpact.ps1'
  - 'scripts/Update-TechnicalReferences.ps1'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T10:08:28Z }
---

# Documentation technique

Le projet tient, à côté de sa spécification, une **documentation technique** : la description de l'application telle qu'elle est réellement implémentée, pour que tout agent (ou développeur) comprenne un sous-système, réponde à une question générale ou situe un changement **avant** de lire le code, sans charger plus que ce qu'exige son sujet. Ses outils et sa forme sont des choix de l'agent ([Documentation technique : mise en œuvre](../../choix-implementation/documentation-technique.md)) ; la façon de la lire, de la construire et de la vérifier est décrite par la documentation elle-même (`docs/tech/documentation/consulter-et-maintenir.md`).

## Trois périmètres, distincts

- **`.speckit/`, normatif** : exigences, contraintes, gouvernance, modèle métier, choix d'implémentation et leurs raisons ([Gouvernance documentaire](gouvernance-documentaire.md)). Il prime sur la documentation technique comme sur tout le reste.
- **`docs/tech/`, descriptif** : comment l'application est structurée et fonctionne (responsabilités, échanges, frontières, flux, mécanismes, invariants non évidents, exploitation, tests), avec ses points d'entrée dans le code. Elle n'autorise jamais un écart au `.speckit/` et ne recopie pas ses exigences ni ses raisons : elle y renvoie.
- **Documentation utilisateur et aide intégrée à l'application**, réservées à la partie 4 de la Phase 3 ([Phase 3 — Frontend Blazor](../../suivi-implementation/phase-3-frontend-blazor.md#parties-suivantes)) : rien de la documentation technique n'en tient lieu, ne leur impose une forme, un outil ou un emplacement, ni n'en crée de page anticipée. Le contenu de l'aide contextuelle reste un livrable de l'agent ([Périmètre de l'agent](perimetre-de-l-agent.md)).

## Consultation

Subordonnée à la lecture du `.speckit/` qu'impose `AGENTS.md`, qu'elle ne raccourcit ni ne remplace :

- **Seulement si le sujet le justifie** (implémentation, analyse technique, chantier qui touche le code) : aucun « socle » technique, aucune lecture de tout `docs/tech/`, de toutes ses cartes, ni de son contenu chargé par un fichier d'instructions, une règle, un skill ou une session.
- **Guidée** : la carte racine (`docs/tech/index.md`), puis la carte du domaine, puis les seules pages utiles ; une recherche textuelle ciblée si les cartes ne suffisent pas.
- **Selon l'intention** : question générale, la documentation suffit si elle répond, la réponse disant qu'elle vient d'elle ; question précise ou certitude exigée sur l'état effectif, la documentation oriente vers le code, les tests, la configuration ou une vérification, proportionnés ; modification du code, elle situe les responsabilités et les points d'entrée, puis le code et les tests nécessaires sont lus en entier avant d'écrire.
- **Une orientation, pas une preuve** : ce qu'une page dit d'une méthode ou d'un workflow se vérifie dans le code, ou par une exécution, dès qu'une réponse ou une modification exige cette précision.
- **Site publié, celui de `main`** : la documentation de `main` se consulte aussi en ligne, sans rien lancer sur son poste, sous la forme de son site (navigation, recherche, diagrammes rendus), publié à chaque fusion sur `main` et qui porte le commit documenté (décision de l'utilisateur). Il n'est qu'une autre vue des mêmes pages : agents et développeurs lisent toujours les fichiers de `docs/tech/`, à la version de leur copie de travail, qui fait foi pour leur chantier.

## Maintenance, à chaque chantier

La documentation change dans la **même Pull Request** que ce qu'elle décrit :

1. **Avant d'implémenter** : les pages du sujet sont trouvées par les cartes, et lues ; elles ne dispensent pas de lire le code. Un hook du dépôt refuse la modification d'un fichier tant que les pages dont `code` le couvre ne sont pas lues ([Lecture imposée avant une modification](../../choix-implementation/outillage/lecture-imposee.md)).
2. **Pendant** : un changement de conception met à jour `choix-implementation/` selon sa gouvernance, sans confondre la raison d'un choix et la description de son exécution.
3. **Avant le push** : l'impact documentaire de **chaque** changement (sources, tests, configuration, déploiement, schémas, API, outillage) est évalué ; les pages et diagrammes concernés sont mis à jour, selon [Rédaction de la documentation technique](redaction-de-la-documentation-technique.md) (ce qu'elle affirme, profondeur, rédaction, diagrammes), les références générées régénérées, ou bien un commit de la Pull Request dit, par un *trailer* Git `Documentation-technique:`, pourquoi les pages concernées n'ont pas à changer. Une Pull Request n'est pas tenue de modifier `docs/tech/` : elle l'est de montrer que l'impact a été évalué.
4. **Avant la livraison** : les contrôles documentaires passent, et texte, diagrammes et liens décrivent l'état livré.
5. **Refactoring** : renvois, motifs de fichiers et diagrammes suivent le code ; l'obsolète est retiré, les cartes mises à jour.

Une couverture encore partielle est dite telle, avec l'inventaire de ce qui reste à documenter et les tickets qui le portent ; une page vide ou de pure forme n'est jamais présentée comme une documentation. Un ticket de pure documentation technique ne porte que sur un sujet implémenté : la documentation d'un sujet à venir est l'affaire de la Pull Request qui le réalise, et non d'un ticket ouvert d'avance (exigence de l'utilisateur).

## Contrôles et leurs limites

- **Déterministes, bloquants** dans le CI : structure des cartes et des pages, liens, fichiers et symboles cités, renvois au `.speckit/` ; impact d'un changement (page concernée modifiée, ou *trailer* présent) ; références générées identiques à leurs sources ; construction du site et rendu des diagrammes sans erreur ni illisibilité détectable. Ils ne demandent à une Pull Request documentaire ni les tests de l'application, ni ses images.
- **Sémantiques, obligations de travail et de revue** : que le texte et les diagrammes décrivent fidèlement le code, que l'impact a été réellement évalué, qu'une raison donnée est juste. Aucun contrôle automatique, ni revue par un agent, ne le garantit ; aucun n'est présenté comme le faisant.
