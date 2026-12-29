---
type: Choix d'implémentation
title: 'Organisation du code'
description: 'Projets de la solution et leur rôle, projets de tests ; à lire pour ajouter un projet ou placer du code.'
applies_to:
  - 'Bdtheque.slnx'
  - 'src/*/*.csproj'
  - 'tests/*/*.csproj'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T09:28:26Z }
---

# Organisation du code

La solution est découpée en **projets par responsabilité** (`src/`), chacun ne référençant que ce dont il a besoin : une dépendance interdite ne compile pas, au lieu d'être une convention à surveiller.

| Projet | Rôle et dépendances voulues |
| --- | --- |
| `Bdtheque.Domain` | Modèle métier et ses règles, sans EF Core ni framework web : les règles se testent sans base ni serveur. |
| `Bdtheque.Infrastructure` | Persistance EF Core / Npgsql. |
| `Bdtheque.Contracts` | Contrats d'échange de l'API, découplés des entités : les clients de l'API (`frontend`, `mcp`) ne dépendent pas du domaine, qui évolue sans casser leurs contrats. |
| `Bdtheque.Currencies` | Décimales de chaque devise selon l'ISO 4217 ([Représentation de la devise](domaine/representation-de-la-devise.md)), sans aucune dépendance : le domaine, qui refuse un montant trop précis, et le frontend, qui présente et saisit les montants, la partagent sans que le frontend dépende du domaine. Testé par les tests de ceux qui l'emploient. |
| `Bdtheque.Api` | Conteneur `api` : endpoints et règles applicatives. |
| `Bdtheque.Frontend` | Conteneur `frontend` : l'interface web, cliente de l'API par `Bdtheque.Contracts`. |
| `Bdtheque.Mcp` | Conteneur `mcp` (Phase 6) : [Outil pour agents IA](agents-ia.md), client de l'API par `Bdtheque.Contracts`, sans référence à `Bdtheque.Api` ni à `Bdtheque.Domain`. |
| `Bdtheque.HealthProbe` | Sonde de santé des images publiées, qui n'ont ni shell ni `curl` ([Images de base des conteneurs](deploiement/images-de-base-des-conteneurs.md)). |
| `Bdtheque.ValidationData` | Données de l'[Environnement de validation fonctionnelle](deploiement/environnement-de-validation-fonctionnelle.md), chargées par l'API d'administration (seulement `Bdtheque.Contracts`) ; jamais déployé. |
| `Bdtheque.ValidationGuide` | [Guide de validation d'un thème](deploiement/guide-de-validation-d-un-theme.md), servi par l'[Environnement de validation fonctionnelle](deploiement/environnement-de-validation-fonctionnelle.md) : il compile le catalogue des thèmes du frontend tel quel, sans référencer `Bdtheque.Frontend`, dont il recevrait les réglages et les ressources statiques ; jamais déployé. |
| `Bdtheque.ValidationPath` | Calcul du parcours de validation d'un thème, exécuté sur le poste contre l'environnement de validation (Playwright, `Bdtheque.ValidationGuide`) ; jamais déployé. Ses tests, `Bdtheque.ValidationPath.Tests`, couvrent aussi le contenu du guide. |

Chaque projet source a son miroir de tests sous `tests/` (ex. `Bdtheque.Api.Tests`) dès que son contenu en justifie ([Qualité du code](../gestion-projet/gouvernance/qualite-du-code.md), non-régression). S'y ajoutent les tests de bout en bout de l'application complète (`Bdtheque.EndToEnd.Tests`), ceux de la documentation technique (`Bdtheque.Documentation.Tests`, [Documentation technique : mise en œuvre](documentation-technique.md)) et la bibliothèque que partagent les tests (`Bdtheque.Testing`), cf. [Tests](outillage/tests.md) et [Tests de bout en bout](outillage/tests-de-bout-en-bout.md).
