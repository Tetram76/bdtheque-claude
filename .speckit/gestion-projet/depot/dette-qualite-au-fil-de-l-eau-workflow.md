---
type: Gouvernance
title: 'Dette qualité au fil de l''eau : workflow du CI'
description: 'Mécanique du workflow de la dette qualité au fil de l''eau : appels retentés, retraits du ticket de suivi l''un après l''autre, entrée reportée déplacée par le retrait, alternatives écartées ; à lire pour modifier ce workflow ou ses scripts.'
applies_to:
  - '.github/workflows/quality-debt.yml'
  - '.github/scripts/QualityDebt.psm1'
  - '.github/scripts/Test-QualityDebtHandled.ps1'
  - '.github/scripts/Remove-QualityDebt.ps1'
  - '.github/scripts/GitHub.psm1'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-01T22:00:00Z }
---

# Dette qualité au fil de l'eau : workflow du CI

Ce que fait chaque session de la dette au fil de l'eau de ses fichiers est dans [Dette qualité au fil de l'eau des fichiers modifiés](dette-qualite-au-fil-de-l-eau.md) ; ce concept porte la mécanique du workflow qui la vérifie et la retire du ticket de suivi (`.github/workflows/quality-debt.yml`).

- **Appels retentés** : GitHub refusant de temps à autre un appel (`504 Gateway Timeout`), qu'une seconde tentative passe, chaque appel est tenté trois fois, à quelques secondes d'intervalle, avant de faire échouer le check (constaté, #695 : 3 exécutions sur 12 en échec en une demi-heure, sur plusieurs PR).
  - **Alternative écartée (job relancé à la main à chaque refus)** : la conduite prévue pour un refus ponctuel ([Intégration continue (CI)](integration-continue-ci.md)), mais un check requis qui échoue ainsi plusieurs fois par heure bloque les fusions et fait relancer à la main ce que le script peut retenter. Check requis du Ruleset ([Configuration du repository GitHub](configuration-du-repository-github.md)), il empêche la fusion d'une Pull Request qui ignore la dette de ses fichiers.
- **Retraits l'un après l'autre** : GitHub ne réécrit la description d'un ticket qu'en entier, sans mise à jour conditionnelle qui refuserait une écriture faite sur une lecture périmée (documentation de l'API REST de GitHub, *Use conditional requests* : pas de requête conditionnelle pour une méthode qui écrit). Deux retraits faits en même temps se recouvriraient, le dernier écrit rétablissant les entrées que l'autre venait de retirer. Les retraits partagent donc un groupe de concurrence qui garde en file toutes les exécutions en attente (`queue: max`, documentation GitHub, *Control the concurrency of workflows and jobs*) : ils s'exécutent l'un après l'autre, aucun n'étant annulé.
  - **Alternative écartée (groupe de concurrence à la file par défaut)** : GitHub n'y garde en attente qu'une exécution, et annule celle qui attendait quand une autre arrive (même documentation) : un retrait serait perdu.
- **Entrée reportée déplacée par le retrait** : la Pull Request qui reporte une entrée le dit dans sa description, que le retrait lit déjà à sa fusion ; il y déplace donc l'entrée dans la section « Reportées », avec son ticket et la date de son premier relevé, au lieu de la retirer. Une description de ticket qui n'a pas encore cette section, que le contrôle hebdomadaire écrit, laisse l'entrée où elle est, avec un avertissement.
  - **Alternative écartée (report écrit à la main dans le ticket après chaque fusion)** : il dépend de la session, et serait oublié ; le retrait, lui, s'exécute à chaque fusion, quel que soit l'environnement de la session.
- **Réécriture du contrôle hebdomadaire** : un retrait et la réécriture de la description par le contrôle peuvent encore se recouvrir, une fois par semaine au plus, sans effet durable : le contrôle suivant réécrit la description d'après ce qu'il relève encore, et une entrée corrigée n'y revient pas.
  - **Alternative écartée (même groupe de concurrence que le contrôle)** : le groupe du contrôle, à la file par défaut, annulerait une de ses exécutions en attente au profit d'un retrait, pour un recouvrement sans effet durable.
- **Alternative écartée (scripts lancés par la session, sur le poste)** : ils supposent PowerShell et un `gh` authentifié dans l'environnement de la session, ce que rien ne garantit d'une session lancée dans le cloud, et ne vérifient rien si la session ne les lance pas.
- **Alternative écartée (règle laissée au seul [Contrôle qualité hebdomadaire](controle-qualite-hebdomadaire.md))** : ce concept n'est lu que lorsque le traitement est dû, par la session de ce harnais dans un lot ; une session de chantier n'avait aucune raison de le lire, ni de consulter le ticket de suivi (constaté, #680, Pull Request #678).
- **Alternative écartée (check qui vérifie la correction elle-même)** : seul le contrôle hebdomadaire sait si un mutant survit encore, par des tests de mutation dont il réserve le coût à une exécution par semaine ([Contrôle qualité hebdomadaire](controle-qualite-hebdomadaire.md#rien-ne-bloque)) ; le check vérifie que chaque entrée a été traitée, et la revue, la manière.
