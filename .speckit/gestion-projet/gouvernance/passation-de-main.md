---
type: Gouvernance
title: 'Passation de main après un cadrage'
description: 'Passation d''une session à une nouvelle après un cadrage qui a consommé une part importante de son contexte, ce qu''atteste un seul compactage : décision de la session, ordre des étapes (consigner et pousser, archiver, reprendre la même Pull Request), rien d''inutile de transmis ; à lire avant de passer la main ou de reprendre un chantier.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-28T13:40:00Z }
---

# Passation de main après un cadrage

**Décision de l'utilisateur** : une session qui sort d'un cadrage qui a consommé une part importante de son contexte décide elle-même de passer la main à une nouvelle session pour l'implémentation, et considère alors son travail terminé. Un compactage de la conversation n'en tient pas lieu : il perd le texte des concepts lus, à relire de toute façon, n'en garde qu'un résumé dégradé là où le `.speckit/` fait foi, et peut survenir en pleine implémentation ; il ne suffit que s'il reste peu à faire. Un compactage est au contraire le signe que la session a déjà trop duré : **un seul suffit**, sans attendre qu'ils se répètent, pour qu'un cadrage soit tenu pour avoir consommé une part importante du contexte (décision de l'utilisateur). La passation suit cet ordre (exigence de l'utilisateur) :

1. la session qui passe la main consigne dans le `.speckit/` ou le ticket tout ce que le cadrage a décidé, puis **commite et pousse** son travail sur la branche de la Pull Request du chantier, qu'elle ouvre en brouillon s'il n'y en a pas encore. La poussée est obligatoire pour toute session, sur le poste comme dans le cloud (décision de l'utilisateur) : une session cloud tourne dans son propre conteneur, dont rien de ce qui n'est pas poussé ne sort ; une session sur le poste travaille dans un worktree que l'application a créé pour elle, lui rattache et retire à son archivage, avec les commits qui n'y sont que locaux ;

   **Une passation ne produit rien d'inutile** (décision de l'utilisateur) : la nouvelle session lit la branche, la Pull Request, le ticket et le `.speckit/`, qui font foi ; une note de passation qui ne fait que les redire (état de la Pull Request, décisions déjà consignées) n'est pas écrite. Seul ce qu'aucun d'eux ne porte et qui sert à l'implémentation, comme les défauts qu'un retour de l'utilisateur a relevés sur une version rejetée, ou un constat technique vérifié pendant le cadrage, est transmis, dans un endroit qui survit à la passation : un commentaire de la Pull Request ou du ticket, jamais un fichier du worktree de la session, que son archivage retire ;
2. elle est ensuite archivée : le retrait de son worktree libère la branche, que git refuse d'ouvrir dans deux worktrees à la fois ;
3. la nouvelle session se crée enfin son propre worktree à partir de la branche poussée, et y **complète la Pull Request du chantier**, sans en ouvrir une autre : le chantier n'aboutit qu'à un seul commit dans `main`.

- **Alternative écartée (worktree de la session sur le poste confié à la nouvelle session, sans poussée)** : l'archivage de l'ancienne session retire ce worktree, dossier de travail de la nouvelle et commits non poussés compris (constaté, #750, où la session de cadrage doit rester en place jusqu'à la fin du chantier).

Dans un lot de chantiers en parallèle, la session qui reprend un chantier par passation, quand l'orchestrateur ne l'a pas lancée lui-même, se signale à lui ou lui est signalée (exigence de l'utilisateur, [Sessions d'un lot](sessions-d-un-lot.md), notification de l'orchestrateur).
