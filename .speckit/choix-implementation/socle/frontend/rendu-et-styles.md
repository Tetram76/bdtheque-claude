---
type: Choix d'implémentation
title: 'Frontend : rendu et styles'
description: 'Blazor rendu côté serveur, statique par défaut, JavaScript réservé à ce que seul le navigateur sait faire, CSS sans framework, balisage du code C# seul dans son propre membre, ancrage du défilement désactivé ; à lire pour tout écran.'
applies_to:
  - 'src/Bdtheque.Frontend/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T00:34:02Z }
---

# Frontend : rendu et styles

- **Blazor, rendu côté serveur**, dans `frontend` : seule famille compatible avec l'architecture imposée, où le navigateur ne dialogue qu'avec `frontend` et `api` n'est jamais exposée ; même langage et mêmes contrats que l'API, sans chaîne d'outillage JavaScript.
  - **Alternative écartée (Blazor WebAssembly, SPA JavaScript)** : le navigateur appellerait l'API, qu'il faudrait exposer ou relayer appel par appel ; un second langage pour une SPA ; un téléchargement initial lourd sur smartphone pour WebAssembly.
  - **Alternative écartée (Razor Pages / MVC)** : compatible, mais sans composants réutilisables ni interactivité ponctuelle sans JavaScript.
- **Rendu statique par défaut**, l'interactivité réservée aux composants qui en ont besoin : la consultation, en lecture et sur smartphone ([Compatibilité multi-supports](../../../contraintes-techniques/architecture-deploiement/compatibilite-multi-supports.md)), n'a pas besoin d'une connexion SignalR par visiteur, coûteuse en mémoire sur le NAS et coupée à chaque changement de réseau mobile ; et ASP.NET Core réserve au rendu statique les pages qui écrivent des cookies (connexion, [Authentification : mise en œuvre](../transverse/authentification-mise-en-oeuvre.md)).
  - **Alternative écartée (interactivité globale)** : une connexion permanente par visiteur pour des pages surtout statiques, et une exclusion à gérer pour chaque page à cookie.
- **JavaScript réservé à ce que seul le navigateur sait faire**, et que ni le rendu du serveur ni une feuille de style n'atteignent : une API du navigateur (dialogue modal, fuseau horaire, écran tactile, défilement vers un élément), une mesure de la mise en page (largeurs, fin du chargement des polices), l'action d'une touche que Blazor ne sait pas retenir seule, le dessin tiré au hasard d'un thème. Un script est court, écrit à la main, sans dépendance ni outil de construction, et ne porte ni règle métier ni donnée de l'application : ce que l'application sait et décide reste en C#. Chaque script a sa raison dans le concept de ce qu'il sert ; ce que le HTML et le CSS du navigateur offrent se passe de script (menus en *popover*, divulgation `<details>`).
  - **Alternative écartée (aucun script, tout par l'interactivité de Blazor)** : Blazor n'offre pas ces API du navigateur et ne les atteint que par l'interopérabilité JavaScript, qui demande le même script ; l'interactivité y ajouterait le coût d'une connexion par visiteur, qu'écarte le rendu statique par défaut.
- **Aucun framework CSS** : CSS natif, propriétés personnalisées qui portent les contrats du thème de base ([Thème de base](../../../visuel/charte-graphique/theme-de-base.md)), isolation CSS par composant, mise en page *mobile-first*.
  - **Alternative écartée (Bootstrap)** : son apparence, que l'exigence de rendu exclut ([Design et charte graphique](../../../fonctionnel/design-et-charte-graphique.md)), devrait être neutralisée règle par règle par chaque thème, devenu une surcharge de Bootstrap plutôt qu'une variante du thème de base.
  - **Alternative écartée (MudBlazor ou toute bibliothèque de composants)** : une apparence propre tout aussi présente, et des composants qui exigent l'interactivité.

- **Balisage écrit dans le code C# d'un composant, seul dans son propre membre** (`RenderFragment Nom(…) =>`, puis le balisage pour toute expression) : une condition, un choix ou un argument appelle ce membre, au lieu de contenir le balisage. Le compilateur Razor place la fin d'une instruction qui en contient d'après la longueur du code qu'il génère, et non d'après la source : la couverture compte alors des lignes sans code, parfois au-delà de la fin du fichier, que SonarQube Cloud refuse avec un avertissement. Un test le vérifie sur tous les composants.
  - **Alternative écartée (réglage de la collecte ou de l'analyse)** : ni l'une ni l'autre ne corrige des lignes que le compilateur a déjà mal placées dans les symboles.
- **Ancrage du défilement désactivé** (`overflow-anchor`) : une navigation améliorée donne un instant à chaque élément les attributs de la page reçue, sans ceux qu'un script a posés (forme d'une bulle, noms repliés d'un rôle) ; le navigateur, ancrant le défilement sur cet instant, déplaçait la page sous le visiteur une fois les attributs reposés (constaté sur la visionneuse d'une fiche). Une page rendue par le serveur arrive entière, ses couvertures dans une place réservée : rien ne grandit ensuite au-dessus du visiteur, que l'ancrage compenserait.
