---
type: Gouvernance
title: 'Livres blancs du projet'
description: 'Ce qu''est un livre blanc, quel que soit son sujet (principe, forme, analyse factuelle, dossier hors du /.speckit/, Markdown et PDF, mise à jour à la demande de l''utilisateur uniquement), puis ce qui est propre aux deux du projet, version complète et digest (sujet, cible, contrôles présentés) ; à lire pour rédiger ou modifier l''un d''eux.'
applies_to:
  - 'docs/livre-blanc/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T20:20:01Z }
---

# Livres blancs du projet

Ce concept dit d'abord ce qu'est un livre blanc, quel que soit son sujet, puis ce qui est propre à ceux du projet. Sauf la règle qui veut que le digest n'affirme rien que la version complète n'établisse, ses règles sont des exigences de l'utilisateur.

## Tout livre blanc

### Principe et forme

Un livre blanc présente la solution au problème qu'il aborde, et non une partie de la solution. Ce n'est ni un simple constat, ni une fiction.

- **Élément laissé de côté, signalé avec sa raison** : ce que le livre blanc ne présente pas de la solution est signalé, avec sa raison, au moins dans le livre blanc lui-même.
- **Cible** : la cible d'un livre blanc est le public auquel il est destiné (ex. des équipes techniques). Chaque livre blanc a la sienne, et il est écrit pour elle : il s'adresse à ces lecteurs, et leur reste compréhensible même s'ils ne connaissent pas le projet.
- **Des visuels plutôt qu'un long discours**, y compris dans les tableaux : le texte de leurs cellules est rendu facile à lire par des listes à puces ou d'autres repères visuels, et non laissé en phrases denses.
- **L'intention, pas les ratés** : un livre blanc présente ce qui est voulu, même si la pratique a des ratés (ex. un contrôle hebdomadaire manqué à cause d'une panne ou de vacances reste présenté comme hebdomadaire). Il ne dresse pas la liste des ratés et n'en exagère pas l'importance : seuls y ont leur place ceux qui se produisent pratiquement toujours, ou au moins à une fréquence significative.
- **Rien d'étranger à son objet** : il ne traite que du problème qu'il aborde et de sa solution, sans réunir des sujets qui n'ont pas de rapport entre eux.

### Méthode : une analyse factuelle

C'est le point sur lequel l'utilisateur insiste le plus : un livre blanc est une analyse **factuelle**.

- **Aucune interprétation présentée comme un fait** : le texte dit ce que les données établissent, et rien de plus.
- **Pas de mesure, pas de conclusion** : quand rien ne mesure l'effet d'un changement (une règle, un outil, un réglage), le livre blanc écrit que cet effet n'est pas connu. Il n'affirme ni que le changement a été utile, ni qu'il a été sans effet.
- **Aucun écart présenté comme une évolution s'il peut venir du hasard** : une différence entre deux mesures ne prouve pas à elle seule que quelque chose a changé.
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

- **La version complète** porte toute l'analyse. Sa cible est, en priorité, les équipes techniques. Elle indique à quelle date les chiffres ont été relevés, et d'où vient chacun d'eux (GitHub, SonarQube Cloud, bilans de session…).
- **Le digest** est la version courte, tirée de la version complète : il n'affirme rien qu'elle n'établisse. Sa cible est l'ensemble des autres publics, qui intéressent aussi le projet : ce seul document s'adresse à tous.

### Contrôles présentés

Ils couvrent tous les contrôles en place, quel que soit leur objet : le travail des agents, la qualité de ce qu'ils produisent, mais aussi tout le reste (ex. la sécurité, qui couvre aussi l'outillage du projet). Seule la version complète les liste ; le digest en présente le principe. Les contrôles y sont regroupés par sujet, selon un critère unique qui donne à chacun une seule place, en peu de tableaux ; la version complète donne en plus, dans une matrice, leur nombre par sujet et par moment du travail. Ils disent aussi que le projet privilégie les contrôles déterministes, et pourquoi : augmenter l'efficacité des contrôles et leur respect, et ne consommer aucun token pour leur exécution.

- **Contrôle ou règle de conduite** : un contrôle vérifie un travail ou une action, et ce qu'il trouve a une suite (refus, correction, signalement). Une règle de conduite dit seulement à l'agent comment travailler, sans que rien ne vérifie qu'il l'a suivie : elle n'est pas présentée.
- **Version complète** : la liste détaillée des contrôles, avec leur nature, leurs effets, leurs déclencheurs, leur périodicité et leur caractère déterministe ou non ; pour un contrôle déterministe, sa nature technique est indiquée (script, hook, Ruleset, etc.). La nature d'un contrôle lancé par un hook est ce hook, et non le script qu'il exécute ; le livre blanc dit s'il s'agit d'un hook de l'agent ou d'un hook Git. Cette liste est à la fin du document, en annexe : à sa place dans le texte restent l'explication, le graphique par sujet et les limites des contrôles, avec un lien vers elle, pour que le lecteur arrive aux résultats sans traverser les tableaux.
- **Digest** : ce qui peut mal tourner et la réponse du projet, dans un tableau court, le graphique par sujet et les limites des contrôles. Leur liste, trop technique pour sa cible, n'y est pas ; il le dit, et renvoie à celle de la version complète.
