---
title: 'Recherche simple et avancée'
description: 'Cette page explique comment `api` cherche des fiches, par le texte et les filtres des listes ou par les critères combinés de la recherche avancée, et comment une recherche enregistrée est conservée puis rejouée ; à lire pour toucher à une liste, à un critère, au schéma de la recherche avancée ou à une recherche enregistrée.'
code:
  - 'src/Bdtheque.Api/Endpoints/CatalogFilters.cs'
  - 'src/Bdtheque.Api/Endpoints/CatalogExpressions.cs'
  - 'src/Bdtheque.Api/Endpoints/UniverseTree.cs'
  - 'src/Bdtheque.Api/Search/**'
  - 'src/Bdtheque.Contracts/Search/**'
  - 'src/Bdtheque.Api/Endpoints/AdvancedSearchEndpoints.cs'
  - 'src/Bdtheque.Api/Endpoints/SavedSearchEndpoints.cs'
---

# Recherche simple et avancée

`api` propose deux façons de chercher des fiches. La première est celle des listes : l'utilisateur tape un texte et choisit quelques filtres, et la liste se réduit aux fiches qui y répondent. La seconde est la recherche avancée, qui accepte n'importe quelle combinaison de critères sur les données d'une entité et sur celles des fiches qui lui sont liées ; une recherche avancée peut être enregistrée sous un nom, puis rejouée plus tard avec d'autres valeurs. Dans les deux cas, la recherche est traduite en une requête EF Core que PostgreSQL exécute : aucune fiche n'est chargée en mémoire pour être filtrée. Les raisons de ces choix et les règles qu'ils appliquent sont dans [Recherche](../../../.speckit/choix-implementation/api/recherche.md), [Recherche avancée : mise en œuvre](../../../.speckit/choix-implementation/recherche-avancee/recherche-avancee-mise-en-oeuvre.md) et [Recherches enregistrées : mise en œuvre](../../../.speckit/choix-implementation/recherche-avancee/recherches-enregistrees-mise-en-oeuvre.md).

## Recherche des listes

Le texte saisi dans une liste est recherché **par inclusion** : une fiche répond s'il apparaît n'importe où dans ce qui l'identifie dans sa liste, c'est-à-dire son titre ou son nom, le nom d'un auteur, dans un ordre comme dans l'autre, ou encore la série d'un album. La comparaison ignore la casse et les accents, parce que la requête applique une collation qui les ignore à l'expression comparée, et non à la colonne elle-même ; aucun index n'est dédié à cette recherche. Elle ignore aussi les variantes typographiques d'une apostrophe, d'une espace ou d'un tiret, que porte souvent un texte collé depuis une application bureautique : « L’Étoile », avec son apostrophe typographique, et « L'Étoile » se retrouvent l'un l'autre. [`SearchText`](../../../src/Bdtheque.Contracts/Search/SearchText.cs) en tient la liste et remplace chaque variante par le caractère qu'elle représente dans le texte cherché ; dans la requête, la fonction `translate` de PostgreSQL, que déclare [`DatabaseFunctions`](../../../src/Bdtheque.Infrastructure/DatabaseFunctions.cs), fait le même remplacement sur la valeur enregistrée, sans rien réécrire en base. Elle compare des caractères et non des textes, si bien que PostgreSQL l'accepte aussi sur une colonne à collation non déterministe, où il refuse `replace`. Une édition se cherche aussi par son ISBN, dont les séparateurs, espaces et tirets de toutes sortes, sont retirés aussi bien du texte saisi que de la valeur enregistrée, si bien que « 978-2-… » et « 9782… » se retrouvent.

