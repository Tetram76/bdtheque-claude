---
type: Gouvernance
title: 'Harnais à la reprise du travail'
description: 'Objet d''un harnais : maîtriser les conséquences de problèmes potentiels, jamais trouver à tout prix à corriger ; à chaque reprise du travail, quels harnais sont dus (versions, qualité, cohérence fonctionnelle, documentation, consommation), d''après leur ticket de suivi, et qui le vérifie ; un harnais dû se mène selon son concept.'
tags: [socle]
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-01T21:21:00Z }
---

# Harnais à la reprise du travail

**Objet d'un harnais** (exigence de l'utilisateur) : un harnais ne sert pas à trouver des problèmes à corriger à tout prix. Il sert à identifier des problèmes potentiels, et à faire en sorte que leurs conséquences soient maîtrisées avant qu'elles deviennent problématiques. S'il n'y a pas de problème, ou si ses conséquences sont négligeables, il n'y a rien à corriger. Un traitement n'invente jamais de problème, et ne cherche pas la petite bête pour justifier une session de travail : un traitement qui ne trouve rien à corriger le constate, et ne pose que sa trace.

À chaque reprise du travail, avant le chantier, le ticket de suivi de chaque harnais (étiquette du harnais et `harness`, [Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais)) est lu, dans l'ordre du tableau, et dit si son traitement est dû. Un traitement dû est mené selon le concept du harnais, lu en entier, et sa trace posée dans la description du ticket : la ligne `Dernière prise en compte`, que l'agent ajoute à chaque traitement ([Issues](../revue-tickets/issues.md#tickets-de-suivi-des-harnais), traitement dû). Sinon, la reprise passe au harnais suivant, puis au chantier : le traitement reste valable jusqu'au contrôle suivant, et une Pull Request qu'il a ouverte se poursuit selon ses propres règles.

| Harnais | Étiquette | Dû quand | Concept |
| --- | --- | --- | --- |
| Relevé des versions | `security-audit` | la description ne porte pas la ligne `Dernière prise en compte` | [Mises à jour des dépendances](../depot/mises-a-jour-des-dependances.md) |
| Contrôle qualité | `quality-audit` | la section « Critique » ou « Prioritaire » n'est pas vide, et la description ne porte pas la ligne `Dernière prise en compte` | [Contrôle qualité hebdomadaire](../depot/controle-qualite-hebdomadaire.md) |
| Cohérence fonctionnelle | `ergonomy-audit` | la description ne porte, pour la semaine calendaire en cours (du lundi au dimanche), ni « Contrôle en cours » ni une date de dernière prise en compte qui en soit | [Contrôle de cohérence fonctionnelle](../revue-tickets/controle-de-coherence-fonctionnelle.md) |
| Contrôle documentaire | `documentation-audit` | sa liste n'est pas vide, et la description ne porte pas la ligne `Dernière prise en compte` | [Contrôle documentaire hebdomadaire](controle-documentaire-hebdomadaire.md) |
| Relevés de consommation | `consumption-audit` | le ticket n'existe pas, ou sa description ne porte pas de ligne `Dernière prise en compte` datée de la semaine calendaire en cours (du lundi au dimanche) | [Traitement des relevés de consommation](traitement-des-releves-de-consommation.md) |

- **Relevé des versions : un relevé par contrôle de sécurité quotidien.** Entre deux exécutions du contrôle quotidien ([Mises à jour des dépendances](../depot/mises-a-jour-des-dependances.md)), rien de ce qui décide d'une montée ne change : les vulnérabilités connues sont celles du contrôle, et une version tout juste publiée attend 7 jours. Plusieurs chantiers lancés le même jour ne refont donc ni le relevé ni sa revue. Le traitement d'une vulnérabilité est acquis par la fusion de la Pull Request de sa correction.
- **Contrôle qualité** : le ticket est lu juste après le relevé des versions, sans relevé supplémentaire, le contrôle qualité hebdomadaire l'ayant déjà fait ; un traitement au plus a lieu par exécution du contrôle. La dette au fil de l'eau ne rend jamais le traitement dû : les chantiers qui modifient ses fichiers la corrigent ([Dette qualité au fil de l'eau des fichiers modifiés](../depot/dette-qualite-au-fil-de-l-eau.md)). Les entrées critiques passent en tête du traitement, comme une vulnérabilité connue au relevé des versions.
- **Qui le vérifie** : hors lot, la session qui reprend le travail, qui mène les harnais dus avant son chantier ; dans un lot de chantiers en parallèle, l'**orchestrateur seul**, une fois pour le lot, qui confie les harnais dus à des sessions à part, les sessions des harnais (une par harnais qui peut modifier le dépôt, une seule pour ceux qui ne font que cataloguer en tickets ce qu'ils identifient) : ils sont traités, avec les Pull Requests qu'ils ouvrent, sans être des chantiers du lot ([Chantiers en parallèle](chantiers-en-parallele.md#harnais)) ; chaque session de chantier les trouverait dus le même jour.
