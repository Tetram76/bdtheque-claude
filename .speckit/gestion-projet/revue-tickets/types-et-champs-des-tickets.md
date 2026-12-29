---
type: Gouvernance
title: 'Types et champs personnalisés des tickets'
description: 'Définition des types et des champs personnalisés des tickets du dépôt (identifiants, options), que l''API REST ne liste pas et qu''une session cloud ne peut pas lire ; à lire pour renseigner le type ou un champ d''un ticket depuis une session cloud.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T16:58:33Z }
---

# Types et champs personnalisés des tickets

Une session dans le cloud n'atteint GitHub que par l'API REST : son proxy refuse l'API GraphQL (documentation de Claude Code, *Cloud environments*), et donc `gh issue` et `gh pr`, qui reposent sur elle. Or la **définition** des champs personnalisés des tickets (*issue fields*), leur identifiant et leurs options, ne se lit que par l'API GraphQL (`issueFields` du dépôt) : l'API REST n'a aucun point d'entrée qui les liste (documentation de GitHub, *REST API endpoints for issue field values*), alors qu'elle sait les **renseigner**, pourvu qu'on lui donne l'identifiant du champ. Ce concept porte donc ces définitions, pour qu'une session cloud puisse renseigner le type et les champs d'un ticket comme une session du poste.

Ce concept ne prescrit pas de renseigner ces champs : il donne de quoi le faire quand une règle du `.speckit/` ou l'utilisateur le demande. Les règles du type d'un ticket et de son champ `Effort` sont celles d'[Issues](issues.md) ([type](issues.md#type-dun-ticket), [effort](issues.md#effort-dun-ticket)).

## Types

Les trois types du dépôt (*issue types*), les seuls que pose le projet ([Issues](issues.md#type-dun-ticket)) : `Task`, `Bug`, `Feature`. L'API REST les désigne par leur **nom**, dans le paramètre `type` de la création (`POST /repos/Tetram76/bdtheque-claude/issues`) et de la modification (`PATCH …/issues/{numéro}`) d'un ticket ; aucun identifiant n'est nécessaire.

## Champs personnalisés

| Champ | `field_id` | Donnée | Valeurs |
| --- | --- | --- | --- |
| `Priority` | `50650207` | liste à choix unique, épinglée sur les tickets | `Urgent`, `High`, `Medium`, `Low` |
| `Effort` | `50650210` | liste à choix unique | `High`, `Medium`, `Low` |
| `Start date` | `50650208` | date | date ISO 8601 (`AAAA-MM-JJ`) |
| `Target date` | `50650209` | date | date ISO 8601 (`AAAA-MM-JJ`) |

- **Renseigner un champ** : l'API REST prend un tableau `issue_field_values` d'objets `{ "field_id": <field_id>, "value": <valeur> }`, la valeur d'une liste à choix étant le **nom** de l'option, exactement comme dans le tableau ; à la création ou à la modification du ticket (`POST` ou `PATCH`, ci-dessus), ou par `…/issues/{numéro}/issue-field-values` (`POST` ajoute, `PUT` remplace toutes les valeurs, `DELETE …/issue-field-values/{field_id}` en retire une).
- **Lire les valeurs** d'un ticket : `GET …/issues/{numéro}/issue-field-values`, ou `issue_field_values` dans le ticket lui-même.
- **Tenu à jour** : un champ ajouté, retiré ou modifié sur GitHub (nom, options) met à jour ce tableau, relu par l'API GraphQL depuis le poste ; un identifiant périmé ferait échouer, ou détourner, l'écriture d'une session cloud.
