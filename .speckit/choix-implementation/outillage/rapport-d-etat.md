---
type: Choix d'implémentation
title: 'Contrôle du rapport d''état par le CI'
description: 'Workflow qui compare le rapport d''état d''un chantier interrompu à son modèle et à sa Pull Request, et pose son verdict sur le commit de tête : déclencheur, ce qui est contrôlé, forme du verdict, limites ; à lire pour modifier ce contrôle ou le modèle du rapport.'
applies_to:
  - '.github/workflows/state-report.yml'
  - '.github/scripts/Test-StateReport.ps1'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T19:14:58Z }
---

# Contrôle du rapport d'état par le CI

La session qui interrompt un chantier laisse un rapport d'état de forme figée, sans lequel le chantier n'est pas repris ([Interruption et reprise d'un chantier](../../gestion-projet/gouvernance/interruption-et-reprise-d-un-chantier.md)). Son contrôle est celui d'un workflow, `.github/workflows/state-report.yml` ([Mise en place d'un contrôle](../../gestion-projet/gouvernance/mise-en-place-d-un-controle.md)).

- **Déclenché par le commentaire lui-même**, publié, modifié ou supprimé, dès qu'il commence par le repère du rapport ou commençait par lui avant sa modification : le contrôle ne dépend ni de l'environnement de la session, ni de ce qu'elle pense à lancer. Seul un commentaire du propriétaire du dépôt, sous le compte duquel agissent les sessions, est contrôlé : tout le monde peut commenter dans un dépôt public.
  - **Rapport jugé tel que la Pull Request le porte** : quel que soit le changement, et quel qu'en soit l'auteur, le script juge le dernier rapport présent, et le refuse s'il n'y en a plus. Rien n'empêche un agent ou un tiers qui en a le droit de modifier ou de supprimer un rapport déjà accepté : son verdict ne doit pas lui survivre.
  - **Indépendant du CI de la Pull Request** : un workflow déclenché par un commentaire s'exécute même quand le commit de tête omet les autres, comme celui d'un chantier interrompu.
  - **Alternative écartée (commande que lance la session ou l'orchestrateur)** : un agent peut l'oublier, ou se passer de son résultat.
  - **Alternative écartée (hook de Claude Code avant la publication)** : il devrait retrouver le texte du rapport dans la commande qui le publie, dont la forme varie (fichier, texte en ligne, outil MCP), et laisserait passer celle qu'il ne reconnaît pas.
- **Modèle lu dans le concept qui le porte**, jamais recopié dans le script : le modèle et son contrôle ne peuvent pas diverger. Un modèle introuvable fait échouer le workflow, sans verdict.
- **Ce qui est contrôlé** : les sections du modèle, toutes présentes, dans l'ordre et sans ajout ; aucune vide ; chaque indication nommée du modèle renseignée (ticket, branche, refus…) ; aucune indication entre chevrons laissée telle quelle ; la branche et le dernier commit poussé, qui sont ceux de la Pull Request ; la Pull Request elle-même, qui est en brouillon.
- **Verdict en statut du commit de tête** (`State report`) : GitHub l'attache au commit, si bien qu'un push postérieur au rapport, qui le périme, laisse la Pull Request sans verdict. Il porte ce qui ne va pas, et mène à l'exécution, dont le journal en donne la liste entière. Il n'est pas un check requis : seule une Pull Request dont le chantier a été interrompu en a un.
  - **Alternative écartée (réaction ou réponse au commentaire)** : elle resterait en place après un push qui périme le rapport.
  - **Alternative écartée (échec du workflow quand le rapport est incomplet)** : une exécution déclenchée par un commentaire n'est rattachée ni à la Pull Request ni à son commit (documentation GitHub, *Events that trigger workflows*, `issue_comment`).
- **Limites** : le contrôle ne sait pas si ce qu'affirme le rapport est exact ou complet, ce que seule sa confrontation à l'état réel établit, à la reprise. Il n'empêche pas non plus matériellement un orchestrateur de lancer une session sans verdict : c'est la règle de reprise qui le lui interdit.
