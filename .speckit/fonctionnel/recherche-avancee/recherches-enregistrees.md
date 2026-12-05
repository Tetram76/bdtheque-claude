---
type: Règle métier
title: 'Recherches enregistrées'
description: 'Enregistrement avec description, forme la plus performante enregistrée, rejeu avec variables, aucune intention désignée, modèle de nouvelle recherche, gestion.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-05T15:47:04Z }
---

# Recherches enregistrées

- **Enregistrement** : l'administrateur peut enregistrer une recherche sous un **nom**, pour la rejouer ultérieurement, et la décrire au besoin par une **description**, facultative (décision de l'utilisateur).
- **Enregistrement sous la forme la plus performante** (exigence de l'utilisateur) : à l'enregistrement, des critères qui se disent aussi sous une autre forme, de même sens et plus performante sur le papier, sont enregistrés sous cette forme. C'est elle que présente la recherche quand on la rouvre pour la modifier, et non celle qui a été construite : la recherche est optimisée une fois pour toutes, au moment où elle est enregistrée, sans que ce qu'elle retient change jamais (ex. « Éditions : nombre égal à 0, qui remplissent : année d'édition antérieure à 1990 » s'enregistre « aucune des conditions suivantes : Éditions qui remplissent : année d'édition antérieure à 1990 »). La réécriture ne produit que des formes que l'écran de la recherche admet : elle ne contourne pas la règle d'une seule façon de dire une même chose, qui refuse à la recherche un nombre de fiches liées qui revient à « au moins une » ([Recherche avancée](../../visuel/recherche-avancee/recherche-avancee.md)).
- **Rejeu en consultation** : les recherches enregistrées sont proposées dans la consultation, dans un menu ou une liste ; les rejouer ne demande que les valeurs de leurs variables.
- **Variables** : à l'enregistrement, une ou plusieurs constantes des critères peuvent être remplacées par des **variables**. La valeur d'une variable est demandée lorsqu'on rejoue la recherche en consultation ; sa **valeur par défaut**, fixée par l'administrateur, est d'abord la constante qu'elle remplace.
- **Aucune intention d'acquisition désignée** : une intention d'acquisition n'est que l'intention d'acquérir une autre entité (un album ou une édition) ; une recherche enregistrée ne peut donc désigner aucune intention d'acquisition précise, ni par un critère ni par la valeur par défaut d'une variable. Elle peut en revanche rechercher les intentions d'acquisition, ou suivre le lien qui y mène (ex. « albums visés par une intention d'acquisition »). Une recherche ponctuelle, non enregistrée, peut désigner une intention d'acquisition.
- **Point de départ d'une nouvelle recherche** : en consultation, les critères d'une recherche enregistrée peuvent pré-charger le formulaire de construction de la recherche, comme modèle d'une nouvelle recherche. Aucun lien n'est conservé entre la recherche d'origine et la recherche complétée.
- **Gestion** : une page de l'administration gère les recherches enregistrées : suppression, renommage, modification des critères et des valeurs par défaut des variables.
