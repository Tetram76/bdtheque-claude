---
type: Gouvernance
title: 'Livres blancs du projet'
description: 'Livres blancs du projet, version complète et digest, en Markdown et en PDF, dans un dossier dédié hors du /.speckit/ : objet, cible, forme, méthode d''analyse factuelle, mise à jour à la demande de l''utilisateur uniquement, historique des versions, PDF modifié avec son texte ; à lire pour rédiger ou modifier l''un d''eux.'
applies_to:
  - 'docs/livre-blanc/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T22:42:22Z }
---

# Livres blancs du projet

Le projet a deux livres blancs (demande de l'utilisateur), consacrés à son second objectif, l'évaluation de l'agent ([Objectifs du projet](../gouvernance/objectifs-du-projet.md)). Ils présentent l'efficacité de l'IA : ce qui lui est délégué et ce qui ne l'est pas, comment elle est optimisée et comment elle est contrôlée.

- **La version complète** porte toute l'analyse.
- **Le digest** en est tiré : il n'affirme rien qu'elle n'établisse.

Les règles ci-dessous valent pour les deux documents, sauf mention contraire. L'emplacement hors du `/.speckit/`, dans un dossier dédié, les deux formats, la cible, la forme, l'analyse factuelle, la mise à jour, l'historique des versions et le PDF modifié avec son texte sont des exigences de l'utilisateur.

## Emplacement et formats

- **Dossier dédié**, `/docs/livre-blanc/`, qui contient les deux documents et leurs visuels. Les livres blancs ne font pas partie du `/.speckit/` : ils n'énoncent aucune règle du projet.
- **Deux formats** : chacun des deux documents est présenté en Markdown et en PDF.
- **Le PDF suit son texte** : un commit de `main` qui modifie le Markdown d'un livre blanc, ou l'un de ses visuels, porte aussi la modification équivalente de son PDF. L'agent s'en charge sans rien demander à l'utilisateur, et le CI le vérifie ([PDF des livres blancs](../../choix-implementation/outillage/pdf-des-livres-blancs.md)).

## Cible

- **Version complète** : en priorité les équipes techniques.
- **Digest** : les autres publics, qui intéressent aussi le projet. Il n'y a pas un document pour chacun d'eux.

## Forme

- **Un vrai livre blanc**, ni un simple constat ni une fiction.
- **Écrit pour son lecteur** : il s'adresse à lui, et reste compréhensible par quelqu'un d'extérieur au projet.
- **Des visuels plutôt qu'un long discours.**
- **Un PDF mis en page comme une publication** (exigence de l'utilisateur), et non comme l'impression d'une page web : couverture, sommaire paginé, titre courant et numéros de page.
- **Rien d'étranger à son objet** : pas de règles de conduite de l'agent, ni de sujets sans rapport réunis.

## Méthode : une analyse factuelle

C'est le point sur lequel l'utilisateur insiste le plus : un livre blanc est une analyse **factuelle** de ce qui a été réalisé et obtenu.

- **Aucune interprétation présentée comme un fait** : le texte dit ce que les données établissent, et rien de plus.
- **Pas de mesure, pas de conclusion** : quand rien ne mesure l'effet d'un changement (une règle, un outil, un réglage), le livre blanc écrit que cet effet n'est pas connu. Il n'affirme ni que le changement a été utile, ni qu'il a été sans effet.
- **Aucun écart présenté comme une évolution s'il peut venir du hasard.**
- **Des chiffres datés et sourcés** : la version complète indique à quelle date les chiffres ont été relevés, et d'où vient chacun d'eux (GitHub, SonarQube Cloud, bilans de session…).

## Mise à jour

Un livre blanc n'est mis à jour qu'à la demande de l'utilisateur, jamais à l'initiative de l'agent.

**Historique des versions**, au début de chaque document : pour chaque version, sa date et le résumé des modifications qu'elle apporte. Une mise à jour y ajoute la sienne, la plus récente en premier.
