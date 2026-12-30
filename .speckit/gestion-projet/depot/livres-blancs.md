---
type: Gouvernance
title: 'Livres blancs du projet'
description: 'Ce qu''est un livre blanc, quel que soit son sujet (principe, forme, analyse factuelle, dossier hors du /.speckit/, Markdown et PDF, mise à jour à la demande de l''utilisateur uniquement), puis ce qui est propre aux deux du projet, version complète et digest (sujet, cible, contrôles présentés) ; à lire pour rédiger ou modifier l''un d''eux.'
applies_to:
  - 'docs/livre-blanc/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T18:49:49Z }
---

# Livres blancs du projet

Ce concept dit d'abord ce qu'est un livre blanc, quel que soit son sujet, puis ce qui est propre à ceux du projet. Sauf la règle qui veut que le digest n'affirme rien que la version complète n'établisse, ses règles sont des exigences de l'utilisateur.

## Tout livre blanc

### Principe et forme

- **Un vrai livre blanc**, ni un simple constat ni une fiction : son principe est de présenter la solution au problème abordé, et non une partie de la solution.
  - **Élément laissé de côté, signalé avec sa raison** : ce que le livre blanc ne présente pas de la solution est signalé, avec sa raison, au moins dans le livre blanc lui-même.
- **Écrit pour son lecteur** : il s'adresse à lui, et reste compréhensible par quelqu'un d'extérieur au projet.
- **Des visuels plutôt qu'un long discours.**
- **Rien d'étranger à son objet** : pas de sujets sans rapport réunis.

### Méthode : une analyse factuelle

C'est le point sur lequel l'utilisateur insiste le plus : un livre blanc est une analyse **factuelle**.

- **Aucune interprétation présentée comme un fait** : le texte dit ce que les données établissent, et rien de plus.
- **Pas de mesure, pas de conclusion** : quand rien ne mesure l'effet d'un changement (une règle, un outil, un réglage), le livre blanc écrit que cet effet n'est pas connu. Il n'affirme ni que le changement a été utile, ni qu'il a été sans effet.
- **Aucun écart présenté comme une évolution s'il peut venir du hasard.**
- **Des chiffres datés et sourcés.**

### Emplacement et formats

- **Hors du `/.speckit/`**, dans un dossier dédié, qui contient le document et ses visuels : un livre blanc n'énonce aucune règle du projet.
- **Deux formats** : Markdown et PDF.
- **Un PDF mis en page comme une publication**, et non comme l'impression d'une page web : couverture, sommaire paginé, titre courant et numéros de page.
- **Le PDF suit son texte** : un commit de `main` qui modifie le Markdown d'un livre blanc, ou l'un de ses visuels, porte aussi la modification équivalente de son PDF. L'agent s'en charge sans rien demander à l'utilisateur, et le CI le vérifie ([PDF des livres blancs](../../choix-implementation/outillage/pdf-des-livres-blancs.md)).

### Mise à jour

- **À la demande de l'utilisateur** uniquement, jamais à l'initiative de l'agent.
- **Historique des versions**, au début du document : pour chaque version, sa date et le résumé des modifications qu'elle apporte. Une mise à jour y ajoute la sienne, la plus récente en premier.

## Les deux livres blancs du projet

### Sujet

Ils sont consacrés au second objectif du projet, l'évaluation de l'agent ([Objectifs du projet](../gouvernance/objectifs-du-projet.md)), et analysent ce qui a été réalisé et obtenu. Ils présentent l'efficacité de l'IA : ce qui lui est délégué et ce qui ne l'est pas, comment elle est optimisée et comment elle est contrôlée. Les règles de conduite de l'agent sont étrangères à leur objet.

### Deux versions, dans `/docs/livre-blanc/`

- **La version complète**, en priorité pour les équipes techniques, porte toute l'analyse. Elle indique à quelle date les chiffres ont été relevés, et d'où vient chacun d'eux (GitHub, SonarQube Cloud, bilans de session…).
- **Le digest**, pour les autres publics, qui intéressent aussi le projet, en est tiré : il n'affirme rien qu'elle n'établisse. Il n'y a pas un document pour chacun de ces publics.

### Contrôles présentés

Ils présentent les contrôles qui permettent de vérifier le travail des agents et la qualité du travail produit, sans en réduire la portée : un contrôle peut porter sur autre chose que le produit ou le travail de l'agent (ex. la sécurité, qui couvre aussi l'outillage du projet).

- **Version complète** : la liste détaillée des contrôles, avec leur nature, leurs effets, leurs déclencheurs, leur périodicité et leur caractère déterministe ou non.
- **Digest** : au moins l'énumération des contrôles en place, chacun avec une description courte.
