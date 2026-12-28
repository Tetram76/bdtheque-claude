---
type: Choix d'implémentation
title: 'Tests de composant'
description: 'Tests des composants du frontend par bUnit : horloge factice, évènement déclenché sur le répartiteur du rendu et attendu jusqu''à sa fin, formes refusées par le compilateur ; à lire pour tout test de composant.'
applies_to:
  - 'tests/Bdtheque.Frontend.Tests/**'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-28T13:40:00Z }
---

# Tests de composant

- **Composants du frontend testés par bUnit** (MIT, .NET Foundation), en mémoire, sans navigateur ; un composant qui attend un délai le fait sur l'horloge de l'application, que ses tests remplacent par une horloge factice avancée par le test : aucune attente réelle.
  - **Évènement d'un composant déclenché sur le répartiteur du rendu, son traitement attendu jusqu'à sa fin** : le test trouve l'élément et déclenche l'évènement sur le répartiteur, où le composant le traite aussitôt jusqu'à sa première attente (ex. la pause de la frappe, posée sur l'horloge factice) ; il avance ensuite l'horloge une fois, puis attend la tâche du traitement, que bUnit termine une fois fait le rendu qu'il cause. Tout évènement (clic, touche, sortie du champ, changement, saisie, soumission, glisser-déposer) est déclenché et attendu de même, y compris sur une page rendue statiquement en production : bUnit héberge tout composant sur le même répartiteur. Un test qui retient un traitement (ex. un enregistrement en cours) reçoit sa tâche, qu'il attend une fois le traitement libéré. Toute attente est bornée, et échoue explicitement en nommant ce qui n'a pas abouti. Le compilateur refuse tout autre déclenchement d'un évènement dans les tests du frontend (analyseur des API interdites), méthodes asynchrones de bUnit comprises, qui trouvent l'élément hors du répartiteur.
    - **Alternative écartée (exception pour les composants rendus statiquement en production)** : sous bUnit, leurs évènements sont traités sur le même répartiteur, avec le même défaut ; une exception laisserait une forme d'écriture que rien ne distingue de la forme refusée.
    - **Alternative écartée (boucle qui avance l'horloge et relit le rendu jusqu'à l'état attendu)** : la suite du traitement reprend sur le répartiteur, hors du fil du test ; la boucle, active, dispute les processeurs au travail qu'elle attend, et ne le voit aboutir qu'à travers une borne de temps réel (constaté, #344 : un échec du CI à la première recherche d'une exécution, la plus lente).
    - **Alternative écartée (`WaitForAssertion` de bUnit)** : vérifiée à chaque rendu, sans boucle, mais bornée par défaut à une seconde de temps réel, et sans savoir si le traitement est fini ; sa tâche le dit exactement.
    - **Alternative écartée (méthodes synchrones de bUnit, `Click()`, `KeyDown()`…)** : elles n'exécutent l'évènement sur-le-champ que sur un répartiteur libre, et le mettent sinon en file, sans que rien l'attende ; après la fin d'un traitement que le répartiteur achève encore, le test lit le rendu d'avant l'évènement (constaté, #344).
