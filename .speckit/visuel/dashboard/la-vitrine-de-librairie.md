---
type: Référence visuelle
title: 'La vitrine de librairie'
description: 'Alternative « La vitrine de librairie » : apparence, présentation, collection vide.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T13:15:00Z }
---

# La vitrine de librairie

Le dashboard présenté comme une librairie de bandes dessinées : la façade, puis l'intérieur de la boutique. Source : `librairie.html`.

## Apparence

- **Couleurs** : une seule palette, celle de la boutique.
  - Les surfaces : vert bouteille `#1E3B2F` (plus sombre, `#16291F` et `#12241B`, pour la barre de navigation et les huisseries), laiton `#B8924A` (plus clair, `#D8B972`, pour les lettres de l'enseigne), noyer `#5B3A24` (plus sombre, `#3F2818`, pour le fond des étagères).
  - Les fonds : crème `#F5EEDF`, plus clair `#FBF7EE` pour la vitrine et les cartons.
  - Le texte est brun `#2A2420`, atténué `#76654F`. La terre cuite `#B5523B` sert d'accent.
  - Pour être lus comme un texte, un lien en terre cuite posé sur le crème prend une terre cuite plus sombre, `#A3472F`, et les petites mentions en laiton posées sur le vert bouteille (« Librairie · Bandes dessinées », « Rayon ») un laiton plus clair, `#BC9853` (décision de l'utilisateur, #808).
  - Pour que l'on distingue un champ de saisie de son fond, sa bordure prend un laiton plus sombre, `#A17F41` (décision de l'utilisateur, #808).
  - Pour que l'étiquette d'une fiche (« Possédé », « Complète ») se distingue des puces posées à côté d'elle, elle est un porte-étiquette crème `#E9DDBF`, cerclé de laiton `#B8924A`, au texte vert bouteille. Les genres restent vert bouteille, les univers prennent le noyer, et les rôles d'un auteur sont vert bouteille (scénariste), terre cuite (dessinateur) et noyer (coloriste) (décision de l'utilisateur, #808).
  - Au pied des pages, sur le bandeau vert bouteille, le point qui accompagne l'état de la mesure d'audience est visible dans ses deux états : vert clair `#8FC79A` quand elle est active, terre cuite éclaircie `#E57F62` quand elle est refusée (décision de l'utilisateur, #869).
  - L'ardoise est vert-noir `#263129`, avec une craie `#EFEDE4` et une craie jaune `#E8CF8F` pour les montants en euros du jour.
- **Typographie** :
  - *DM Serif Display*, une serif d'enseigne, pour le nom, la phrase d'accueil et les titres de rubrique, en italique ;
  - *Caveat*, une écriture manuscrite, seulement pour l'ardoise et la date écrite sur les cartons du libraire ;
  - *Karla* pour le texte.
- **Livres** : leurs dos reprennent les couleurs de la boutique, vert, laiton, terre cuite, crème et brun. Leur hauteur et leur couleur sont **tirées au hasard à chaque affichage**, et deux livres voisins n'ont presque jamais la même hauteur.

## Présentation

- **Barre de navigation**, vert sombre : le menu, avec l'entrée active soulignée de laiton, la recherche et le bouton d'aide, cerclés de laiton.
- **La façade** :
  - l'enseigne « BDthèque » en lettres dorées, entre deux filets, sous la mention « Librairie · Bandes dessinées » ;
  - un store rayé vert et crème, à bord festonné ;
  - la vitrine, où la **phrase d'accueil**, tirée au hasard dans la liste commune, est peinte en lettres dorées italiques ; pour rester lisible, cet or ne descend jamais sous la taille d'un grand texte, 24 px, même sur smartphone (décision de l'utilisateur, #808) ;
  - la porte, où pend une pancarte « Ouvert » qui donne les **compteurs** : albums, séries, éditions ; elle cache un easter egg ([Easter eggs](../../fonctionnel/easter-eggs.md)).
- **Le coup de cœur du jour** : l'édition à la une est le coup de cœur du libraire, dans un encadré crème filet de laiton : sa couverture sur un présentoir en noyer, un carton manuscrit « Le libraire vous le recommande ! », le libellé de son album, le libellé de l'édition et le résumé de l'album.
- **Tout juste arrivés !** : les couvertures des dernières éditions entrées, posées sur une tablette en noyer : quels que soient leur format et la longueur de leur carton, celles d'une même rangée sont alignées par le bas, sur la même tablette. Sous chacune, un carton de libraire donne la date d'entrée, écrite à la main après « Mis en rayon le », le libellé de l'album et l'éditeur. La mention et sa date tiennent toujours sur une seule ligne, l'écriture diminuant avec la largeur du carton ; sur smartphone, les couvertures restent à trois par rangée, pour que les nouveaux arrivés se voient sans long défilement (décision de l'utilisateur, #862). Un lien mène à la liste des albums.
- **Ça vaut combien, tout ça ?**, sur une **ardoise** encadrée de noyer, écrite à la craie :
  - la valeur totale estimée et son montant en euros du jour, puis la valeur totale connue et le sien ;
  - les prix moyen, médian, minimum et maximum, en euros courants et en euros du jour ;
  - en petit, la mention des montants non convertibles exclus et des éditions gratuites non valorisées.
- **Tomes, intégrales ou hors-séries ?** : trois casiers d'une bibliothèque en noyer, remplis de livres, dont la largeur suit le nombre d'albums. Sous chaque casier, une étiquette donne le nombre et le pourcentage.
- **Plutôt quel genre ?** : une plaque de rayon par genre, vert bouteille encadré de laiton, avec le nom du genre et une barre dont la longueur suit le nombre d'albums.
- **Chez quels éditeurs ?** : une étagère par éditeur, garnie de livres, un dos pour environ 25 éditions possédées, avec un porte-étiquette qui donne le nom de l'éditeur et son nombre d'éditions.

## Collection vide

- **La façade** : l'enseigne et le store restent. Le titre, « Rupture de stock : premier arrivage bientôt ! », est peint en lettres dorées italiques sur la vitrine, à la même taille que la phrase d'accueil, à la place de la phrase d'accueil, et la pancarte de la porte dit « Ouverture prochaine », sans compteur.
- **Bloc principal**, dans un encadré crème filet de laiton : à gauche, « La collection ne compte encore aucune édition. » en titre de rubrique, puis les textes ; à droite, une bibliothèque en noyer vide, à deux étagères. Sur la première, deux serre-livres en laiton encadrent un carton du libraire, écrit à la main, « Arrivage prochainement » ; sur la seconde, une place en pointillés attend le premier album, au-dessus d'un porte-étiquette vierge.
- **On jette un œil quand même ?** : trois plaques de rayon vert bouteille encadrées de laiton, Albums, Séries et Auteurs, puis une plaque crème « Au comptoir » qui mène à la recherche avancée. Une plaque ne change pas au survol, ni de couleur ni de soulignement : seul le pointeur de la souris la signale comme un lien (décision de l'utilisateur, #808).
- **C'est votre collection ?**, sur une ardoise encadrée de noyer, écrite à la craie : un bouton cerclé de craie jaune « Ouvrir l'administration → ».
- **Disposition** : les deux derniers blocs sont côte à côte sur grand écran ; sur smartphone, tout s'empile et l'illustration passe sous le texte.
