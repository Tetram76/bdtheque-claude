---
type: Choix d'implémentation
title: 'Écran de la recherche avancée : mise en œuvre'
description: 'Critères construits par un îlot interactif qui lit lui-même le schéma, adresse portant l''entité et les critères, résultats rendus statiquement, groupes, valeurs écrites à l''envoi, conditions sur les fiches liées, fiches désignées présentées par leur libellé.'
applies_to:
  - 'src/Bdtheque.Frontend/Search/**'
  - 'src/Bdtheque.Frontend/Components/Search/**'
  - 'src/Bdtheque.Frontend/Components/Pages/AdvancedSearch.razor'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-04T23:55:00Z }
---

# Écran de la recherche avancée : mise en œuvre

- **Page statique, critères en îlot interactif** : seule la construction des critères a besoin du serveur à chaque choix (les comparaisons d'une donnée, les valeurs d'une comparaison) ; elle est un composant interactif (`AdvancedSearchCriteria`), la page et ses résultats restent rendus côté serveur, comme toute page de la consultation.
  - **L'îlot lit lui-même le schéma** de la recherche (`GET /catalog/search/schema`) : les paramètres d'un composant interactif voyagent dans le message qui démarre son circuit, que le hub SignalR borne (32 Ko par défaut), et le schéma de toutes les entités le dépasse. Ses seuls paramètres sont l'entité et les critères de l'adresse.
    - **Alternative écartée (limite du hub relevée)** : la taille du schéma croît avec le modèle ; relever la limite repousserait le défaut sans l'éliminer, pour tous les circuits.
- **L'adresse porte la recherche** : `/advanced-search?entity=<entité>&criteria=<critères>&page=N`, les critères en JSON (`JsonSerializerOptions.Web`) encodé en base64url. « Rechercher » mène à cette adresse, que la page rend : une recherche se partage, se met en favori et revient par l'historique comme toute liste, et les critères présentés sont toujours ceux de l'adresse. Une adresse illisible revient à l'écran vierge.
- **Les critères recherchés sont ceux présentés** : la page relit les critères de l'adresse comme l'écran les construit (`CriteriaGroup`), avant de les rechercher ; ce qu'il ne construit pas (comparaison entre deux données, critère ou lien que le schéma ne décrit pas, lien sans le quantificateur de sa cardinalité, lien vers une seule fiche dont aucune condition n'est construite) n'est ni présenté ni recherché.
- **Groupes** : « toutes » est un groupe ET, « au moins une » un groupe OU, « aucune » le NON d'un groupe OU ; un NON ou un critère seul se relit comme un groupe de la racine.
- **Valeurs écrites à l'envoi**, dans la forme du contrat : un nombre entier en chiffres invariants, une date à sa précision (`aaaa`, `aaaa-mm`, `aaaa-mm-jj`), complétée ou tronquée quand la précision change. Une valeur incomplète ou invalide part vide : l'API la refuse comme valeur manquante, erreur métier présentée sous les critères ([Recherche avancée : mise en œuvre](recherche-avancee-mise-en-oeuvre.md), erreurs).
- **Condition sur une fiche liée, un nœud du brouillon** (`CriteriaLink`), d'où se déduit le contrat ([Recherche avancée](../../visuel/recherche-avancee/recherche-avancee.md)) :
  - vers **une seule fiche**, le lien et ce qu'elle teste :
    - fiches désignées : le lien porte un critère sur la fiche elle-même (`record`), écrit « est » ou « n'est pas » pour une seule fiche, « est l'un de » ou « n'est aucun de » sinon ;
    - « est renseigné » : le lien sans condition, « n'est pas renseigné » son NON, pour un lien facultatif (`IsOptional` du schéma) ;
    - bloc : le lien porte le groupe de ses conditions, dont le mode est celui du test.
  - vers **plusieurs fiches**, le lien, ses nombres et ses conditions, facultatifs : sans nombre, le lien « au moins un » ; avec, un lien « un nombre » par nombre, dans un groupe OU s'il y en a plusieurs ; chacun porte le groupe des conditions, ou aucune condition sans elles. À la relecture, un groupe OU de liens « un nombre » sur un même lien et de même condition redevient un seul bloc.
  - **Nombre de fiches liées borné par sa comparaison** : le champ du nombre a pour plus petite valeur (`min`) celle que la comparaison admet (`CriteriaLink.CountMinimum`), et se marque en erreur (`aria-invalid`) sous elle ; la validation du navigateur, que le formulaire des critères garde, empêche alors l'envoi et dit sur le champ la valeur attendue. Le refus de l'API reste pour une adresse que l'écran n'a pas construite.
    - **Alternative écartée (refus par l'API seule)** : l'utilisateur ne découvrirait son erreur qu'au moment de chercher, quand le champ peut l'empêcher à la saisie (décision de l'utilisateur, [Convivialité et efficacité](../../visuel/charte-graphique/convivialite-et-efficacite.md)).
  - **Choisir un lien dans la liste des données** remplace la condition par une condition sur ce lien ; la liste remplacée rend le focus à la nouvelle. Le bloc d'un lien vers plusieurs fiches commence vide (décision de l'utilisateur) ; celui d'un lien vers une seule fiche, par une condition sur la première donnée de la fiche liée ; une condition ajoutée, sur la première donnée de l'entité de son groupe, jamais la fiche elle-même, qui se choisit.
  - **Portée d'un groupe** : l'entité dont ses conditions comparent les données, et le chemin qui y mène depuis l'entité recherchée, qu'affiche son bloc ; la fiche elle-même est proposée au niveau de l'entité recherchée et dans les conditions d'un lien vers plusieurs fiches, une fiche au bout d'un lien vers une seule se désignant sur la ligne de son lien.
  - **Textes accordés** au nom du lien (genre), le nom de chaque lien dans les textes de l'écran, à la clé du schéma (`Link.{entité}.{clé}`).
- **Fiches désignées par leur libellé** : le contrat ne porte que leurs identifiants. À l'ouverture de l'écran, leurs libellés sont demandés à l'API (`POST /catalog/search/designations`) avec les seules conditions qui désignent des fiches, aux liens qui y mènent : une valeur encore manquante ailleurs dans les critères, que l'API refuserait, ne les empêche pas d'être présentés. Un album est libellé au format du paramétrage, une collection avec son éditeur, comme le sélecteur de fiches les propose ; une fiche choisie prend le libellé de sa proposition. Une fiche qui n'existe plus, que l'API ne libelle pas, n'est plus désignée : la recherche ne trouvait rien qu'elle désigne.
  - **Alternative écartée (critères de l'adresse envoyés tels quels)** : une valeur manquante, erreur métier présentée sous les critères, ferait échouer la demande des libellés et masquerait les critères à corriger.
- **Fuseau horaire** : celui du navigateur, paramètre de la requête, jamais des critères ; les résultats sont marqués pour le rendu local qui recharge la page une fois le fuseau connu.
- **Mesure d'audience** : l'écran, puis la recherche lancée et le changement de page, avec l'entité pour seul paramètre, jamais les critères ([Mesure d'audience](../../fonctionnel/mesure-audience.md)).
- **Résultats sans liste propre** (éditions, visuels, éditeurs, collections, genres, univers, contributions) : une fiche par ligne, par le composant que partage la recherche simple de la consultation (`RecordHits`).
