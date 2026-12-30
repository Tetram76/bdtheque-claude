---
type: Référence visuelle
title: 'Rejeu d''une recherche enregistrée'
description: 'Menu des recherches enregistrées sous « Recherche avancée », écran du rejeu sans les critères, valeurs des conditions variables demandées avant tout lancement, « Utiliser comme modèle », smartphone ; à lire pour tout rejeu d''une recherche enregistrée dans la consultation.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T09:00:00Z }
---

# Rejeu d'une recherche enregistrée

Rejeu d'une recherche enregistrée dans la consultation ([Recherches enregistrées](../../fonctionnel/recherche-avancee/recherches-enregistrees.md)). Maquettes : [Maquettes](maquettes.md). Présentation validée par l'utilisateur (#753).

## Choix d'une recherche enregistrée

- L'entrée **« Recherche avancée »** du menu de la consultation reste un lien vers l'écran de la recherche avancée ([Recherche avancée](recherche-avancee.md)), où se définissent les critères.
- Une **flèche** (▼), bouton distinct, ouvre seule le menu des recherches enregistrées, sous l'entrée (décision de l'utilisateur). Elle est accolée au libellé, dans l'entrée elle-même : le lien et la flèche se lisent comme une seule entrée, la marque de l'entrée courante les couvrant tous deux (décision de l'utilisateur). Un mince filet vertical la sépare du libellé dans un thème qui encadre les entrées du menu ; dans un thème qui ne les encadre pas, il se lirait comme un séparateur entre le menu et la recherche simple, et la flèche suit le libellé sans filet, au plus près, sans espace de plus que celui de l'entrée (décision de l'utilisateur). Elle n'est présente que s'il existe au moins une recherche enregistrée.
- Le menu présente l'intitulé **« Recherches enregistrées »**, puis une entrée par recherche, dans l'ordre de leur nom : son nom, et l'entité recherchée à droite en texte atténué (« Albums », « Séries »). Choisir une entrée ouvre l'écran de son rejeu.
- Le menu n'a pas d'entrée « Nouvelle recherche » : le lien « Recherche avancée » y mène déjà, et une même chose ne se fait que d'une seule façon ([Convivialité et efficacité](../charte-graphique/convivialite-et-efficacite.md)).
- Le menu se ferme par la touche Échap, par un clic en dehors de lui ou par un nouveau clic sur la flèche.

## Écran du rejeu

Page à part, de haut en bas :

- **En-tête et menu** de la consultation, « Recherche avancée » étant l'entrée courante.
- **Fil d'Ariane** « Recherche avancée › [nom de la recherche] », dont le premier élément mène à l'écran de la recherche avancée.
- **Titre** : le nom de la recherche ; sa **description** dessous, quand elle en a une. À leur droite, **« Utiliser comme modèle »**, bouton secondaire, présenté de la même façon que la recherche ait des conditions variables ou non, et qu'elle ait été lancée ou non (décision de l'utilisateur) ; sur smartphone, sous la description.
- **Les critères ne sont pas montrés** (décision de l'utilisateur) : la recherche se présente par sa description, puis par un bloc **« En clair »**, l'explication en clair de ce que retiennent ses critères ([Explication en clair](../../fonctionnel/recherche-avancee/explication-en-clair.md)), une condition variable y étant dite « valeur demandée au rejeu », puis, la recherche lancée, avec les valeurs données (décision de l'utilisateur, #763).
- **Avec des conditions variables**, un bloc **« Valeurs de la recherche »** :
  - une ligne par condition variable, dans l'ordre des critères : sa phrase, c'est-à-dire la donnée et la comparaison, précédées du nom du lien pour une condition sur une fiche liée (« Éditions » puis « Éditeur est l'un de »), puis ses champs de valeur, tels que sur l'écran de la recherche avancée (la précision d'une date comprise) ;
  - les champs commencent vides, une condition variable n'ayant ni valeur enregistrée ni valeur par défaut ;
  - puis **« Rechercher »**, bouton principal.
  - **Les valeurs sont demandées avant tout lancement** : la recherche n'est jamais lancée sans elles. Une valeur manquante met son champ en erreur, et la recherche ne part pas : chaque champ vide prend le cadre d'erreur, sans aucun texte, et le premier reçoit le focus (décision de l'utilisateur, #859).
- **Sans condition variable**, la recherche est lancée à l'ouverture de l'écran : ses résultats suivent la description.
- **Bloc « Résultats »**, une fois la recherche lancée, présenté comme celui de l'écran de la recherche avancée : les fiches présentées comme dans la consultation, la pagination, « Aucune fiche ne remplit ces critères. » sans résultat.
- **Smartphone** : chaque condition variable sur plusieurs lignes, sa phrase, puis ses champs ; les résultats comme dans leur liste au smartphone.

## Utiliser comme modèle

« Utiliser comme modèle » ouvre l'écran de la recherche avancée, ses critères pré-chargés, avec les valeurs saisies des conditions variables s'il y en a. Aucun lien n'est conservé avec la recherche enregistrée : ce qui y est fait ne la modifie pas.

## Déclinaison par thème

L'écran et le menu n'ont aucune règle propre à un thème : ils se construisent sur les contrats des thèmes ([Thèmes](../../choix-implementation/socle/themes.md)), comme l'écran de la recherche avancée.
