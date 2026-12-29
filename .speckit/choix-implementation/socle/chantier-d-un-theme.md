---
type: Choix d'implémentation
title: 'Chantier d''un thème'
description: 'Chantier qui ajoute un thème : feuilles et prototype lus avant d''écrire la sienne, ce que touche tout thème ajouté, et ses sous-tâches (inventaire, cadrage, réalisation, rendu, livraison), chacune dans son contexte avec ce qu''elle lit ; à lire au démarrage du chantier d''un thème.'
applies_to:
  - 'src/Bdtheque.Frontend/Theming/ThemeCatalog.cs'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T09:28:26Z }
---

# Chantier d'un thème

- **Chantier d'un thème** : avant d'écrire sa feuille, il lit celles de tous les thèmes proposés, et le prototype du thème dans `poc/theming/` s'il en a un, pour reprendre les mécanismes et les contrats qui existent déjà (mention au-dessus des titres, formes rondes, en-tête coloré, dessin sur les bords d'un bloc…) avant d'en créer un. Ce qu'il touche découle de ce dont le thème a besoin : ce que tout thème ajouté touche (catalogue, CI, guide de validation, tests et captures), et ce qu'exigent les mécanismes qu'il est seul à introduire (script, composant, contrats, polices…), qu'aucun thème précédent ne montre ; le dernier thème ajouté n'en donne donc jamais la liste complète (décision de l'utilisateur, #806).
  - **Job de bout en bout du thème** : ajouté à la matrice du CI, il l'est aussi aux checks requis du Ruleset de `main` ([Intégration continue (CI)](../../gestion-projet/depot/integration-continue-ci.md), checks requis alignés sur le Ruleset), faute de quoi un échec propre au thème n'empêche pas une fusion.

## Sous-tâches

Un thème se décline sur tous les écrans : ce qu'exige son chantier (concepts, feuilles des autres thèmes, maquettes, rendus de chaque écran) ne tient pas dans un seul contexte avec le travail lui-même. Le chantier est donc mené en **sous-tâches**, chacune dans son contexte, qui ne lit que ce qu'exige sa part (`AGENTS.md`, quantité à lire) ; elles aboutissent à une seule Pull Request. La session garde ce qui passe par l'utilisateur ou par la Pull Request, et confie le reste à des agents, dont elle reçoit le résultat et non les lectures.

| Sous-tâche | Menée par | Ce qu'elle rend | Ce qu'elle lit en propre |
| --- | --- | --- | --- |
| Inventaire des mécanismes | un agent | chaque mécanisme et contrat que le thème peut reprendre : ce qu'il fait, ses propriétés, la feuille ou le script et la ligne où le trouver ; ce qu'aucun thème ne fait encore | [Thèmes](themes.md), la feuille du thème de base, les feuilles et scripts de tous les thèmes proposés, le prototype du thème |
| Cadrage | la session | les écarts entre la maquette et les règles, les contrastes mesurés, les décisions de l'utilisateur consignées dans `visuel/` | [Phase 3, partie 3](../../suivi-implementation/phase-3-partie-3-recherche-avancee-et-themes-restants.md), [Design et charte graphique](../../fonctionnel/design-et-charte-graphique.md), la [charte graphique](../../visuel/charte-graphique/index.md), le concept du thème et les concepts communs du [dashboard](../../visuel/dashboard/index.md), la déclinaison par thème de chaque écran, la maquette du dashboard, [Composants et contrastes des thèmes](composants-et-contrastes-des-themes.md) |
| Réalisation | un agent, ou plusieurs l'un après l'autre (identité et dashboard, puis consultation, puis administration) | la feuille, les polices, les composants et les tests, commités sur la branche | [Thèmes](themes.md), [Composants et contrastes des thèmes](composants-et-contrastes-des-themes.md), [Écriture du code](../../gestion-projet/gouvernance/ecriture-du-code.md), les concepts du [frontend](frontend/index.md) et des [tests](../outillage/index.md) que touche sa part, le cadrage consigné et l'inventaire |
| Vérification du rendu | un agent par famille d'écrans | les écarts et les doutes, que la session tranche | [Rendu vérifié par l'agent](../../gestion-projet/gouvernance/rendu-verifie-par-l-agent.md), la déclinaison par thème et les maquettes de ses écrans |
| Validation et livraison | la session | le thème validé, ses captures, la Pull Request fusionnée | [Validation fonctionnelle](../../gestion-projet/revue-tickets/validation-fonctionnelle.md), [Environnement de validation fonctionnelle](../deploiement/environnement-de-validation-fonctionnelle.md), [Guide de validation d'un thème](../deploiement/guide-de-validation-d-un-theme.md), [Captures de référence](../outillage/captures-de-reference.md), les concepts des moments d'`AGENTS.md` |

- **Le tableau répartit la lecture, il ne la borne pas** : chaque sous-tâche lit la carte et le socle, puis chaque concept que sa part touche, en entier, qu'il figure ici ou non ; en cas de doute, il est lu (`AGENTS.md`). [Couleurs du jour](couleurs-du-jour.md) et [Thème de la visite](theme-de-la-visite.md) ne le sont que si le thème les touche.
- **Le résultat d'un agent n'est pas une preuve** : la session relit l'intégralité du diff avant le push, et ouvre la feuille d'un autre thème à la ligne que donne l'inventaire quand une décision en dépend.
- **Passation** : une session dont le cadrage a consommé une part importante du contexte passe la main avant la réalisation ([Passation de main après un cadrage](../../gestion-projet/gouvernance/passation-de-main.md)) ; l'inventaire, que ni la branche ni le `.speckit/` ne portent, est alors transmis par un commentaire de la Pull Request.
- **Alternative écartée (tout le chantier dans une seule session)** : les sessions des thèmes déjà réalisés ont compacté jusqu'à six fois, et relu après chaque compactage les mêmes concepts et les mêmes feuilles (relevés de consommation des sessions de #805 à #808).
- **Alternative écartée (un concept qui résume pour un thème les règles des autres)** : une copie qui s'écarte des concepts qui font foi, et qu'aucune règle de lecture n'admet à leur place.
