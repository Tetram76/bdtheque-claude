---
type: Règle métier
title: 'Explication en clair'
description: 'Explication en clair de ce que retiennent les critères d''une recherche : conditions en phrases, groupe « aucune » dit par le contraire exact de ses conditions, donnée absente, comparaison négative, précision d''une date, conditions variables.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-08T18:30:00Z }
---

# Explication en clair

Dès que des groupes « toutes », « au moins une » et « aucune » s'imbriquent, les critères d'une recherche se lisent mal ; une recherche enregistrée ne les montre pas, mais sa description, facultative, que rien ne garantit fidèle à ses critères ([Recherches enregistrées](recherches-enregistrees.md)). L'**explication en clair** dit ce que retiennent les critères, sans avoir à reconstituer soi-même l'imbrication des groupes (décisions de l'utilisateur, #763). Elle est présentée partout où une recherche se lit : sur l'écran de la recherche avancée, sur le rejeu d'une recherche enregistrée et dans le panneau de son enregistrement ([Recherche avancée](../../visuel/recherche-avancee/recherche-avancee.md), [Rejeu d'une recherche enregistrée](../../visuel/recherche-avancee/rejeu-d-une-recherche-enregistree.md)), et suit les critères à chaque changement, sans attendre leur recherche.

- **En phrases, dans l'ordre des critères** : « Cette recherche retient les [albums] : », puis une condition par ligne, dans l'ordre de l'écran, chacune en phrase (« dont le titre contient « pirate » »), les conditions d'un groupe en retrait sous la phrase qui le présente (« et qui remplissent au moins l'une de ces conditions : »).
- **Exacte** : elle dit exactement ce que la recherche retient, selon [Comparaisons](comparaisons.md), [Combinaison des critères](combinaison-des-criteres.md) et [Liens entre entités](liens-entre-entites.md) ; c'est ce qu'elle ajoute à la lecture des critères :
  - **aucun groupe « aucune »** : chacune de ses conditions est dite par son **contraire exact**, et le groupe devient « toutes » (ou « au moins une », sous un contraire : le contraire de « toutes » est « au moins une » des contraires) ; ainsi « aucune des conditions : date de première publication en mars 2020 ; série non renseignée ; plus de 2 éditions » se dit « dont la date de première publication n'est pas mars 2020, ou n'est pas renseignée ; qui ont une série ; qui ont au plus 2 éditions » ;
  - **donnée absente** : une comparaison négative sur une donnée qui peut ne pas être renseignée dit qu'elle doit l'être (« dont l'appréciation est renseignée et n'est pas Moyen ») ; le contraire d'une condition dit qu'elle peut ne pas l'être (« dont l'état n'est pas Excellent, ou n'est pas renseigné ») ;
  - **précision d'une date** : ce que remplit une date connue moins précisément que la comparaison n'est jamais dit, le lecteur le voyant (« antérieure à mars 2020 », « est mars 2020 », sans plus) : l'explication n'est pas un roman (décision de l'utilisateur, revue de #790) ;
  - **comparaison à une autre donnée** : elle dit que les deux doivent être renseignées (« postérieure à l'année de la date de première publication de son album, les deux étant renseignées »).
- **Lisible** : les fiches désignées sont nommées (« dont la série est Les Veilleurs d'Ombrelune ou Capitaine Brume ») ; les nombres de fiches liées s'écrivent en mots (« qui ont au moins 3 visuels dont le type est Planche », « au moins une édition qui… ») ; le respect des majuscules et des accents n'est mentionné que lorsqu'un critère le demande, la comparaison sans en tenir compte étant celle par défaut.
- **Condition variable** : sa valeur s'y dit « valeur demandée au rejeu » ; sur le rejeu d'une recherche enregistrée lancé, avec les valeurs données.
