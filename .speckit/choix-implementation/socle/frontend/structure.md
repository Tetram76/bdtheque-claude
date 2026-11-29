---
type: Choix d'implémentation
title: 'Frontend : structure'
description: 'Pages de l''administration réservées par leur dossier, chemins des pages déclarés une fois, focus à l''arrivée sur une page, client unique de l''API ; à lire pour ajouter une page, un lien ou un appel à l''API.'
applies_to:
  - 'src/Bdtheque.Frontend/Api/**'
  - 'src/Bdtheque.Frontend/Navigation/**'
  - 'src/Bdtheque.Frontend/Components/Routes.razor'
generated: { by: claude-code/claude-opus-5-5, at: 2026-11-29T12:02:29Z }
---

# Frontend : structure

- **Pages de l'administration réservées en bloc** par leur dossier à l'administrateur authentifié ([Authentification](../../../contraintes-techniques/architecture-deploiement/authentification.md)) : une page ajoutée ne peut pas l'oublier.
- **Chemins des pages déclarés une fois**, pour tout lien et toute route. Une page pas encore réalisée a le chemin de la page « Pas encore implémenté » ([`suivi-implementation/`](../../../suivi-implementation/index.md), Phase 3) : le chantier qui la réalise lui donne le sien, et tous les liens suivent.
  - **Page de modification choisie d'après le type de la fiche, chaque type nommé** (dernières modifications de l'accueil de l'administration, [Contenu](../../../visuel/administration/contenu.md)), sans cas par défaut : une valeur qui ne nomme aucun type est refusée, et un test fixe la page de chaque type, si bien qu'un type ajouté sans sa page le fait échouer. Une fiche dont la page n'existe pas encore (recherche enregistrée) y est nommée avec son chemin, celui de « Pas encore implémenté » jusqu'à sa réalisation.
    - **Alternative écartée (cas par défaut vers « Pas encore implémenté »)** : les chantiers de la saisie d'une série et d'un éditeur n'y avaient pas reporté leur page, rien ne les y obligeant (#396).
- **Focus à l'arrivée sur une page** : sur le champ que la page marque `autofocus` (premier champ d'un formulaire, ex. l'identifiant de la connexion), sinon sur son titre, par le composant `FocusOnNavigate` de Blazor, sans interactivité ni script propre : le navigateur n'applique `autofocus` qu'au chargement d'un document, jamais au contenu qu'une navigation améliorée insère dans la page (un lien de l'application, la redirection vers la connexion qu'elle suit) ; `FocusOnNavigate` y pose le focus après chaque navigation vers une autre page, et laisse `autofocus` agir au chargement (source de Blazor, `FocusOnNavigate.ts`). Son sélecteur ne désigne le titre que dans une page sans champ marqué (`:has()`), `querySelector` rendant le premier élément de la page qui répond à l'une de ses parties, le titre précédant le formulaire.
  - **Champ marqué `autofocus` qui déclare `tabindex="0"`** : `FocusOnNavigate` rend focalisable l'élément qu'il vise, s'il ne déclare aucun `tabindex`, en lui donnant `-1`, ce qui convient à un titre mais retire un champ du parcours de la touche Tab (source de Blazor, `DomWrapper.ts`, `focusBySelector`) ; il ne le fait qu'après une navigation améliorée vers un autre chemin. La valeur `0` est la place qu'un champ a déjà dans le parcours, que Blazor ne remplace plus (constaté, #443 : l'identifiant de la connexion atteinte par un lien, et la ligne d'un genre ouverte depuis l'accueil de l'administration, sautés par la touche Tab).
    - **Alternative écartée (script qui pose le focus sur le champ, `FocusOnNavigate` réservé au titre)** : un script pour ce qu'un attribut du champ obtient.
  - **Alternative écartée (`autofocus` seul)** : la connexion, atteinte par un lien de l'application, recevait le focus sur son titre (constaté, #374).
  - **Alternative écartée (script qui pose le focus après une navigation améliorée)** : un script pour ce que Blazor offre déjà, et qui disputerait le focus à `FocusOnNavigate`.
- **Un client unique de l'API**, qui ajoute le secret interne. Tout appel qui n'aboutit pas lève une exception porteuse de ce que la présentation de l'erreur exige, et rien d'interne ; seule une réponse ProblemDetails d'une des trois catégories est prise pour ce qu'elle dit, tout autre échec est technique ([Erreurs métier, fonctionnelles et techniques](../../ecritures/erreurs-metier-fonctionnelles-et-techniques.md)).
  - **Alternative écartée (type résultat)** : comme pour le domaine, chaque appelant le propagerait, alors qu'un échec interrompt toujours l'action et n'appelle qu'une présentation.
