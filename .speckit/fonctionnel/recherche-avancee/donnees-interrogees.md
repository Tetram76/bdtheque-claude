---
type: Règle métier
title: 'Données interrogées'
description: 'Données interrogeables (publiques, de gestion, déduites), possession d''un album ou d''une édition par ses états nommés, données techniques exclues.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-04T23:55:00Z }
---

# Données interrogées

- Toute donnée du modèle métier peut servir de critère, qu'elle soit **publique** (ex. titre, année de parution, genre), **de gestion** (ex. intention d'acquisition, date de création, date de dernière modification) ou **déduite** (ex. clé de tri, initiale, appartenance à la collection, genres et univers auxquels un album est rattaché, avec ceux de sa série).
- L'**appartenance à la collection** d'un album s'interroge par ses trois états nommés, Possédé, Intention et Catalogué, et celle d'une édition par ses deux états, Possédé et Intention ([États d'un album](../regles-metier/appartenance-a-la-collection.md#états-dun-album)).
- Les données techniques, sans signification pour l'utilisateur, en sont exclues : données d'optimisation, s'il en existe, et référence du fichier d'un visuel d'édition ([Visuel d'édition](../../modele-metier/visuel-d-edition.md)).
- La recherche ne propose pas, dans un premier temps, de **regroupement** défini par l'utilisateur (somme, moyenne, minimum, maximum) ; les données déduites que l'application calcule elle-même (ex. initiale) restent interrogeables. Le **nombre d'entités liées**, celles qui remplissent des critères comprises, s'interroge sur le lien qui y mène, jamais par une donnée de l'entité qui ferait doublon (le nombre d'éditions d'un album s'interroge sur son lien « Éditions ») ([Liens entre entités](liens-entre-entites.md)) (décision de l'utilisateur, #750).
- Les règles de rattachement s'appliquent aux critères comme au reste de la consultation : un critère sur un univers couvre ses sous-univers (cf. [Hiérarchie des univers](../regles-metier/hierarchie-des-univers.md)).
