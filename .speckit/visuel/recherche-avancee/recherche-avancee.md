---
type: Référence visuelle
title: 'Recherche avancée'
description: 'Écran de la recherche avancée de la consultation : entrée du menu, entité recherchée, conditions en phrases du métier, groupes imbriqués, conditions sur les fiches liées et leur chemin, valeurs selon leur type, résultats présentés comme dans leur liste, erreurs, smartphone ; à lire pour tout écran de recherche avancée.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-04T11:30:00Z }
---

# Recherche avancée

Écran de la recherche avancée de la consultation ([Recherche avancée](../../fonctionnel/recherche-avancee/recherche-avancee.md)), accessible depuis toute page de la consultation par l'entrée **« Recherche avancée »**, la dernière de son menu ([Structure de l'application](../../fonctionnel/structure-de-l-application.md)). Maquettes : [Maquettes](maquettes.md). Présentation validée par l'utilisateur (#749, puis #750 pour les fiches liées).

Il se construit **en phrases du métier**, jamais en termes d'un langage de requête : l'écran se lit comme ce qu'il cherche (« Rechercher des albums », « Albums qui remplissent toutes les conditions suivantes », « Titre contient pirate »).

De haut en bas :

- **En-tête et menu** de la consultation, « Recherche avancée » étant l'entrée courante.
- **Titre** « Recherche avancée ».
- **Bloc « Critères »** :
  - **« Rechercher des [albums] »** : l'entité recherchée, choisie dans une liste, au pluriel et en minuscules, dans l'ordre des types de fiche ([Ordre des types de fiche](../../fonctionnel/presentation/ordre-des-types-de-fiche.md)) ([Entités recherchées](../../fonctionnel/recherche-avancee/entites-recherchees.md)). En changer commence une nouvelle recherche : les conditions d'une entité n'ont pas de sens pour une autre.
  - **Groupe racine** : « Albums qui remplissent [toutes | au moins une | aucune] des conditions suivantes » (« toutes les conditions suivantes »), la combinaison choisie dans une liste insérée dans la phrase ([Combinaison des critères](../../fonctionnel/recherche-avancee/combinaison-des-criteres.md)).
  - **Une condition par ligne** : la donnée, la comparaison, la ou les valeurs, puis une croix qui la retire. La donnée se choisit dans une liste en deux parties : **les données de l'entité**, nommées comme dans ses fiches, celles que toute entité porte (date de création, de dernière modification) en dernier ([Données interrogées](../../fonctionnel/recherche-avancee/donnees-interrogees.md)), puis ses **« Fiches liées »**, une entrée par lien, nommée comme la fiche liée (« Série », « Éditions », « Genres », « Genres propres à l'album ») ([Liens entre entités](../../fonctionnel/recherche-avancee/liens-entre-entites.md)). Pour l'entité recherchée seulement, la première donnée est **« la fiche elle-même »** (« Album (la fiche elle-même) »), qui désigne des fiches précises : dans un bloc, une fiche liée se désigne déjà sur la ligne de son lien, et une même chose ne se fait que d'une seule façon (décision de l'utilisateur, [Convivialité et efficacité](../charte-graphique/convivialite-et-efficacite.md)) ; la comparaison parmi celles de son type, accordées à elle (« est égale à » pour une date, « est égal à » pour un nombre) ([Comparaisons](../../fonctionnel/recherche-avancee/comparaisons.md)).
  - **Valeurs selon le type de la donnée** :
    - un **texte** dans un champ, suivi de la case **« Respecter majuscules et accents »**, propre à chaque condition ;
    - un **nombre** entier ;
    - une **date** à la précision choisie, **« à l'année »**, **« au mois »** ou **« au jour »**, jusqu'à celle où la donnée est connue (une année d'édition, à l'année seulement, sans choix) : l'année dans un champ, le mois dans une liste, le jour dans un sélecteur de date ;
    - un **état** ou un **oui/non** choisi dans une liste ; pour « est l'une de » et « n'est aucune de », que n'a pas un oui/non, les valeurs choisies en **étiquettes**, chacune retirée par sa croix, et une liste **« Ajouter »** des autres ;
    - deux valeurs reliées par **« et »** pour « est comprise entre » ; aucune pour « est renseignée » et « n'est pas renseignée ».
  - **Condition sur une fiche liée** (décision de l'utilisateur, #750) : c'est la **comparaison** qui dit ce que la condition teste.
    - **« est l'une de »**, **« n'est aucune de »** (« est », « n'est pas » pour une seule) **désignent des fiches** liées, choisies par le sélecteur de fiches et présentées en étiquettes, chacune retirée par sa croix, suivies de **« + Ajouter »** (« Série est l'une de [Les Veilleurs d'Ombrelune] [Capitaine Brume] »). Elles ne sont proposées que pour une fiche qui se choisit par son nom : une édition, un visuel, une contribution ou une intention d'acquisition ne les a pas.
    - **« remplit toutes les conditions »**, **« remplit au moins une condition »**, **« ne remplit aucune condition »** posent des **conditions sur les données de la fiche liée** : la ligne devient la tête d'un **bloc** qui les regroupe (« Éditions [au moins une] [remplit toutes les conditions] »).
    - Un **lien vers plusieurs fiches** a, entre la donnée et la comparaison, son **quantificateur**, choisi dans une liste : « au moins un(e) », « aucun(e) », « tous » ou « toutes », « un nombre », ce dernier suivi de la comparaison du nombre et du nombre (« Visuels [un nombre] [supérieur ou égal à] [3] [remplissent toutes les conditions] »). La comparaison s'accorde au quantificateur (« remplit », « remplissent »).
    - Le **bloc** d'une fiche liée a l'encadré d'un groupe imbriqué, teinté de même un niveau sur deux. Sa première ligne est son **chemin**, depuis l'entité recherchée, les étapes en couleur de lien séparées par « › » (« Chemin : Album › Éditions › Visuels ») : c'est lui qui met en évidence le chemin suivi. Suit sa tête, une condition comme les autres, retirée par sa croix, puis ses conditions, dont la liste des données est celle de la fiche liée, avec ses propres fiches liées : on choisit ainsi le chemin pas à pas, chaque lien choisi dans un bloc y imbriquant le bloc suivant. Sous ses conditions, « + Condition » et « + Groupe ». Retiré, il laisse la ligne de rétablissement d'un groupe.
    - Une condition sur un univers couvre ses sous-univers, sans aucune mention à l'écran ([Hiérarchie des univers](../../fonctionnel/regles-metier/hierarchie-des-univers.md)).
  - **Groupe imbriqué** : « [Au moins une] des conditions suivantes », dans un encadré bordé à gauche d'un filet de la couleur d'accent, **teinté un niveau sur deux** : un groupe de la racine est teinté, le groupe qu'il contient reprend le fond du bloc « Critères », celui que ce dernier contient est teinté à nouveau, et ainsi de suite, pour qu'une condition placée après un sous-groupe se lise sur le fond de son propre groupe (décision de l'utilisateur). Il est retiré par le lien **« Retirer le groupe »**, aligné à droite de sa première ligne : un lien, et non un bouton, qui se confondrait avec les listes et les boutons des critères, et sur la ligne de sa phrase, à l'écart des croix des conditions (décision de l'utilisateur). Un groupe ajouté sous « toutes » commence par « au moins une », la raison d'être d'un groupe imbriqué, et par une condition à remplir.
  - **Retrait rétablissable, sans confirmation** (décision de l'utilisateur) : un groupe retiré laisse à sa place la ligne « Groupe retiré (3 conditions) — **Rétablir** », qui le rétablit à sa place avec tout ce qu'il contient ; une condition retirée, « Condition retirée — **Rétablir** ». Seul le dernier retrait se rétablit : la ligne disparaît au retrait suivant, à tout autre changement des critères, et à la recherche.
  - Sous chaque groupe, **« + Condition »** et **« + Groupe »**.
  - **« Rechercher »**, bouton principal, et le lien **« Tout effacer »**, qui revient à l'écran vierge de la même entité.
  - Avant toute recherche, une première condition, sur la première donnée de l'entité, attend d'être remplie.
- **Bloc « Résultats »**, après une recherche :
  - leur nombre, « 3 albums », « 1 édition » ;
  - les fiches qui remplissent les critères, **présentées comme dans la consultation** : les albums, les séries, les auteurs et les intentions d'acquisition dans les lignes et colonnes de leur liste ; les autres entités une par ligne, leur nom en lien et ce qui les situe dessous (l'album d'une édition, l'éditeur d'une collection, l'auteur et le rôle d'une contribution) ; chacune menant où la consultation la mène ([Entités recherchées](../../fonctionnel/recherche-avancee/entites-recherchees.md)) ;
  - la pagination des listes, sous elles ;
  - sans résultat : « Aucune fiche ne remplit ces critères. » ;
  - une **valeur manquante** est une erreur métier, présentée dans ce bloc comme toute action refusée (« Un critère de la recherche n'a pas de valeur. »), les critères restant au-dessus, à corriger.
- **Les critères présentés sont ceux recherchés** : l'adresse de la page porte l'entité et les critères, que l'écran présente à nouveau au-dessus des résultats ; ce qu'il ne sait pas construire (une comparaison entre deux données, réservée à son chantier, #751) n'est ni présenté ni recherché.
- **Smartphone** : chaque condition sur plusieurs lignes, la donnée et sa croix, puis la comparaison, puis les valeurs ; la tête du bloc d'une fiche liée de même, la donnée et sa croix, puis le quantificateur, le nombre et la comparaison ; les résultats comme dans leur liste au smartphone.

## Déclinaison par thème

L'écran n'a aucune règle propre à un thème : il se construit sur les contrats des thèmes ([Thèmes](../../choix-implementation/socle/themes.md)), ses blocs étant ceux de toute page (cases de la planche, filets de la gazette, cartes de la couverture), ses champs, listes et boutons ceux des formulaires du thème, l'encadré d'un groupe imbriqué de la teinte d'imbrication et de la couleur d'accent du thème, un niveau sur deux, l'autre du fond du bloc.
