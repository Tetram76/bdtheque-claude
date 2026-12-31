---
type: Référence visuelle
title: 'Contenu commun'
description: 'Rubriques communes à toutes les alternatives du dashboard.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T09:47:31Z }
---

# Contenu commun

Toutes les alternatives présentent les rubriques suivantes ; la présentation de chaque alternative précise ce qu'elle en montre et comment.

- **Titre de la page** : « Accueil », titre de niveau 1 que seuls les lecteurs d'écran reçoivent, collection vide comprise ([Collection vide](collection-vide.md)) : une phrase d'accueil tirée au hasard ne nomme pas la page. La phrase d'accueil, ou l'accroche d'une collection vide, est un titre de niveau 2, d'apparence inchangée (décision de l'utilisateur, #822).
- **Accueil** :
  - une **phrase d'accueil tirée au hasard** à chaque affichage, dans une liste prédéfinie :
    - « Entrez donc, il y a de quoi lire ! »
    - « Installez-vous, il y en a pour tous les goûts. »
    - « Installez-vous, on a de quoi lire jusqu'à demain. »
    - « Alors, on bouquine ? »
    - « Encore de la place sur les étagères ? Pas sûr… »
    - « Attention, ça déborde des étagères ! »

    La nuit et à certaines dates, d'autres phrases entrent dans le tirage ; le 1er avril, une seule le remplace ([Easter eggs](../../fonctionnel/easter-eggs.md)) ;
  - les **compteurs** : albums, séries, éditions.
- **À la une** : l'édition mise à la une du jour ([Page d'accueil](../../fonctionnel/page-accueil.md)), avec sa couverture, le libellé de son album, le sien et le résumé de l'album. L'album mène à sa fiche, et l'éditeur du libellé de l'édition à son site, comme tout éditeur (ci-dessous, [Libellé d'une édition](../../fonctionnel/presentation/libelle-d-une-edition.md)).
  - **Sans la date du navigateur** (cookie refusé, aucun script : [Internationalisation](../../choix-implementation/socle/transverse/internationalisation.md)), aucune édition n'est mise à la une, et la rubrique le dit, sans promettre d'attente, puisque ce navigateur ne la donnera pas : « Pas d'édition à la une sans la date de votre navigateur : elle apparaît dès qu'il accepte les cookies et les scripts de BDthèque. » (décision de l'utilisateur, #481).
- **Tout juste arrivés !** : les dernières éditions entrées dans la collection (ordre : [Page d'accueil](../../fonctionnel/page-accueil.md)), et un lien vers la liste des albums. Présentées en rangées de couvertures, celles d'une même rangée ont leurs **titres alignés**, quels que soient les formats des couvertures, et chaque couverture est **centrée** dans la hauteur de la rangée ; seule la vitrine de librairie, qui les pose sur une tablette, les aligne par le bas ([La vitrine de librairie](la-vitrine-de-librairie.md)) (décision de l'utilisateur, #830).
- **Ça vaut combien, tout ça ?** :
  - la valeur totale estimée et la valeur totale connue, puis les prix moyen, médian, minimum et maximum ;
  - chaque montant en euros courants et en euros du jour ([Gestion des devises](../../fonctionnel/valorisation/gestion-des-devises.md)) ; un montant en euros du jour porte le même libellé dans toutes les alternatives, le montant suivi de « du jour » (ex. « 12 € du jour »), seul son habillage (encadré, couleur, typographie) étant propre à chacune (décision de l'utilisateur) ;
  - une mention qui indique les montants non convertibles exclus et les éditions gratuites non valorisées.
- **Tomes, intégrales ou hors-séries ?** : la répartition par type d'album, en trois catégories exclusives (réguliers, intégrales et hors-séries), une intégrale hors-série comptant parmi les hors-séries ([Page d'accueil](../../fonctionnel/page-accueil.md)).
- **Plutôt quel genre ?** : les genres et leur nombre d'albums ; un album peut relever de plusieurs genres.
- **Chez quels éditeurs ?** : les éditeurs et leur nombre d'éditions possédées.

Chaque album mène à sa fiche, et chaque genre à sa liste. Un éditeur dont le site web est connu, présenté seul ou dans le libellé d'une édition, mène à ce site, signalé comme un lien qui fait sortir de l'application ([Liens qui font sortir de l'application](../charte-graphique/liens-qui-font-sortir-de-l-application.md)), et n'est sinon pas un lien ([Structure de l'application](../../fonctionnel/structure-de-l-application.md)).
