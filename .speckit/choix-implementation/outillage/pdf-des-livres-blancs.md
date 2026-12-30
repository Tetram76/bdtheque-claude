---
type: Choix d'implémentation
title: 'PDF des livres blancs'
description: 'Production du PDF de chaque livre blanc depuis son Markdown par DocFX, et contrôle du CI qui refuse un texte modifié sans son PDF : empreintes, Node.js de Playwright, liens, typographie ; à lire pour modifier le script ou le test.'
applies_to:
  - 'scripts/Build-WhitePapers.ps1'
  - 'scripts/white-papers/**'
  - 'tests/Bdtheque.Infrastructure.Tests/WhitePaperPdfTests.cs'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T19:46:47Z }
---

# PDF des livres blancs

Mise en œuvre de la règle selon laquelle le PDF suit son texte ([Livres blancs du projet](../../gestion-projet/depot/livres-blancs.md#emplacement-et-formats)).

- **PDF produits par `/scripts/Build-WhitePapers.ps1`**, à lancer après toute modification d'un livre blanc ou d'un visuel, et commités avec elle. Le script travaille sur une copie : le Markdown n'est jamais modifié.
- **DocFX**, déjà l'outil de la [documentation technique](../documentation-technique.md) : sa commande `pdf` rend le texte, les visuels et les diagrammes Mermaid, avec le style de diagrammes du projet.
  - **Alternative écartée (Pandoc)** : un outil de plus à installer et à surveiller, avec un moteur de PDF, et sans rendu de Mermaid.
  - **Alternative écartée (PDF imprimé à la main depuis un navigateur)** : rien ne garantirait deux fois la même mise en page.
- **Node.js de Playwright** : DocFX en a besoin pour piloter son navigateur, et le projet ne l'installe pas. À défaut de Node.js sur le poste, le script lui désigne, par la variable que DocFX prévoit, celui qu'apporte le package Playwright des tests.
- **Adaptations au papier** : les liens relatifs mènent à GitHub, les parties repliées sont ouvertes, un montant en dollars n'est pas pris pour une formule, un nombre reste sur la ligne de son unité, les apostrophes sont typographiques, et les puces d'une cellule de tableau deviennent une vraie liste. Dans le Markdown, ces puces sont écrites en texte (`•`), séparées par `<br/>` : des lecteurs de Markdown ignorent les balises de liste HTML et colleraient les points les uns aux autres.
- **Mise en page d'une publication** (exigence de l'utilisateur), propre au PDF : couverture, sommaire paginé, titre courant et numéros de page. La feuille de style et l'illustration de la couverture sont dans `/scripts/white-papers/`. La couverture et la page du sommaire reprennent les premières lignes du Markdown (titre, sous-titre, cible, auteur, historique des versions) : le script échoue si elles n'ont plus cette forme.
  - **Deux productions successives** : le navigateur ne sait pas imprimer le numéro de la page où mène un lien. Le script relève donc la page de chaque titre dans un premier PDF, avec la bibliothèque de lecture que DocFX embarque, puis inscrit ces numéros dans le second et vérifie qu'ils sont justes.
  - **Alternative écartée (sommaire de DocFX, `pdfTocPage`)** : il liste les pages du site, donc le seul document, et non ses parties.
- **Contrôle dans les tests du dépôt** (`WhitePaperPdfTests`, catégorie `Repository`), exécutés à chaque Pull Request : deux productions du même texte ne donnent pas un fichier identique à l'octet près ; le script inscrit donc dans `/docs/livre-blanc/pdf-fingerprints.json` l'empreinte du texte et de ses visuels, et celle du PDF. Le test échoue si l'une ou l'autre ne correspond plus.
  - **Alternative écartée (PDF produits par le CI à la fusion)** : le commit de `main` qui modifie le texte ne porterait pas son PDF.
  - **Alternative écartée (contrôle des seuls fichiers modifiés par la Pull Request)** : un PDF produit avant la dernière correction du texte passerait.
