---
type: Référence visuelle
title: 'Le sommaire de magazine'
description: 'Alternative « Le sommaire de magazine » : apparence, présentation, collection vide.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T16:17:04Z }
---

# Le sommaire de magazine

Le dashboard présenté comme la couverture et le sommaire d'un magazine populaire. Chaque rubrique du sommaire annonce une statistique. Son titre mène à sa liste ou à sa page détaillée, et chaque album ou genre qu'elle montre mène à sa fiche ou à sa liste, chaque éditeur à son site web lorsqu'il est connu. Source : `sommaire.html`, en thème « papier ».

## Apparence

- **Couleurs** : impression en trois encres vives et du noir, sur papier journal. Fond `#FAF7F0` ; encre noire `#111111`, texte secondaire `#2A2A2A`, texte atténué `#5C5C5C` ; rouge `#DE1C2B`, qui sert aussi d'accent, bleu `#1D4ED8` et jaune `#FFD60A`. Un texte posé sur le rouge ou le bleu est blanc, un texte posé sur le jaune est noir.
- **Typographie** :
  - la police du nom, des titres d'une page et des numéros de page est *Anton*, une police haute et étroite, en majuscules ;
  - les titres de rubrique et le texte sont en *Libre Franklin*, en gras pour les titres.
- **Mise en page** : des filets noirs épais. La seule touche de désordre est l'inclinaison de la couverture et d'une étiquette posée sur elle.

## Présentation

- **En-tête** : le menu, sur des majuscules en gras, avec l'entrée active sur fond d'accent. La recherche est un champ à bord noir, et le bouton d'aide est jaune. Un filet noir épais termine l'en-tête.
- **La couverture**, à gauche, au format d'une page de magazine, rouge, légèrement inclinée et portant une ombre noire décalée :
  - le nom de l'application en blanc ;
  - un bandeau entre deux filets : « N° », suivi du nombre d'albums, le mois et la mention « Gratuit » (elle cache un easter egg, [Easter eggs](../../fonctionnel/easter-eggs.md)) ;
  - la couverture de l'édition **à la une** ([Page d'accueil](../../fonctionnel/page-accueil.md)), sur presque toute la hauteur ;
  - la **phrase d'accueil** en gros titre blanc, tirée au hasard dans la liste commune ;
  - des étiquettes noires, en gras et rapprochées, qui donnent le nombre de séries et d'éditions ;
  - une étiquette noire, « À la une aujourd'hui ! », posée sur le haut de la couverture de l'édition ;
  - une étiquette jaune inclinée, posée sur le bas de cette couverture, qui annonce l'édition à la une : le libellé de son album, une accroche tirée du résumé de l'album, abrégé, et, en petit, le libellé de l'édition. Elle reste petite pour ne pas trop masquer la couverture, quelle que soit la longueur de ses textes (décision de l'utilisateur, #862) : elle n'en couvre pas plus d'un tiers sur grand écran, environ un tiers sur smartphone, et un peu plus sur une tablette étroite, où la couverture est la plus petite. Le libellé de l'album tient sur deux lignes au plus, celui de l'édition sur une, et le résumé sur deux, ou une seule quand la couverture est plus basse ; sur les plus petites couvertures, celles d'un smartphone et d'une tablette étroite, elle n'a pas de résumé. Un libellé coupé est donné en entier quand son lien reçoit le focus du clavier.
- Les dernières éditions entrées ne sont plus mises en avant sur la couverture : elles restent la rubrique « Tout juste arrivés ! » du sommaire.
- **Au sommaire**, à droite : une rubrique par statistique, chacune avec un grand numéro de page coloré, son titre, une accroche et un petit visuel, sauf mention contraire.
  - **Tout juste arrivés !** : la liste des dernières éditions entrées, sans accroche : pour chacune, la vignette de sa couverture, le libellé de son album, son éditeur et sa date ; puis un lien vers la liste des albums. Une accroche ne citerait que deux de ces albums, quand la liste les donne tous.
  - **Ça vaut combien, tout ça ?** : la valeur totale estimée, avec son montant en euros du jour surligné en jaune, le prix moyen et le prix maximum. En petit suivent la valeur totale connue, les prix médian et minimum, et la mention des montants non convertibles exclus et des éditions gratuites non valorisées. Chaque montant est donné en euros courants, suivi de son montant en euros du jour.
  - **Tomes, intégrales ou hors-séries ?** : une phrase de synthèse avec les trois nombres, puis une barre en trois couleurs dont la longueur de chaque part suit son pourcentage : jaune pour les réguliers, bleu pour les intégrales, rouge pour les hors-séries.
  - **Plutôt quel genre ?** : une accroche sur les genres en tête, puis les genres en majuscules. La taille de chaque mot suit le nombre d'albums, les couleurs alternent entre rouge, bleu et noir, et les mots alternent romain et italique.
  - **Chez quels éditeurs ?** : une accroche sur le classement, puis un podium des trois premiers éditeurs, avec le nom et le nombre d'éditions possédées de chacun. Les marches sont jaune pour le premier, bleu pour le deuxième, rouge pour le troisième.

## Collection vide

- **La couverture du numéro zéro**, à gauche, rouge, inclinée, à ombre noire décalée :
  - le bandeau porte « Numéro zéro », le mois et « Gratuit » ;
  - à la place de la couverture de l'édition, un cadre vide, barré d'une croix gris clair (`#C9C1B2`) comme l'emplacement d'une image de maquette, porte l'étiquette en pointillés « Couverture à venir » ;
  - le gros titre blanc est « Numéro en préparation ! », et une étiquette jaune inclinée annonce « Bientôt en kiosque ! » : « Le premier album de la collection fera la une. » ; ni compteur ni étiquette noire.
- **L'édito**, à droite : une étiquette « L'édito » en couleurs inversées, le titre, « Premier album au prochain numéro ! », en majuscules, puis les textes, resserrés, dont la note finale, plus petite, en texte atténué.
- **On jette un œil quand même ?** et **C'est votre collection ?** : deux rubriques du sommaire, sous l'édito, chacune avec son grand numéro de page (02 en bleu, 03 en rouge).
  - « Albums → », « Séries → » et « Auteurs → » sont des boutons en couleurs inversées, compacts et rapprochés, puis « Recherche avancée → », un bouton bleu ;
  - « Ouvrir l'administration → » est un bouton de la couleur d'accent, en majuscules, à ombre décalée ;
  - les cinq boutons ont la même flèche : tous mènent à une autre page de l'application (décision de l'utilisateur, #862).
- **Smartphone** : la couverture, réduite et centrée, puis l'édito et les deux rubriques, s'empilent.