Les filtres d'une liste se combinent entre eux, et chacun restreint le résultat des autres : ce sont des **filtres croisés**. Ceux qui valent pour plusieurs listes sont écrits une fois dans [`CatalogFilters`](../../../src/Bdtheque.Api/Endpoints/CatalogFilters.cs), les autres dans les filtres propres à chaque entité (`AlbumFilters`, `SeriesFilters`, `EditionFilters`). Un filtre sur un univers retient aussi les fiches rattachées à ses sous-univers : [`UniverseTree`](../../../src/Bdtheque.Api/Endpoints/UniverseTree.cs) charge pour cela la table des univers en entier, qui reste petite, et calcule la descendance en mémoire. Un filtre qui désigne une fiche inexistante donne simplement une liste vide. Les deux listes des albums, celle de la consultation et celle de l'administration, partagent tous leurs filtres, y compris celui de la possession, par lequel la liste de la consultation se limite à la collection. Les deux listes des séries partagent de même leurs filtres ; seule celle de la consultation propose la possession, qui retient une série dès qu'elle contient un album dans l'état choisi, calculé par la même expression que l'état d'un album : une série qui a des albums de plusieurs états figure sous chacun d'eux, et une série sans album sous aucun. La liste des auteurs de la consultation n'a pas d'autre filtre que la possession, qui retient de même un auteur dès que l'un des albums sur lesquels il est crédité est dans l'état choisi.

La plupart des listes proposent aussi la **navigation par initiale**, qui ne garde que les fiches rangées sous une lettre, sous `#` pour un chiffre ou sous `@` pour tout autre caractère ; son paramètre d'adresse est `entry`. Cette entrée n'est jamais calculée par la requête : le domaine la calcule à chaque écriture, avec [`NavigationEntryCalculator`](../../../src/Bdtheque.Domain/Common/NavigationEntryCalculator.cs), depuis la clé de tri d'une série, d'un album ou d'un auteur, ou depuis le nom d'un éditeur et le libellé d'un genre, et la stocke dans une colonne indexée avec ce qui ordonne la liste. Une édition et une intention d'acquisition n'ont pas d'entrée propre : elles sont rangées sous celle de leur album, que la méthode `WhereAlbumEntry` de `CatalogExpressions` lit à la requête, comme pour la liste des albums, un album sans titre prenant l'entrée de sa série. La liste publique des intentions d'acquisition retient les intentions dont l'album répond aux critères de la liste des albums, possession exceptée : elle applique aux albums les mêmes filtres, puis garde les intentions de ceux qu'ils retiennent. Une intention est aussi trouvée par l'ISBN de l'édition qu'elle vise, ses séparateurs ignorés comme pour les éditions, à condition que son album réponde aux autres critères ; la liste des intentions de l'administration la trouve de même : une édition visée, que l'application présente toujours comme son intention, reste ainsi trouvable. Une entrée qui n'est pas l'une de ces vingt-huit valeurs est une erreur technique, puisque c'est le frontend qui construit la navigation.

Les listes qui proposent cette navigation sont rangées dans l'ordre de ses entrées : `#` d'abord, puis les lettres de A à Z, puis `@`. L'ordre alphabétique seul ne suffirait pas, car il place la ponctuation avant les chiffres et les autres alphabets après Z, si bien que les fiches rangées sous `@` se trouveraient en partie en tête de liste et en partie à la fin. La méthode `OrderByEntry` de `CatalogExpressions` trie donc d'abord sur le rang de l'entrée stockée (`#`, une lettre, `@`), puis la requête trie sur la clé de tri, le nom ou le libellé, qui ordonne les lettres entre elles. L'ordre des albums, que suivent aussi les éditions et les intentions d'acquisition, commence de la même façon, et les résultats de la recherche avancée suivent le même ordre que les listes. La place d'une fiche dans sa liste de l'administration, que demande le retour à la liste après son enregistrement (`/admin/{liste}/{id}/list-position`), suit cet ordre elle aussi : [`ListPositions`](../../../src/Bdtheque.Api/Endpoints/ListPositions.cs) lit, dans un même instantané, l'entrée de la fiche puis les identifiants de la liste par la requête même de celle-ci, sous cette entrée ou entière, et en déduit la page qui la montre. La liste des ISBN à vérifier fait exception : le chiffre de contrôle n'étant vérifié qu'en mémoire, ses identifiants sont lus dans l'ordre de la liste des éditions, puis filtrés en mémoire avant que la même classe en déduise la page. Une fiche que la liste ne présente pas, comme une édition visée par une intention dans la liste des éditions ou une édition dont l'ISBN est devenu cohérent, est alors introuvable, et la liste est présentée telle qu'elle a été demandée.

