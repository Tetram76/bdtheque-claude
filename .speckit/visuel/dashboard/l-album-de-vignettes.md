---
type: Référence visuelle
title: 'L''album de vignettes'
description: 'Alternative « L''album de vignettes » : apparence, présentation, collection vide.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T16:29:18Z }
---

# L'album de vignettes

Le dashboard présenté comme un album de vignettes autocollantes à collectionner, page par page. Source : `vignettes.html`.

## Apparence

- **Couleurs** :
  - le fond de l'album est jaune pâle `#FFF4D6`, les pages crème `#FFFBEF`, encadrées et titrées de bleu canard `#0F7888`, lisible en texte sur ces deux fonds (contraste d'au moins 4,5) ;
  - le texte est ardoise `#23323A`, atténué `#5B6B72`, et les emplacements vides sont tracés en pointillés `#9DB8BD` ;
  - les vignettes reprennent des couleurs vives, chacune avec une couleur de texte lisible : jaune `#FFD23F`, rose `#D33C72`, vert `#6BBF59`, orange `#F2994A`, bleu `#5B6CD9`, bleu clair `#9DD6DD` et beige `#C9B9A0`. Le rose est assez soutenu pour que le texte blanc y soit lisible (contraste d'au moins 4,5 ; décision de l'utilisateur, #809).
- **Typographie** : *Baloo 2*, une police ronde et grasse, pour le nom, les titres et les grands chiffres ; *Nunito* pour le texte.
- **Vignettes** : chaque vignette a un liseré blanc, une ombre légère et une petite inclinaison. Au survol, elle se redresse et se soulève.

## Présentation

Chaque rubrique est une page de l'album, encadrée de bleu canard, avec une pastille qui donne son numéro et son thème (« Page 1 · Bienvenue »…).

- **En-tête**, bleu canard : le nom de l'application, le menu, avec l'entrée active sur fond jaune, la recherche et le bouton d'aide, jaune.
- **Page 1, Bienvenue** :
  - la mention « Album officiel de la collection » (elle cache un easter egg, [Easter eggs](../../fonctionnel/easter-eggs.md)) ;
  - la **phrase d'accueil**, tirée au hasard dans la liste commune, sur une grande vignette brillante aux reflets irisés ;
  - les **compteurs**, en trois vignettes rondes : rose pour les albums, jaune pour les séries, bleu pour les éditions.
- **Page 2, À la une aujourd'hui !** : l'édition à la une est la **vignette du jour**, une vignette brillante aux reflets irisés qui porte sa couverture, avec une pastille « Vignette brillante », le libellé de son album, le libellé de l'édition et le résumé de l'album.
- **Page 3, Tout juste arrivés !** : les couvertures des dernières éditions entrées, collées un peu de travers sur leur emplacement. Le numéro de l'emplacement est imprimé dessous, et sous chacune figurent ce numéro, le libellé de l'album, l'éditeur et la date. Les emplacements se numérotent dans l'ordre des arrivées : la dernière édition entrée porte le nombre d'éditions de la collection, la précédente le nombre juste en dessous, et ainsi de suite. Un lien mène à la liste des albums.
- **Page 4, Ça vaut combien, tout ça ?** :
  - la valeur totale estimée, sur un encadré bleu canard, et la valeur totale connue, sur un encadré blanc, chacune avec son montant en euros du jour ; sur l'encadré bleu canard, ce montant est en jaune vif `#FFD23F`, en gras de 19 px, un grand texte, dont le contraste est d'au moins 3 (décision de l'utilisateur, #809) ;
  - les prix moyen, médian, minimum et maximum, séparés par des pointillés, en euros courants et en euros du jour ;
  - la mention des montants non convertibles exclus et des éditions gratuites non valorisées.
- **Page 5, Tomes, intégrales ou hors-séries ?** : une planche de petites vignettes, une pour 1 % des albums : bleu canard pour les réguliers, orange pour les intégrales, rose pour les hors-séries. Les nombres et les pourcentages sont donnés en dessous. Chaque catégorie a autant de vignettes que son pourcentage arrondi, si bien que la planche peut compter une vignette de plus ou de moins que 100, mais jamais un nombre de vignettes qui contredise le pourcentage affiché.
- **Page 6, Plutôt quel genre ?** : un écusson rond par genre, chacun dans sa couleur, dont la taille suit le nombre d'albums.
- **Page 7, Chez quels éditeurs ?** : une barre par éditeur, dans un emplacement en pointillés, dont la longueur suit le nombre d'éditions possédées.

## Collection vide

- **En-tête** : sans le champ de recherche ; sur smartphone, le bouton d'aide reste sur la ligne du menu.
- **Page 1, Bienvenue** : la mention « Album officiel de la collection », puis le titre, « La première vignette reste à coller ! », sur une grande vignette brillante aux reflets irisés, suivi des textes. À côté, ou dessous sur smartphone, une planche de huit emplacements vides en pointillés, numérotés de 1 à 8, le premier tracé en bleu canard, sur laquelle est posée de travers une pochette de vignettes encore fermée, rose et orange, à bords dentelés.
- **Page 2, On jette un œil quand même ?** : les liens Albums (rose), Séries (jaune) et Auteurs (vert) sont des vignettes à liseré blanc, légèrement inclinées, puis Recherche avancée, en vignette bleue.
- **Page 3, C'est votre collection ?** : un bouton bleu canard en pilule « Ouvrir l'administration → ».
- Les pages 2 et 3 sont côte à côte sur grand écran, et s'empilent sur smartphone.
