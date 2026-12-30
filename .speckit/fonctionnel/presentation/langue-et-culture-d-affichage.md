---
type: Règle métier
title: 'Langue et culture d''affichage'
description: 'Culture d''affichage en paramètre, règles de la langue affichée (grammaire, ponctuation, orthographe), textes produits à la présentation, fuseau horaire du navigateur, temps universel côté serveur, dates d''une fiche ; à lire pour tout texte de l''application.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-30T09:49:09Z }
---

# Langue et culture d'affichage

La **culture d'affichage** (ex. français de France), et non une simple langue, est un paramètre de l'application : ce choix pilote la langue des textes de l'interface, mais aussi le **formatage des dates, nombres et montants** et l'**ordre de tri** des listes et résultats de recherche (voir « Tri et navigation par initiale » ci-dessous).

**Règles de la langue affichée** (exigence de l'utilisateur, #818) : tout texte de l'application respecte les règles de grammaire, de ponctuation et d'orthographe de la langue de la culture d'affichage. En français, un signe de ponctuation double et les guillemets sont séparés de ce qui les précède ou de ce qu'ils encadrent par une espace insécable, si bien qu'aucun ne passe seul à la ligne : une espace fine insécable avant « ; », « ! », « ? » et « % », une espace insécable avant « : » et à l'intérieur des guillemets « » (ex. « Entrez donc, il y a de quoi lire ! », dont le « ! » ne se retrouve jamais seul sur sa ligne).

La culture s'applique à tout texte **au moment où il est présenté** : un texte que l'application produit à partir de données enregistrées (ex. le journal des modifications, cf. [Entrée du journal des modifications](../../modele-metier/entree-du-journal-des-modifications.md)) n'est jamais figé dans la culture en vigueur lors de leur enregistrement.

**Fuseau horaire** : toute présentation à l'utilisateur et toute interaction avec lui suivent le **fuseau horaire de son navigateur**, celui en cours au moment de la présentation ou de l'interaction (un navigateur qui change de fuseau pendant une visite, ex. lors d'un voyage, suit son nouveau fuseau) : dates et heures présentées (ex. dates de création et de modification d'une fiche), comme dates et heures saisies ou recherchées (une date et heure est comparée par son jour dans ce fuseau, cf. [Comparaisons](../recherche-avancee/comparaisons.md)). Côté serveur, les dates et heures sont enregistrées et traitées en **temps universel**.

**Dates d'une fiche** (exigence de l'utilisateur, #863) : la phrase qui dit quand une fiche a été créée, est entrée dans la collection et a été modifiée ne répète jamais une même date. Des dates identiques, telles qu'elles sont présentées (à la minute dans l'administration, au jour dans la consultation), sont dites en une seule fois (ex. « Édition créée et entrée dans la collection le 30/12/2026 10:13. »), et une modification à la même date que la création n'est pas dite.

Seule la culture **française** est proposée actuellement ; l'application est conçue pour pouvoir en proposer d'autres ultérieurement sans refonte.