Plusieurs expressions reviennent dans de nombreuses requêtes : le libellé d'un album, son appartenance à la collection, ses contributions ou l'ordre des albums d'une série. [`CatalogExpressions`](../../../src/Bdtheque.Api/Endpoints/CatalogExpressions.cs) les écrit une seule fois sous forme d'arbres d'expression, et la méthode `Expand` les insère dans chaque requête qui s'en sert. EF Core voit ainsi une seule expression, qu'il traduit entièrement en SQL, au lieu d'un appel de méthode qu'il ne saurait pas traduire. L'état d'un album au regard de la collection (possédé, visé par une intention d'acquisition, ou seulement catalogué) en est un exemple : la même expression le calcule pour toute lecture qui le présente, le compte ou le filtre, dans l'administration comme dans la consultation (listes et leurs filtres, décomptes de l'accueil, saisie d'un album, cartes d'album et fiche d'un album, critère de la recherche avancée), si bien que le frontend le présente sans jamais le calculer. La couverture d'un album en est un autre : elle est prise parmi les éditions que présente le contexte, et l'expression la choisit parmi les éditions qu'on lui donne. La fiche d'un album et ses cartes lui donnent toutes ses éditions, et la liste des albums de la consultation, filtrée sur les albums possédés, ses seules éditions possédées ; la pile de couvertures d'une série, dans la liste des séries filtrée sur les séries possédées, est faite de même des couvertures des seules éditions possédées de ses albums.

## Recherche avancée

### Les critères, un arbre

Un client décrit sa recherche par un **arbre des critères**, envoyé en JSON et défini dans les contrats par [`SearchCondition`](../../../src/Bdtheque.Contracts/Search/SearchCondition.cs). Chaque nœud de l'arbre est d'une des sortes suivantes, que distingue la propriété `kind` du JSON :

- un **groupe** réunit plusieurs conditions par ET ou par OU ;
- un **NON** retient les fiches que sa condition n'établit pas ;
- un **critère** compare une donnée de l'entité à une ou plusieurs valeurs, par exemple « la date de première publication est comprise entre 1990 et 1999 » ;
- une **comparaison entre deux données** confronte deux données de même type, de la même fiche ou d'une fiche liée ;
- un **lien** passe aux fiches liées par une relation du modèle, par exemple des albums à leurs éditions, et porte la condition que ces fiches doivent remplir. Quand la relation mène à plusieurs fiches, un **quantificateur** précise combien d'entre elles doivent la remplir : au moins une, ou un nombre comparé à une valeur. Plusieurs nombres, dont un seul suffit, s'écrivent en un groupe OU de liens de même condition.

Toutes les valeurs sont écrites en texte, selon le type de la donnée : un nombre en chiffres décimaux, une date sous la forme `aaaa`, `aaaa-MM` ou `aaaa-MM-jj` selon la précision voulue, une fiche par son identifiant. Une donnée absente ne satisfait aucune comparaison, sauf « n'est pas renseignée ».

Le schéma suivant, tracé à la main, illustre la structure d'un tel arbre sur un exemple : comment des groupes, des liens et des critères s'emboîtent-ils pour exprimer « albums publiés avant 1980 dont au moins une édition est dans la collection et n'a pas d'ISBN » ?

```mermaid
flowchart TD
    group["Groupe ET"]
    criterion["Critère sur l'album :<br/>date de première publication<br/>antérieure à 1980"]
    link["Lien vers les éditions de l'album,<br/>quantificateur « au moins une »"]
    inner["Groupe ET,<br/>appliqué à chaque édition"]
    owned["Critère sur l'édition :<br/>dans la collection"]
    isbn["Critère sur l'édition :<br/>ISBN non renseigné"]

    group --> criterion
    group --> link
    link --> inner
    inner --> owned
    inner --> isbn
```

### Le schéma de la recherche, par entité

