---
type: Choix d'implémentation
title: 'Écran de la recherche avancée : mise en œuvre'
description: 'Critères construits par un îlot interactif qui lit lui-même le schéma, adresse portant l''entité et les critères, résultats rendus statiquement, groupes, valeurs écrites à l''envoi, fiche elle-même exclue.'
applies_to:
  - 'src/Bdtheque.Frontend/Search/**'
  - 'src/Bdtheque.Frontend/Components/Search/**'
  - 'src/Bdtheque.Frontend/Components/Pages/AdvancedSearch.razor'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-04T11:30:00Z }
---

# Écran de la recherche avancée : mise en œuvre

- **Page statique, critères en îlot interactif** : seule la construction des critères a besoin du serveur à chaque choix (les comparaisons d'une donnée, les valeurs d'une comparaison) ; elle est un composant interactif (`AdvancedSearchCriteria`), la page et ses résultats restent rendus côté serveur, comme toute page de la consultation.
  - **L'îlot lit lui-même le schéma** de la recherche (`GET /catalog/search/schema`) : les paramètres d'un composant interactif voyagent dans le message qui démarre son circuit, que le hub SignalR borne (32 Ko par défaut), et le schéma de toutes les entités le dépasse. Ses seuls paramètres sont l'entité et les critères de l'adresse.
    - **Alternative écartée (limite du hub relevée)** : la taille du schéma croît avec le modèle ; relever la limite repousserait le défaut sans l'éliminer, pour tous les circuits.
- **L'adresse porte la recherche** : `/advanced-search?entity=<entité>&criteria=<critères>&page=N`, les critères en JSON (`JsonSerializerOptions.Web`) encodé en base64url. « Rechercher » mène à cette adresse, que la page rend : une recherche se partage, se met en favori et revient par l'historique comme toute liste, et les critères présentés sont toujours ceux de l'adresse. Une adresse illisible revient à l'écran vierge.
- **Les critères recherchés sont ceux présentés** : la page relit les critères de l'adresse comme l'écran les construit (`CriteriaGroup`), avant de les rechercher ; ce qu'il ne construit pas (lien, comparaison entre deux données, critère que le schéma ne décrit pas) n'est ni présenté ni recherché.
- **Groupes** : « toutes » est un groupe ET, « au moins une » un groupe OU, « aucune » le NON d'un groupe OU ; un NON ou un critère seul se relit comme un groupe de la racine.
- **Valeurs écrites à l'envoi**, dans la forme du contrat : un nombre entier en chiffres invariants, une date à sa précision (`aaaa`, `aaaa-mm`, `aaaa-mm-jj`), complétée ou tronquée quand la précision change. Une valeur incomplète ou invalide part vide : l'API la refuse comme valeur manquante, erreur métier présentée sous les critères ([Recherche avancée : mise en œuvre](recherche-avancee-mise-en-oeuvre.md), erreurs).
- **La fiche elle-même** (donnée `record` du schéma) n'est pas proposée : la désigner relève des liens (#750).
- **Fuseau horaire** : celui du navigateur, paramètre de la requête, jamais des critères ; les résultats sont marqués pour le rendu local qui recharge la page une fois le fuseau connu.
- **Mesure d'audience** : l'écran, puis la recherche lancée et le changement de page, avec l'entité pour seul paramètre, jamais les critères ([Mesure d'audience](../../fonctionnel/mesure-audience.md)).
- **Résultats sans liste propre** (éditions, visuels, éditeurs, collections, genres, univers, contributions) : une fiche par ligne, par le composant que partage la recherche simple de la consultation (`RecordHits`).
