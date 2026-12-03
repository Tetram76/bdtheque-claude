---
type: Choix d'implémentation
title: 'Déplacement d''une édition : mise en œuvre'
description: 'Déplacement d''une édition vers un autre album dans le domaine, l''API et le frontend : opération des deux albums, verrous, aperçu de la confirmation, dialogue de la fusion repris, adresse du dialogue, fin du déplacement ; à lire pour tout changement d''album d''une édition.'
applies_to:
  - 'src/Bdtheque.Contracts/Admin/EditionMove.cs'
  - 'src/Bdtheque.Frontend/Navigation/EditionMove.cs'
  - 'src/Bdtheque.Frontend/Components/Lists/EditionMoveDialog.razor'
  - 'src/Bdtheque.Frontend/Components/Lists/AlbumCandidates.cs'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-03T21:30:00Z }
---

# Déplacement d'une édition : mise en œuvre

Règles : [Déplacement d'une édition](../../fonctionnel/regles-metier/deplacement-d-une-edition.md).

- **Opération des deux albums** (`Album.MoveEdition`), seuls à voir les intentions que le déplacement concerne ([Intention d'acquisition : agrégat porté par l'album](../domaine/intention-d-acquisition-agregat-porte-par-l-album.md)) : l'édition passe à l'album de destination avec son identité, et avec son intention quand elle est visée ; la date de référence d'un montant est vérifiée sur l'album de destination avant toute modification ([Valeur d'une édition : mise en œuvre](../domaine/valeur-d-une-edition-mise-en-oeuvre.md)), si bien qu'un refus laisse les deux albums intacts. Ses visuels, son historique « À la une » et les recherches enregistrées qui la désignent la suivent sans être réécrits, comme dans la fusion de deux albums ([Fusion de deux fiches : mise en œuvre](fusion-des-fiches-mise-en-oeuvre.md)).
  - **Alternative écartée (album changé par l'enregistrement de la saisie de l'édition)** : la saisie ne verrouille que l'album de l'édition, quand l'album de destination, dont une intention peut être retirée, doit l'être aussi ; et la fiche de saisie ne propose pas le déplacement ([Déplacement d'une édition](../../fonctionnel/regles-metier/deplacement-d-une-edition.md), points d'entrée).
- **Intention retirée désignée par une seule règle du domaine** (`Album.PurchaseIntentsWithdrawnByMove`), que l'aperçu de la confirmation lit et que le déplacement applique, comme pour la fusion de deux éditions : l'écran n'en calcule rien.
- **Deux points d'accès de l'édition** ([Organisation de l'API](../api/organisation-de-l-api.md)) :
  - `GET /admin/editions/{id}/move?to={album}` : l'aperçu de la confirmation, lu dans un instantané cohérent, l'édition, les deux albums et leurs versions, si l'intention sur l'album entier de destination est retirée et si l'album de départ sort de la collection, sa dernière édition possédée le quittant.
  - `POST /admin/editions/{id}/move` : l'album de destination et les versions des deux albums que la confirmation a présentées. Les deux albums sont verrouillés dans l'ordre de leurs identifiants, leurs versions comparées dès le verrou, comme les deux fiches d'une fusion ([Concurrence d'accès](../persistance/concurrence-d-acces.md)) ; un album modifié depuis l'aperçu est une erreur fonctionnelle. L'album de l'édition est lu sans suivi avant les verrous, comme pour la fusion de deux éditions.
  - Un seul enregistrement : le journal consigne l'album de l'édition qui change et l'intention retirée ([Journal des modifications : mise en œuvre](../domaine/journal-des-modifications-mise-en-oeuvre.md)).
- **Choix de l'album par le dialogue de la fusion** (`MergeDialog`), que le dialogue du déplacement (`EditionMoveDialog`) paramètre : noms des paramètres de sa recherche et de son choix, critères de la page qu'il garde, sans le paramètre des fiches pressenties de la fusion, le déplacement n'ayant pas d'écran propre qui relèverait ce choix. Ses candidats, ceux de la recherche comme les albums pressentis, sont lus de la liste des albums de l'administration ([Fusion de deux fiches : mise en œuvre](fusion-des-fiches-mise-en-oeuvre.md), fiches pressenties), l'album de l'édition retiré ; chacun est présenté par le composant qui présente un album dans la liste des albums et dans le dialogue de leur fusion (`AlbumCandidates`), si bien que les trois ne peuvent pas diverger.
  - **Alternative écartée (dialogue propre au déplacement)** : une seconde écriture de la recherche, des fiches pressenties et de la présentation d'un candidat, qui divergeraient de celles de la fusion.
- **Dialogue porté par l'adresse de la page** d'où il est ouvert, rendue en statique ([Frontend : listes de l'administration](../socle/frontend/listes-de-l-administration.md)) : l'édition (`move`), la recherche de l'album (`moveQ`), puis l'album choisi (`moveTo`), dont l'adresse ouvre la confirmation à la même place. La confirmation est un formulaire `POST` qui renvoie les versions des deux albums présentées ; un refus ou un album modifié entre-temps est dit dans la confirmation.
- **Fin du déplacement dite par la page** : la liste des éditions y revient avec ses critères, placée sur l'édition ; la page des éditions d'un album mène à celle de l'album de destination, l'édition portée comme une fiche enregistrée. L'ouverture du dialogue et le déplacement fait sont relevés pour chacune des deux pages ([Relevé par le frontend](../mesure-audience/releve-par-le-frontend.md)).
