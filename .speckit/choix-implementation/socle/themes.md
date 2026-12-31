---
type: Choix d'implémentation
title: 'Thèmes'
description: 'Contrats du thème de base, thème de base jamais proposé, thèmes qui ne redéfinissent que ces contrats, chantier d''un écran, texte propre à un thème, scripts de thème ; à lire pour tout écran.'
applies_to:
  - 'src/Bdtheque.Frontend/Theming/Theme.cs'
  - 'src/Bdtheque.Frontend/Theming/ThemeCatalog.cs'
  - 'src/Bdtheque.Frontend/wwwroot/themes/**'
  - 'src/Bdtheque.Frontend/Components/**/*.css'
  - 'src/Bdtheque.Frontend/Components/Dashboard/**'
  - 'src/Bdtheque.Frontend/Components/App.razor'
  - 'tests/Bdtheque.EndToEnd.Tests/Theming/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T10:03:28Z }
---

# Thèmes

## Contrats et thèmes

- **Les contrats du thème de base sont des propriétés personnalisées CSS** ([Thème de base](../../visuel/charte-graphique/theme-de-base.md)), à valeur neutre, déclarées par sa feuille, chargée pour tout thème : couleurs, typographie, formes, espacements et tailles, points d'ancrage des touches propres à un thème, et présentation d'un écran quand les thèmes ne la partagent pas. Les espacements et tailles des contrôles sont des propriétés uniques, qui donnent à un bouton la même taille sur toutes les pages ([Convivialité et efficacité](../../visuel/charte-graphique/convivialite-et-efficacite.md)).
- **Taille minimale d'un bouton sur smartphone portée par un contrat** (`--button-min-size`, [Convivialité et efficacité](../../visuel/charte-graphique/convivialite-et-efficacite.md), #825) : 40 px sur smartphone, nulle au-delà ; un bouton plus petit que les contrôles prend la plus grande de sa propre taille et de ce contrat, si bien qu'il garde la sienne sur grand écran, où un pointeur vise. La croix d'une condition du plan de la recherche avancée garde ses 24 px : sa zone de toucher est un pseudo-élément placé sur sa ligne, qui en couvre la fin sur toute sa hauteur, sur 40 px de large, et jamais au-delà.
  - **Vérifiée sur tout écran qui porte un bouton**, par le même test de bout en bout, dans l'état où ce bouton paraît (étiquette retirée, clé réinitialisable, saisie laissée au rechargement…), sans écarter d'autre bouton que ceux du plan des critères, que la règle excepte (#856).
    - **Alternative écartée (actions écrites comme un lien écartées du test)** : c'est ainsi que des boutons étaient restés sous 40 px sans que rien ne le signale, la règle ne les exceptant pas (contrôle ergonomique, #856).
  - **Ligne jamais agrandie par une action écrite comme un lien** : sur une ligne plus basse que 40 px (ex. « et N autres » après les noms d'un rôle), sa zone de toucher s'étend, par des marges négatives, dans les espaces vides au-dessus et au-dessous de la ligne, sans prendre le toucher d'un champ ou d'un nom voisin ; ce que ces espaces ne contiennent pas agrandit seul la ligne.
    - **Alternative écartée (ligne à la hauteur de l'action)** : un rôle se déplaçait de 7 px quand ses noms se dépliaient (validation fonctionnelle, #856).
  - **Alternative écartée (taille des contrôles, `--control-height`, pour tout bouton)** : sur grand écran, elle agrandirait aussi les croix et les flèches, que la règle ne vise pas.
  - **Alternative écartée (zone de toucher de la croix du plan, carré de 40 px centré sur elle)** : sur une ligne compacte, elle déborderait sur la ligne voisine, dont elle prendrait le toucher.
- **Le thème de base n'est pas un thème proposé** ([Thème de base](../../visuel/charte-graphique/theme-de-base.md)) : jamais présenté seul, ni tiré, ni choisi dans l'environnement de validation, il n'a ni clé ni place au catalogue des thèmes, et tout thème proposé a sa propre feuille, chargée après la sienne. Une visite dont le cookie porte encore le thème de base reçoit un thème tiré de nouveau, comme une visite dont le thème n'est plus proposé ([Thème de la visite](theme-de-la-visite.md)). Tests, contrastes et captures s'exécutent dans chaque thème proposé, qui vérifie aussi ce qu'il hérite des contrats ; le thème de base ne garde en propre que deux vérifications : sa feuille donne une valeur à chaque couleur des paires du test des contrastes, et une page n'est jamais prête sans elle.
  - **Alternative écartée (thème de base gardé dans les tests et les captures, hors du tirage)** : un rendu que personne ne voit, vérifié et capturé dans chaque écran, et un job du CI de plus, pour des contrats que chaque thème proposé exerce déjà.
- **Action qui ajoute à une liste, un seul composant** (« + Ajouter », « + Nouvelle collection », #856), dont le trait du cadre est un contrat (`--addition-border-style`), en tirets par défaut, plein pour « Le fanzine en risographie », dont cadres et champs sont en pointillés ([Le fanzine en risographie](../../visuel/dashboard/le-fanzine-en-risographie.md)).
  - **Alternative écartée (style copié par chaque écran, corrigé par la feuille du thème)** : c'est ainsi que « + Nouvelle collection » était restée en tirets dans ce thème (contrôle ergonomique, #856).
- **Un thème ne redéfinit que ces propriétés**, sous son sélecteur, et accroche ses touches aux points d'ancrage, jamais une règle propre à un composant ; les composants ne lisent que les contrats. Un besoin que les contrats ne couvrent pas les fait évoluer, dans le thème de base.
- **Chantier d'un écran** : avant de l'écrire, il lit la présentation de l'écran dans chaque thème proposé (`visuel/` et maquettes), relève ce qui y varie d'un thème à l'autre et en fait des contrats du thème de base ; l'écran n'a qu'un balisage et des styles qui ne lisent que ces contrats.
- **Texte propre à un thème porté par une ressource suffixée de sa clé** (`Title.librairie`), que le composant lit pour le thème de la requête, que lui donne le sélecteur ([Thème de la visite](theme-de-la-visite.md)) : l'accroche d'une collection vide, propre à chaque thème ([Collection vide](../../visuel/dashboard/collection-vide.md)), ou le titre de l'édition à la une de « La vitrine de librairie », qui retombe sur le titre commun pour un thème qui n'a pas le sien (#808). Le texte reste dans le balisage, lu par les technologies d'assistance, et traduit comme toute ressource ; un test vérifie que chaque thème proposé a son accroche.
  - **Alternative écartée (texte posé par la feuille du thème, `content`)** : un texte de feuille n'est ni traduit, ni un titre pour les technologies d'assistance.
- **Un script de thème** dessine ce qu'une feuille ne peut pas (ex. bords tracés à la main, tirés au hasard) :
  - chaque page charge les scripts de **tous** les thèmes proposés, chacun n'agissant que sur une page de son thème, vérifié à chaque navigation : la navigation améliorée de Blazor garde les scripts de la page et n'exécute jamais ceux qu'elle insère, alors que le thème peut changer d'une page à l'autre ;
  - il n'insère **aucun nœud**, la page appartenant au rendu de Blazor (un nœud inséré dans un composant interactif fausserait ses mises à jour) : un dessin est une image SVG posée en propriété personnalisée, que la feuille peint dans un pseudo-élément ;
  - une valeur qui ne dépend ni de la taille ni du contenu d'un élément (position, longueur, inclinaison et découpe d'un morceau de scotch du « Fanzine en risographie », #830) est posée par une feuille du script (`adoptedStyleSheets`), par sélecteur, jamais sur l'élément : la navigation améliorée, qui remet les attributs de la page reçue, ne l'efface pas, et le script n'a ni élément à suivre, ni tirage à reposer. Un script ne tire rien sur une page d'un autre thème : les tirages de celle-ci restent les siens ;
    - **Alternative écartée (variations fixes écrites dans la feuille du thème, selon la place de l'élément)** : les mêmes à chaque visite, elles ne sont pas tirées au hasard, ce que demande l'utilisateur ;
  - ses tirages restent ceux de la page tant qu'elle est affichée, y compris à une autre adresse de la même page (la visionneuse d'une fiche, ouverte au-dessus d'elle), où une bulle tirée de nouveau changerait de taille et ferait bouger la page ; ils emploient le générateur du navigateur, que les captures remplacent par une suite fixe.
- **Le bloc est positionné sans créer de contexte d'empilement**, pour qu'un thème dessine sur ses bords dans ses pseudo-éléments : un contexte d'empilement ferait passer sous le bloc suivant la liste d'un champ qu'il contient.
- **Inclinaison réservée aux couvertures mises en avant** : une vignette, contenu d'une liste, reste droite.