Les données et les liens qu'un arbre peut citer sont déclarés une seule fois, entité par entité, dans [`AdvancedSearchSchema`](../../../src/Bdtheque.Api/Search/AdvancedSearchSchema.cs), sous la forme d'une [`SearchEntityDefinition`](../../../src/Bdtheque.Api/Search/SearchEntityDefinition.cs) par entité. Chaque donnée et chaque lien y ont une clé, que l'arbre emploie pour les désigner. Cette déclaration unique sert à deux choses : elle produit la description que les clients lisent pour construire leurs critères, servie par `GET /catalog/search/schema` sous la forme d'un [`SearchSchema`](../../../src/Bdtheque.Contracts/Search/SearchSchema.cs), et elle porte la traduction de chaque donnée et de chaque lien en expression EF Core. Comme les recherches enregistrées conservent ces clés dans leurs critères, une clé n'est jamais renommée. La description d'un lien dit aussi s'il mène à plusieurs fiches, que le client doit alors compter par un quantificateur, et, quand il mène à une seule fiche, si cette fiche peut manquer (`IsOptional`) : le client ne propose de tester la présence d'une fiche liée que dans ce cas.

Les critères ne désignent une fiche précise, comme une série ou un genre, que par son identifiant. Un client qui veut les présenter demande donc les libellés de ces fiches par `POST /catalog/search/designations`, avec l'entité et les critères : [`SearchDesignationLabels`](../../../src/Bdtheque.Api/Search/SearchDesignationLabels.cs) vérifie d'abord que le schéma décrit ces critères, relève les fiches qu'ils désignent par la même lecture que les recherches enregistrées (`SearchDesignations`, ci-dessous), puis renvoie pour chacune ce dont son libellé se construit, sous la forme qu'emploie aussi le journal des modifications. Une fiche qui n'existe plus est simplement omise de la réponse.

La plupart des données du schéma lisent une colonne, mais certaines sont déduites par la requête. C'est le cas de la **possession**, clé `possession` : celle d'un album prend l'un des trois états d'[`AlbumCollectionState`](../../../src/Bdtheque.Contracts/Admin/AlbumList.cs), possédé, visé par une intention d'acquisition ou seulement catalogué, calculé par l'expression partagée qui donne son état aux listes ; celle d'une édition prend l'un des deux états d'[`EditionCollectionState`](../../../src/Bdtheque.Contracts/Search/EditionCollectionState.cs), possédée ou visée par une intention, dont les noms sont ceux des états d'un album. Ces états n'existant que dans les contrats, sans énumération du domaine qui leur corresponde, le schéma les déclare par la forme de la méthode `Enumeration` qui ne prend que le type des contrats. Les autres entités, une série ou un auteur par exemple, n'ont pas de possession propre : une recherche les retient par le lien qui mène à leurs albums, avec le quantificateur « au moins une », quand elles contiennent des albums dans l'état choisi.

### Traduction et exécution

Une recherche s'exécute par `POST /catalog/search/{entité}`, l'arbre des critères dans le corps de la requête. Le paramètre d'adresse du fuseau horaire indique, par un nom IANA comme `Europe/Paris`, le fuseau dans lequel interpréter les dates ; [`SearchTimeZones`](../../../src/Bdtheque.Api/Search/SearchTimeZones.cs) le résout. Les résultats sont les entrées de la liste de consultation de l'entité, dans son ordre habituel, et sont paginés.

Le schéma suivant, tracé à la main d'après le code, répond à une seule question : dans quel ordre `api` traite-t-il une requête de recherche avancée, de sa réception à la page de résultats ?

```mermaid
sequenceDiagram
    autonumber
    participant client as Client de l'API
    participant endpoint as Endpoint de recherche
    participant translator as Traducteur des critères
    participant db as PostgreSQL

    client->>endpoint: POST /catalog/search/{entité},<br/>arbre des critères et fuseau
    opt critères qui suivent la hiérarchie des univers
        endpoint->>db: ouverture d'un instantané,<br/>lecture de la profondeur des univers
    end
    endpoint->>translator: arbre, définition de l'entité,<br/>profondeur et fuseau
    translator-->>endpoint: prédicat EF Core
    endpoint->>db: requête filtrée, ordonnée, paginée
    db-->>endpoint: entrées de la page
    endpoint-->>client: page de résultats
```

