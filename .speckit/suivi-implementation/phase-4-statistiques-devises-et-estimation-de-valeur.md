---
type: Plan d'implémentation
title: 'Phase 4 — Statistiques, devises et estimation de valeur'
description: 'Phase 4, statistiques tirées au hasard et indicateurs de valeur du dashboard, devises et estimation de valeur, et ses notes, dont le dashboard de la première version livrable.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-15T19:00:00Z }
---

# Phase 4 — Statistiques, devises et estimation de valeur

Dashboard public : son contenu tiré au hasard, c'est-à-dire le tirage et le calcul des statistiques tirées au hasard, et ses indicateurs de valeur ([Page d'accueil](../fonctionnel/page-accueil.md)) ; statistiques (sur la collection uniquement) ; conversion des montants en euros courants (taux fixes, taux variables récupérés auprès de Frankfurter et mis en cache) et en euros du jour (coefficients d'inflation de l'INSEE, mis en cache) ; valeur estimée des éditions (Random Forest, ML.NET), recalculée à partir de l'état courant de la base ([Calcul des estimations](../fonctionnel/valorisation/calcul-des-estimations.md)).

Découpage et version à établir à l'ouverture de la phase. La qualité de l'estimation de valeur ne peut être évaluée que sur des données réelles (collection issue de l'application existante).

- **Note — dashboard de la première version livrable** : tout le contenu tiré au hasard du dashboard relève de cette phase, y compris les statistiques qui ne dépendent ni des devises ni de l'estimation de valeur (décision de l'utilisateur) ; la première version livrable, à l'issue de la Phase 3 ([Phase 3 — Frontend Blazor](phase-3-frontend-blazor.md)), présente donc ces blocs comme des blocs sans donnée ([Page d'accueil](../fonctionnel/page-accueil.md)).
- **Note — recherche avancée** : les montants en euros courants et en euros du jour et la valeur estimée des éditions deviennent des critères de la recherche avancée ([Recherche avancée](../fonctionnel/recherche-avancee/recherche-avancee.md)), avec leurs comparaisons (version choisie par critère, montant non convertible), à une valeur comme à un autre montant.
- **Note — couverture d'un album** : une statistique qui présente un album par sa couverture (ex. doyen et benjamin) relève du contexte de collection, qui ne retient que les éditions possédées ([Couverture d'un album](../fonctionnel/regles-metier/couverture-d-un-album.md)) ; l'expression de la couverture ([Organisation de l'API](../choix-implementation/api/organisation-de-l-api.md), cartes d'album) ne couvre encore que la variante sans filtre.
- **Note — fiche d'un album** : le détail d'une édition présente chaque montant seul, et n'a pas de ligne pour un montant d'acquisition absent, la gratuité exceptée, tant que la valeur en euros du jour et la valeur estimée n'existent pas. La phase les y ajoute ([Contenu](../visuel/fiche-album/contenu.md)) : chaque montant suivi de sa valeur en euros du jour, le montant d'acquisition absent remplacé par la valeur estimée, et rien à leur place lorsqu'elles n'existent pas (montant non convertible, édition sans valeur estimée, [Convivialité et efficacité](../visuel/charte-graphique/convivialite-et-efficacite.md)).
