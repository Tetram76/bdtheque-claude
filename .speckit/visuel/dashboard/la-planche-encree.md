---
type: Référence visuelle
title: 'La planche encrée'
description: 'Alternative « La planche encrée » : apparence, présentation, collection vide.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T22:34:28Z }
---

# La planche encrée

Le dashboard présenté comme une **page de bande dessinée** : cases et bulles. Source : `planche.html`.

## Apparence

- **Ton** : elle assume les codes de la page de BD, par dérogation à la règle « sans pastiche de comics » de la charte ([Ton général](../charte-graphique/ton-general.md)) : liseré noir des cases, bulles de pensée et de bruit.
- **La page** : le fond, hors des cases, est **blanc**. Les cases sont de **tailles variables**, rangées en bandes comme sur une planche, chacune cernée d'un **liseré noir légèrement épais**, **dessiné à la main** et tiré au hasard à chaque affichage : un trait encré qui tremble légèrement, d'épaisseur variable et affiné à ses extrémités ; des cases un peu de guingois, aux coins décalés de quelques pixels, dont les traits dépassent parfois le coin ; et, sous chaque trait encré, un fin trait de crayon gris légèrement décalé, comme le crayonné sous l'encrage. Le pied de page porte un numéro de page, qui cache un easter egg ([Easter eggs](../../fonctionnel/easter-eggs.md)).
- **Couleurs des cases** : chaque case a un fond de couleur **différente**, ni criarde ni fade, dans l'une des sept teintes jaune, bleu, corail, vert, violet, rose et turquoise. La plupart des cases les prennent dans leur version **quadri**, marquée comme une impression en quadrichromie (`#FFC93C`, `#4FB0E6`, `#F2775A`, `#63C36A`, `#A47AE0`, `#F483AE`, `#33C2B1`) ; quelques-unes, environ une sur quatre, dans leur version **ligne claire**, plus tendre (`#F4D35E`, `#8EC5E8`, `#F2A07B`, `#9FD39A`, `#C9A7E3`, `#F6B8C8`, `#7FD1C7`). Teintes et versions sont redistribuées à chaque affichage, deux cases voisines (côte à côte ou l'une au-dessus de l'autre) n'ayant jamais la même teinte. Le texte est noir `#111` ; bulles, encarts et cartouches restent blancs, cernés de noir. Les graphiques (barres) prennent les couleurs de la palette autres que celle de leur case.
- **Bulles** : le titre d'une case est une bulle blanche cernée de noir, à cheval sur le bord haut de sa case (ce qui fait gagner de la hauteur), dont la **forme est tirée au hasard** à chaque affichage, comme la position et l'orientation de sa queue :
  - **lisse** (parole) : la grande majorité, au moins 75 % ;
  - **nuage** (pensée) : 20 % au plus, réservé aux titres qui sont une question ;
  - **étoile** (bruit, onomatopée), dessinée comme un éclat de BD imprimée : silhouette irrégulière, beaucoup de pointes courtes et quelques longues, aux côtés légèrement creusés : 5 % au plus, réservé aux titres qui sont une exclamation, une au plus par page.
- **Cartouches** : les mentions secondaires (ex. « Un album peut cumuler plusieurs genres. ») et le lien vers la liste des albums sont des cartouches blancs calés dans un coin de leur case, comme les récitatifs d'une BD.
- **Sortie de case** : la mise en page joue avec le cadre. Dans un graphique en barres dont une barre domine nettement (au moins le double de la suivante), cette barre **dépasse de sa case par le haut**, pour exagérer sa prédominance, quel que soit l'écran, le chevauchement de la case qu'elle franchit faisant partie de l'effet (décision de l'utilisateur) ; la couverture à la une déborde de sa case sur le côté ; les longues pointes d'une bulle de bruit peuvent sortir de sa case.
- **Typographie** : le lettrage des bulles est manuscrit (*Patrick Hand*) ou serif (*Fraunces*), les deux restant en lice ; titres et chiffres mis en avant en *Fraunces* ; texte en *Delius*, aux formes douces légèrement manuscrites, qui s'accorde à la planche sans gêner la lecture de longs textes.
- **Navigation** : menu en pilules cernées de noir, l'entrée active en noir ; recherche et bouton d'aide cernés de noir, le bouton d'aide toujours du même rose, celui des cases, sur toutes les pages (décision de l'utilisateur, #862) ; logo dans un encart incliné à ombre noire décalée.

## Présentation

De haut en bas, en bandes, sur smartphone une case par bande, plus rapprochées que sur grand écran :

- **Accueil** : la phrase d'accueil dans une grande bulle ; à côté, les **compteurs** dans trois encarts blancs légèrement inclinés, où le chiffre, en grand, et son mot, en gras, sont centrés (décision de l'utilisateur, #862).
- **À la une aujourd'hui !** : la couverture, qui déborde de la case, le libellé de l'album en titre, celui de l'édition et le résumé ; à côté, **Tout juste arrivés !**, les couvertures des dernières éditions entrées, avec le libellé de l'album, en gras, l'éditeur et la date, plus petits.
- **Ça vaut combien, tout ça ?** : les valeurs totales dans deux encarts blancs, puis les prix ; chaque montant en euros courants, suivi de son montant en euros du jour dans un petit encadré blanc. À côté, **Tomes, intégrales ou hors-séries ?** : trois barres verticales, dont celle des réguliers sort de la case.
- **Plutôt quel genre ?** : les genres en étiquettes blanches cernées de noir, dont la taille suit le nombre d'albums ; à côté, **Chez quels éditeurs ?** : des barres horizontales.

## Collection vide

- Une case pleine largeur : le titre, « Page blanche : le premier album reste à encrer ! », dans une grande bulle, les textes et l'étagère vide, à droite des textes sur grand écran, sous eux et sur toute leur largeur sur smartphone : un serre-livre noir, le premier livre, marqué « TOME 1 », penché contre lui et cerné de noir sur ses quatre côtés, puis les emplacements des suivants, en pointillés.
- **On jette un œil quand même ?** et **C'est votre collection ?** : deux cases côte à côte, de largeurs différentes ; les liens en boutons blancs arrondis, le bouton « Ouvrir l'administration → » en noir, la mention de la connexion en cartouche.
