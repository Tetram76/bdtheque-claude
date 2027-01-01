---
type: Référence visuelle
title: 'Contenu'
description: 'Contenu de la fiche d''une série : pile de couvertures, avancement, auteurs, albums dans l''ordre de la série.'
generated: { by: claude-code/claude-opus-5-6, at: 2027-01-01T15:12:00Z }
---

# Contenu

De haut en bas :

- **En-tête** de la partie Consultation, avec l'entrée « Séries » active, puis le **fil d'Ariane** : Séries, puis la série.
- **Lien vers la saisie**, pour l'administrateur authentifié seulement : « Modifier la série », sur la ligne du fil d'Ariane, comme celui de la fiche d'un album ([Contenu](../fiche-album/contenu.md)).
- **En-tête de la fiche**, sur deux colonnes, qui s'empilent sur smartphone :
  - la mention de sa nature, **« Série »**, alignée sur le bord gauche de la pile de couvertures, juste au-dessus d'elle, comme celle de la fiche d'un album ([Contenu](../fiche-album/contenu.md)) : seule sur sa ligne, comme un titre, l'identité de la série commençant sous elle, à la hauteur de la pile ; sur smartphone, la mention, la pile, puis l'identité ;
  - une **pile de couvertures**, décorative : celles des trois premiers tomes de la série. Une série de moins de trois tomes n'y présente que ceux qu'elle a : aucune carte ne complète la pile (décision de l'utilisateur, #928). La règle vaut dans tous les thèmes, et partout où une série est représentée par sa pile. Une série sans aucun tome n'a donc pas de pile, et sa fiche ne lui garde pas de place : l'identité commence juste sous la mention « Série », alignée avec elle ;
  - le titre, puis des étiquettes : le **statut**, le **nombre de tomes prévus** (nombre de tomes théorique) et la mention **Complète** ou **À compléter** ;
  - l'**avancement de la collection** : « N albums sur M dans la collection », un nombre nul compris (« 0 album sur 3 dans la collection », [Convivialité et efficacité](../charte-graphique/convivialite-et-efficacite.md)), avec une barre de progression ;
  - l'**éditeur** et la **collection** de la série (éditeur et collection template) ; l'éditeur mène à son site web lorsqu'il est connu, signalé comme un lien qui fait sortir de l'application ([Liens qui font sortir de l'application](../charte-graphique/liens-qui-font-sortir-de-l-application.md)), la collection n'est pas un lien ([Structure de l'application](../../fonctionnel/structure-de-l-application.md)) ; seul l'intitulé (« Éditeur », « Collection ») est en gras, sa valeur en graisse normale (décision de l'utilisateur, #822, maquette à l'appui) ;
  - les **auteurs de la série** (contributions template), présentés comme les contributions d'un album ([Contenu](../fiche-album/contenu.md)) : une ligne par rôle crédité, repliée au-delà de ce que tient la ligne ;
  - les **genres** et les **univers**, chaque univers avec la chaîne de ses ancêtres, un par ligne, comme sur la fiche d'un album.
  - Ce qui n'est pas renseigné (statut, nombre de tomes prévus, éditeur, collection, auteurs, genres, univers) n'est pas affiché, ni sa ligne ni son étiquette ([Convivialité et efficacité](../charte-graphique/convivialite-et-efficacite.md)). Une série sans album n'a pas d'avancement, ni texte ni barre : son bloc **Combien d'albums ?** le dit (« Aucun album dans la série pour l'instant. »), seule exception à la règle, une série sans album ayant peu de sens.
  - Les autres valeurs template et les indicateurs d'exclusion n'y figurent pas ([Structure de l'application](../../fonctionnel/structure-de-l-application.md)).
- **De quoi ça parle ?** : le résumé, puis les notes personnelles de la série, chacun seulement s'il est renseigné (ni « Non renseigné », ni intitulé des notes sans notes) ; une série sans résumé ni notes n'a pas ce bloc. C'est le même bloc, sous le même titre, que sur la fiche d'un album ([Contenu](../fiche-album/contenu.md)) (décision de l'utilisateur, #719).
- **Combien d'albums ?** : les albums **dans l'ordre de la série** ([Ordre des albums dans une série](../../fonctionnel/regles-metier/ordre-des-albums-dans-une-serie.md)), en deux groupes, sans ligne de décompte du bloc (décisions de l'utilisateur, #824) :
  - chaque groupe a pour titre ce qu'il contient, suivi de son nombre d'albums, y compris quand la série n'a qu'un groupe : quand le premier groupe est long, son nombre n'est plus visible en arrivant sur le second, d'où le rappel du nombre de chaque groupe ;
  - le premier groupe s'intitule **Tomes** quand il ne contient que des tomes (« Tomes (4) »), **Intégrales** quand il ne contient que des intégrales (« Intégrales (2) ») et, quand il contient les deux, **Tomes et intégrales**, avec un décompte par type (« Tomes et intégrales (28 tomes, 2 intégrales) ») ;
  - le second, **Hors-séries** (« Hors-séries (2) ») ;
  - un groupe sans album n'est pas présenté.

  Chaque album est une carte, en grille, qui mène à sa fiche :
  - sa couverture, son tome ([Représentation du tome selon le type d'album](../../fonctionnel/presentation/libelle-d-un-album.md#représentation-du-tome-selon-le-type-dalbum)) et son titre ; un album sans titre propre est nommé par son tome seul (« Tome 3 »), la série étant évidente, sans répéter son tome à part ([Libellé d'un album](../../fonctionnel/presentation/libelle-d-un-album.md#série-reprise-selon-le-contexte)) ;
  - son appréciation, en étoiles, lorsqu'elle est renseignée ;
  - sa **possession** : étiquette pleine « Possédé », ou étiquette en tirets « Catalogué » ou « Intention » ([États d'un album](../../fonctionnel/regles-metier/appartenance-a-la-collection.md#états-dun-album)).
- **Pied de page** : les dates de création et de modification de la série, introduites par ce qu'elles concernent (« Série créée le …, modifiée le … »), jamais par « Fiche ».
