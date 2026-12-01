---
type: Choix d'implémentation
title: 'Frontend : en-têtes et navigation'
description: 'Recherche de l''en-tête, recherches de l''administration et de la consultation composées de celles des listes, menu de l''administration, lignes défilantes, pagination ; à lire pour un en-tête, un menu, une recherche ou une pagination.'
applies_to:
  - 'src/Bdtheque.Frontend/Components/Layout/**'
  - 'src/Bdtheque.Frontend/Components/Navigation/**'
  - 'src/Bdtheque.Frontend/Components/Pages/Admin/AdminSearch.razor*'
  - 'src/Bdtheque.Frontend/Components/Pages/ConsultationSearch.razor*'
  - 'src/Bdtheque.Frontend/wwwroot/scroll-row.js'
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T12:02:29Z }
---

# Frontend : en-têtes et navigation

- **La recherche de l'en-tête est une section Blazor**, qu'une page peut vider (écran d'une collection vide, [Collection vide](../../../visuel/dashboard/collection-vide.md)) : la dernière section rendue l'emporte (documentation d'ASP.NET Core, *Blazor sections*).
  - **Alternative écartée (paramètre de la mise en page)** : une page ne passe rien à sa mise en page, rendue avant elle, et ne sait qu'à l'exécution si la collection est vide.
- **Recherche d'une fiche à modifier, depuis l'en-tête de l'administration, composée des recherches des listes** ([En-tête et menu](../../../visuel/administration/en-tete-et-menu.md)) : sa page, statique, lit en même temps, pour chaque type de fiche, la première page de la liste de l'administration de ce type, recherchée sur le même texte ; la collection d'un éditeur et la recherche enregistrée, sans liste dans l'administration, par la liste de la consultation qui sert au choix d'une fiche. Une fiche y est trouvée, nommée et rangée comme sa liste la trouve, la nomme et la range ([Recherche](../../api/recherche.md), texte recherché), le nombre d'un type est celui de sa liste, vers laquelle la page mène pour les fiches qu'elle ne présente pas, et chaque fiche mène à sa page de modification par le même choix de chemin que les dernières modifications de l'accueil ([Structure](structure.md)). Les types n'ont pas besoin d'un instantané commun : chacun est présenté comme sa liste le présenterait.
  - **Alternative écartée (point d'accès de l'API propre à la recherche, qui réunit les types)** : une seconde écriture du texte recherché, de l'ordre et du nom de chaque type, qui divergerait de celle des listes au premier changement de l'une d'elles, pour épargner quelques requêtes internes à `frontend` et `api`, sans effet sensible sur quelques milliers de fiches.
- **Recherche simple de la consultation composée de même des recherches de ses listes** ([Structure de l'application](../../../fonctionnel/structure-de-l-application.md)) : chaque type de fiche est cherché par la liste de la consultation qui le lit, jamais par celle de l'administration, et présenté par les lignes de cette liste, écrites une fois pour la liste et la recherche ; un type sans liste dans la consultation (éditeur, collection, édition, genre, univers) n'est présenté que par son entrée, qui mène où la consultation le mène ([Entités recherchées](../../../fonctionnel/recherche-avancee/entites-recherchees.md)). Une édition visée par une intention d'acquisition n'y figure que comme cette intention.
  - **Alternative écartée (lignes de chaque type récrites par la page de la recherche)** : une seconde présentation des albums, des séries, des auteurs et des intentions, qui divergerait de celle des listes au premier changement de l'une.
- **Nombres de fiches du menu de l'administration lus une fois par requête** ; sans eux, le menu mène partout de même.
- **Ordre des types de fiche de l'administration écrit une fois**, par le plan de l'administration, que présente son menu et que suivent les cartes de son accueil ([En-tête et menu](../../../visuel/administration/en-tete-et-menu.md), décision de l'utilisateur, #477) : une carte dont la liste n'est pas au plan n'y aurait pas de place, ce que le plan refuse.
  - **Alternative écartée (ordre écrit dans chaque composant)** : c'est ainsi que l'accueil et le menu avaient divergé, les éditions avant les séries sur l'un, après elles sur l'autre (contrôle de cohérence, #477).
- **Lignes défilantes** (menu de la consultation, navigation par initiale), sans retour à la ligne : un script ne montre un chevron que s'il reste des entrées hors de vue, d'après les largeurs qu'il observe, et centre la ligne sur son entrée courante, de nouveau à la **fin du premier chargement de polices**, qui change la largeur des entrées, jamais sur la promesse des polices, parfois déjà résolue avant que la police du texte soit demandée (CSS Font Loading). Les chevrons sont réservés à la souris, le clavier atteignant chaque entrée.
- **Pagination de largeur à peu près constante** : toutes les pages jusqu'à sept, sinon les extrémités et le voisinage de la page courante.
- **Entrée du menu courante sur les pages de sa section** avant que sa propre page existe (la fiche d'un album sous « Albums », dont la liste reste à réaliser) : l'entrée garde le lien « Pas encore implémenté » et connaît le chemin que sa page aura.
