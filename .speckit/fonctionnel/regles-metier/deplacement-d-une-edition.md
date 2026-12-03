---
type: Règle métier
title: 'Déplacement d''une édition'
description: 'Déplacement d''une édition, possédée ou visée, vers un autre album, hors de toute fusion : points d''entrée, choix de l''album, intentions d''acquisition, confirmation, journal ; à lire pour tout changement d''album d''une édition.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-03T19:55:00Z }
---

# Déplacement d'une édition

Une édition peut être **déplacée** d'un album à un autre, en dehors de toute fusion (exigence de l'utilisateur, #667) : deux exemplaires d'origines différentes, saisis sur deux albums qui sont le même album saisi deux fois, n'ont pas à être fusionnés pour que leur album le soit. La fusion de deux albums et celle de deux éditions ([Fusion de deux fiches](fusion-des-fiches.md)) restent ce qu'elles sont.

## Points d'entrée

Le déplacement est une action, proposée par l'entrée **« Déplacer vers un autre album… »** du menu « ⋯ » d'une édition (décision de l'utilisateur, #667) :

- sur la page des éditions et intentions d'acquisition de son album ([`editions-album/`](../../visuel/editions-album/index.md)), pour une édition comme pour une intention sur une édition, l'édition visée partant avec son intention ([Intention d'acquisition](intention-d-acquisition.md), édition non possédée indissociable) ;
- dans la liste des éditions de l'administration ([Liste par liste](../../visuel/listes/liste-par-liste.md)).

La fiche de saisie d'une édition ne le propose pas : on y modifie l'édition, les actions qui la suppriment, la convertissent ou retirent son intention se faisant depuis ces pages ([Contenu](../../visuel/saisie-edition/contenu.md)).

## Choix de l'album de destination

L'album de destination se choisit comme l'autre album d'une fusion, par le même dialogue ([Contenu](../../visuel/liste-albums/contenu.md), fusion) : retrouvé par une recherche sur son titre ou sur celui de sa série, chaque candidat avec son libellé, ses auteurs, sa date de première publication et ses éditions, et, dès l'ouverture, les **albums pressentis**, ceux qui ressemblent à l'album de l'édition ([Fusion de deux fiches](fusion-des-fiches.md#fiches-pressenties)), proposés d'office, le premier coché (décision de l'utilisateur, #667). L'album de l'édition n'est jamais proposé.

## Intentions d'acquisition

Les contraintes des intentions ([Intention d'acquisition](intention-d-acquisition.md)) valent pour les deux albums, une fois l'édition déplacée :

- **Édition visée** : elle part avec son intention, qui la vise toujours ; l'une ne va pas sans l'autre.
- **Intention sur l'album entier de destination** : elle n'est plus possible dès que l'édition y arrive, possédée ou visée ; elle est **retirée** par le déplacement, comme par la fusion de deux albums, et l'utilisateur en est prévenu avant de déplacer l'édition : la confirmation met ce retrait en évidence (décision de l'utilisateur, #667).

## Album de départ

L'album de départ reste tel quel, même sans plus aucune édition : le déplacement ne le supprime pas, ni ne propose de le supprimer, ce qui se fait au besoin depuis la liste des albums. Si l'édition déplacée était sa dernière édition possédée, la confirmation signale qu'il sort de la collection, comme pour la suppression de cette édition ([Suppression des entités](suppression-des-entites.md)) (décision de l'utilisateur, #667).

## Confirmation

Le déplacement se confirme toujours, dans le dialogue où l'album de destination a été choisi, même quand il n'a pas d'autre effet (décision de l'utilisateur, #667) :

- **une phrase**, au futur, qui dit le déplacement en nommant l'édition, ou l'intention pour une édition visée, et les deux albums ([Noms cités dans un message](../presentation/noms-cites-dans-un-message.md)) ;
- **une ligne par conséquence**, seulement quand il y en a une : l'album de départ qui sort de la collection ; puis l'intention sur l'album entier retirée, mise en évidence comme une suppression ([Fusion de deux fiches](fusion-des-fiches.md), suppressions d'information mises en évidence) ;
- le bouton **« Déplacer l'édition »**, ou **« Déplacer l'intention »**, et « Annuler ».

Le déplacement ne s'annonce pas comme définitif : un autre déplacement le défait. Seul le retrait d'une intention l'est, ce que sa mise en évidence suffit à dire.

L'intention retirée se dit comme dans la confirmation d'une fusion ([Fusion de deux fiches](../../visuel/fusion/fusion-de-deux-fiches.md), confirmation) : sous « Sera supprimé : », précédé du signe d'alerte, avec sa raison.

Exemple : « L'édition « Casterman · 1989 » passera de l'album « Le Lotus bleu » à l'album « Tintin – Le Lotus bleu ». », « L'album « Le Lotus bleu » sortira de la collection. », puis « Sera supprimé : − l'intention d'acquisition de l'album « Tintin – Le Lotus bleu » : l'album aura des éditions ».

## Fin du déplacement

La fin d'un déplacement se comporte comme celle d'une fusion ([Fusion de deux fiches](../../visuel/fusion/fusion-de-deux-fiches.md), fin de la fusion), l'édition déplacée tenant lieu de fiche enregistrée (décision de l'utilisateur, #667) :

- **depuis la liste des éditions**, le déplacement ramène à la liste avec ses critères, placée sur l'édition, dont la ligne est signalée ([Principes communs](../../visuel/listes/principes-communs.md), fiche enregistrée) ;
- **depuis la page des éditions et intentions d'acquisition d'un album**, il mène à la page de l'album de destination, qui présente désormais l'édition, sa ligne signalée, celle de l'édition ou de son intention ([Contenu](../../visuel/editions-album/contenu.md), retour d'une saisie) ;
- **annulé**, il ramène à la page d'où il a été ouvert, sans rien signaler.

## Journal

Le journal des modifications consigne le déplacement comme toute écriture ([Entrée du journal des modifications](../../modele-metier/entree-du-journal-des-modifications.md)) : l'album de l'édition qui change, et l'intention retirée.
