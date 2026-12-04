---
type: Règle métier
title: 'Liens entre entités'
description: 'Critères sur les entités liées, choix du chemin, nombre et état des entités d''un lien vers plusieurs.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-04T23:55:00Z }
---

# Liens entre entités

- Un critère peut porter sur une donnée d'une **entité liée**, sur un ou plusieurs niveaux, en suivant les relations du modèle métier ([Relations et cardinalités](../../modele-metier/relations-et-cardinalites.md)) : deux entités sans lien direct ne sont reliées que par les entités intermédiaires du modèle.
- Lorsque plusieurs chemins relient deux entités, l'utilisateur choisit celui que suit le critère, et l'interface **met en évidence** ce chemin, au moins lors du choix de la donnée interrogée. Ex. un visuel est relié à une collection éditeur par la collection de son édition, ou par l'une des collections de l'éditeur de son édition.
- Un critère qui suit un lien vers **plusieurs** entités (ex. genres d'un album, éditions d'un album) se définit par le **nombre** des entités liées et/ou par leur **état** (décision de l'utilisateur, #750) :
  - l'**état** est un **groupe de critères** sur chaque entité liée, combinés comme tout autre groupe (cf. [Combinaison des critères](combinaison-des-criteres.md)), pour que plusieurs conditions portent sur **la même** entité liée : « albums ayant au moins une édition (chez Dargaud ET parue en 2000) » exige qu'une même édition remplisse les deux conditions, là où deux critères sur le lien, l'un « chez Dargaud », l'autre « parue en 2000 », les admettent remplies par deux éditions différentes ;
  - le **nombre** compte les entités liées qui sont dans cet état, toutes sans état, et se compare comme tout nombre (ex. « éditions dont l'album a **plus d'une** contribution de dessinateur », soit les éditions qui ont plusieurs dessinateurs). Il peut être donné **plusieurs fois**, l'un ou l'autre convenant (ex. « albums qui ont 2, 4 ou 6 éditions »). **Sans nombre, il faut au moins une** entité liée dans l'état : « albums qui ont une édition dédicacée » ; « **égal à 0** » dit qu'il n'y en a aucune (« albums sans édition dédicacée »).
  - Un nombre qui revient à « au moins une » (« supérieur ou égal à 1 », « supérieur à 0 », « différent de 0 ») n'est pas admis : l'absence de nombre le dit déjà, et une même chose ne se dit que d'une seule façon. L'écran ne le laisse pas saisir.
  - « Toutes les entités liées » se dit par l'absence de celles qui ne sont pas dans l'état : « albums dont toutes les éditions sont dédicacées » sont ceux qui ont des éditions et aucune qui ne soit dédicacée.
  - Sur un chemin de plusieurs niveaux, **chaque** lien vers plusieurs entités porte son propre nombre et son propre état (ex. « séries dont aucun album n'est sans édition chez Dargaud »).