La traduction est le cœur du mécanisme. [`SearchTranslator`](../../../src/Bdtheque.Api/Search/SearchTranslator.cs) parcourt l'arbre et construit un **prédicat EF Core**, c'est-à-dire une expression `Expression<Func<T, bool>>` qui dit si une fiche répond, et qu'EF Core sait traduire en clause `WHERE`. Chaque critère est traduit par la [`SearchField`](../../../src/Bdtheque.Api/Search/SearchFields.cs) de sa donnée, dont il existe une variante par type (texte, nombre, date, montant, énumération…), et chaque lien par sa [`SearchLinkDefinition`](../../../src/Bdtheque.Api/Search/SearchLinks.cs), qui produit un sous-prédicat sur les fiches liées et lui applique le quantificateur. [`SearchScope`](../../../src/Bdtheque.Api/Search/SearchLinks.cs) transporte pendant le parcours ce dont la traduction a besoin, notamment la profondeur de la hiérarchie des univers et le fuseau horaire, et [`SearchValues`](../../../src/Bdtheque.Api/Search/SearchValues.cs) lit les valeurs écrites en texte.

Quelques règles de traduction méritent d'être connues :

- Les valeurs des critères ne sont jamais écrites dans le SQL : elles y entrent comme paramètres. Deux recherches de même forme, qui ne diffèrent que par leurs valeurs, produisent donc la même requête, qu'EF Core ne compile qu'une fois et garde en cache, et aucune valeur ne peut altérer le SQL.
- Un texte est comparé avec la collation qui ignore la casse et les accents, sauf si le critère demande de les respecter ; la requête utilise alors la collation française. Dans les deux cas, la collation est écrite explicitement dans la requête, et les variantes typographiques d'un caractère sont ignorées comme dans les listes, de part et d'autre, y compris quand deux données sont comparées entre elles.
- Une date est comparée comme une période : « 1985 » couvre toute l'année. Une donnée qui porte une date et une heure est d'abord ramenée à son jour dans le fuseau de la requête.
- Un critère sur un univers retient aussi ses descendants. Comme une requête SQL ne peut pas parcourir une hiérarchie de profondeur inconnue sans requête récursive, la traduction déroule la relation d'ancêtre sur autant de niveaux que la hiérarchie en compte. Cette profondeur est lue dans le même instantané, de niveau `REPEATABLE READ`, que les résultats : un univers déplacé plus bas entre les deux lectures ne peut donc pas échapper à la recherche.

Une valeur vide dans un critère est refusée comme une erreur métier, que l'utilisateur peut corriger. Il en va de même d'un nombre de fiches liées qui revient à « au moins une », par exemple « supérieur ou égal à 1 », que ce quantificateur dit déjà, ou à « aucune », par exemple « égal à 0 » ou « inférieur à 1 », que dit le NON d'un lien « au moins une » : un tel nombre est refusé par la règle `AdvancedSearch.CountSaysNone`. [`SearchTranslator`](../../../src/Bdtheque.Api/Search/SearchTranslator.cs) le reconnaît en évaluant la comparaison du nombre sur zéro, puis sur 1, sur chaque valeur et les nombres qui l'encadrent, et au-delà de la plus grande : une comparaison de nombres ne change qu'à ses valeurs, si bien que ces quelques points suffisent, quelle que soit la grandeur des valeurs, qu'aucun champ ne borne. L'écran ne laisse pas saisir un tel nombre : le champ a pour plus petite valeur celle que sa comparaison admet (`LinkCount.Minimum`), et la validation du navigateur empêche l'envoi en dessous ; le refus de l'API ne sert qu'à une adresse que l'écran n'a pas construite. Des critères qui citent une donnée ou un lien que le schéma ne décrit pas, en revanche, sont une erreur technique, puisqu'un client correct ne les envoie jamais.

## Recherches enregistrées

Une **recherche enregistrée** est une recherche avancée conservée sous un nom, avec l'entité qu'elle cherche et son arbre des critères. L'entité du domaine [`SavedSearch`](../../../src/Bdtheque.Domain/Entities/SavedSearch.cs) garde les critères tels qu'ils ont été écrits, dans la forme JSON du contrat que fixe [`SearchCriteriaJson`](../../../src/Bdtheque.Api/Search/SearchCriteriaJson.cs), dans une colonne `text` et non `jsonb` : PostgreSQL n'a pas à les interpréter, et le texte est restitué exactement tel qu'il a été envoyé. À chaque création ou modification, l'API traduit les critères sans les exécuter ; une erreur y est donc signalée dès l'enregistrement, comme elle l'aurait été à l'exécution.

