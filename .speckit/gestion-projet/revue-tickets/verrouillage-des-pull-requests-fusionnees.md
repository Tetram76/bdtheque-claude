---
type: Gouvernance
title: 'Verrouillage des Pull Requests fusionnées'
description: 'Verrouillage « Resolved » des commentaires d''une PR fusionnée, et lecture de son état.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T16:27:12Z }
---

# Verrouillage des Pull Requests fusionnées

Une fois une Pull Request fusionnée, ses commentaires sont **verrouillés** avec la raison **« Resolved »** (`lock_reason: resolved` de l'API GitHub, qui traite une PR comme un ticket), la PR étant résolue. Le verrouillage vient **après** la dernière contribution à la PR. Il s'applique à toute PR fusionnée, qu'elle soit associée ou non à un ticket ; le verrouillage du ticket qu'elle ferme suit sa propre règle (cf. [Clôture d'un ticket](cloture-d-un-ticket.md)). `scripts/Complete-PullRequest.ps1 -PullRequest <numéro>` le pose, sans option de plus pour une PR qui ne ferme aucun ticket.

L'état du verrou se lit par la même API, celle des tickets (`gh api 'repos/{owner}/{repo}/issues/<numéro>' --jq .locked`) : `gh pr view` n'a pas de champ `locked`, et le demander fait échouer la commande.