Une recherche enregistrée peut déclarer des **variables**, pour être rejouée avec d'autres valeurs que celles de ses critères. Chaque variable porte un nom et désigne, par un pointeur JSON (une adresse dans le document, comme `/conditions/0/values/0`), la valeur des critères qu'elle remplace ; cette valeur est aussi sa valeur par défaut. Deux variables d'une même recherche ne peuvent pas avoir des noms qui ne diffèrent que par la casse ou les accents. Au rejeu, par `POST /catalog/saved-searches/{id}/results`, le client donne la valeur de certaines variables par leur nom : la méthode `CriteriaWith` de `SavedSearch` les substitue dans le texte des critères, les autres variables gardant leur valeur par défaut, puis la recherche s'exécute exactement comme une recherche avancée.

Les critères d'une recherche enregistrée peuvent désigner des fiches précises, par exemple « albums de la série *X* ». Si l'une de ces fiches disparaissait, la recherche deviendrait silencieusement fausse. Pour l'empêcher, [`SearchDesignations`](../../../src/Bdtheque.Api/Search/SearchDesignations.cs) relève, d'après le schéma, toutes les fiches que les critères désignent, à n'importe quelle profondeur de lien, et le domaine les enregistre dans la table `SavedSearchDesignations`. Cette table porte une colonne générée par entité désignable, chacune munie d'une clé étrangère `ON DELETE RESTRICT` ([`SavedSearchDesignationConfiguration`](../../../src/Bdtheque.Infrastructure/Configurations/SavedSearchDesignationConfiguration.cs)) : c'est donc la base elle-même qui refuse la suppression d'une fiche désignée, quelle que soit l'écriture qui tente de la supprimer. La fusion de deux fiches, qui supprime l'une d'elles, réécrit d'abord les critères qui la désignent, par la même lecture du schéma : seules les valeurs d'un critère qui compare une fiche du type fusionné y deviennent celle de la fiche qui reste, et les désignations suivent ([Persistance : écriture d'un agrégat](persistance-ecriture-d-un-agregat.md#fusion-de-deux-fiches)).

Les routes des recherches enregistrées sont déclarées dans [`SavedSearchEndpoints`](../../../src/Bdtheque.Api/Endpoints/SavedSearchEndpoints.cs). L'administration les lit, les crée et les modifie sous `/admin/saved-searches`. La consultation en obtient la liste et le détail sous `/catalog/saved-searches`, et les rejoue par `POST /catalog/saved-searches/{id}/results`.

## Tests

- [`AdvancedSearchTests`](../../../tests/Bdtheque.Api.Tests/AdvancedSearchTests.cs) vérifie la traduction et l'exécution de la recherche avancée, [`SearchParametersTests`](../../../tests/Bdtheque.Api.Tests/SearchParametersTests.cs) que les valeurs restent des paramètres du SQL, et [`SearchTimeZonesTests`](../../../tests/Bdtheque.Api.Tests/SearchTimeZonesTests.cs) la résolution du fuseau.
- [`SearchCriteriaJsonTests`](../../../tests/Bdtheque.Api.Tests/SearchCriteriaJsonTests.cs) fige la forme JSON des critères. [`SavedSearchEndpointsTests`](../../../tests/Bdtheque.Api.Tests/SavedSearchEndpointsTests.cs) et [`SavedSearchDesignationTests`](../../../tests/Bdtheque.Api.Tests/SavedSearchDesignationTests.cs) couvrent les routes et la protection des fiches désignées, et [`SavedSearchTests`](../../../tests/Bdtheque.Domain.Tests/SavedSearchTests.cs) les règles du domaine.

## Invariants à préserver

- Une clé du schéma, un discriminant `kind` ou un nom de propriété de la forme JSON des critères n'est jamais renommé, parce que les recherches enregistrées et le journal des modifications les conservent.
- Aucune valeur d'un critère n'est écrite dans le SQL.
- Une donnée ou un lien ajouté au modèle, s'il doit être cherchable, s'ajoute au schéma de la recherche, seul endroit qui le décrit et le traduit.
