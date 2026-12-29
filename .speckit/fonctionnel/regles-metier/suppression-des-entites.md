---
type: Règle métier
title: 'Suppression des entités'
description: 'Confirmation, sa phrase d''introduction unique et les libellés de ses boutons, impact par type d''entité (édition visée comptée comme intention d''acquisition), refus ligne par ligne, natures de lien (référence, association, composition) entité par entité.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-29T09:21:00Z }
---

# Suppression des entités

Toute suppression est soumise à la **confirmation** de l'utilisateur. Son effet dépend de la nature de chaque lien qui unit l'entité supprimée au reste des données :

- **Référence** — une autre fiche désigne l'entité par l'un de ses attributs : la suppression est **refusée** tant que la référence existe (erreur métier indiquant l'impact, cf. ci-dessous).
- **Association** — simple lien sans donnée propre : la suppression est **autorisée** ; les associations disparaissent avec l'entité.
- **Composition** — élément qui fait partie de l'entité : il est **supprimé avec elle**.

La suppression n'aboutit que si aucun lien de type **Référence** ne la bloque.

**Impact de la suppression** : le message de confirmation — comme l'erreur d'une suppression refusée — indique l'impact de la suppression, c'est-à-dire le **nombre de fiches impactées, distingué par type d'entité** (ex. « utilisé par 3 séries et 12 albums », « supprime 2 éditions et 5 visuels »), dans l'ordre des types de fiche ([Ordre des types de fiche](../presentation/ordre-des-types-de-fiche.md)) : fiches qui perdent leur association avec l'entité supprimée, fiches supprimées avec elle, ou fiches qui bloquent la suppression.

- **Une édition visée est comptée comme une intention d'acquisition**, jamais parmi les éditions, comme partout ailleurs ([Intention d'acquisition](intention-d-acquisition.md)) : supprimer un album qui a 2 éditions possédées et 1 édition visée « supprime 2 éditions et 1 intention d'acquisition » ; un éditeur dont relèvent ces trois éditions est « utilisé par 2 éditions et 1 intention d'acquisition ». L'intention que l'on retire n'est pas comptée dans ce qu'elle emporte : retirer une intention sur une édition « supprime 1 visuel », celui de l'édition visée (décision de l'utilisateur, #418).
- **Une même phrase d'introduction** : la confirmation de toute suppression s'ouvre sur « La suppression est définitive. », et celle du retrait d'une intention d'acquisition sur « Le retrait est définitif. » ; ce que la suppression emporte, les associations qu'elle retire et les albums qui sortent de la collection sont dits par les lignes de l'impact, qui nomment chacune leur nature, jamais par cette phrase ([Convivialité et efficacité](../../visuel/charte-graphique/convivialite-et-efficacite.md), pas de mention redondante) (décision de l'utilisateur, #473).
- **Le verbe de l'action, du titre au bouton** (décision de l'utilisateur, #868) : le bouton qui confirme, comme le titre d'un refus, reprend le verbe de la question : « Supprimer définitivement » et « Suppression impossible » pour une suppression, « Retirer définitivement » et « Retrait impossible » pour le retrait d'une intention d'acquisition, « supprimer » pouvant laisser croire que l'album disparaît.
- **Une suppression refusée** présente une ligne par type de fiche qui la bloque, avec son nombre et ce qu'il faut faire (« 2 éditions : rattachez-les à un autre éditeur, ou supprimez-les ») ; rien d'autre ne la redit (décision de l'utilisateur, #418 : « trop long, trop de choses à lire »).

| Entité supprimée | Lien | Type | Effet |
| --- | --- | --- | --- |
| Genre | Genres d'albums et de séries | Association | Le genre est retiré de ces albums et séries. |
| Univers | Univers d'albums et de séries | Association | L'univers est retiré de ces albums et séries. |
| Univers | Univers parent de sous-univers | Référence | Refusée tant que l'univers a des sous-univers. |
| Auteur | Contributions sur des albums ou des séries | Référence | Refusée tant que l'auteur est crédité. |
| Éditeur | Éditeur d'éditions | Référence | Refusée. |
| Éditeur | Éditeur template d'une série | Référence | Refusée. |
| Éditeur | Ses collections éditeur | Composition | Supprimées avec lui. |
| Collection éditeur | Collection d'éditions | Référence | Refusée. |
| Collection éditeur | Collection template d'une série | Référence | Refusée. |
| Série | Albums rattachés | Référence | Refusée tant que la série contient des albums. |
| Série | Ses contributions template | Composition | Supprimées avec elle. |
| Album | Ses éditions (avec leurs visuels et intentions d'acquisition), ses contributions, son intention d'acquisition | Composition | Supprimés avec lui. |
| Édition | Ses visuels, son intention d'acquisition | Composition | Supprimés avec elle. Si c'était la dernière édition possédée de l'album, la confirmation signale que l'album sort de la collection. |
| Intention d'acquisition portant sur une édition | L'édition visée (non possédée), avec ses visuels | Composition | Supprimée avec elle : une édition non possédée n'existe que par son intention (cf. [Intention d'acquisition](intention-d-acquisition.md)). |
| Toute fiche | Désignée par un critère ou par la valeur par défaut d'une variable d'une recherche enregistrée (cf. [Recherche avancée](../recherche-avancee/recherche-avancee.md)) | Référence | Refusée tant qu'une recherche enregistrée la désigne, elle ou une fiche supprimée avec elle. |
| Jeton d'accès | Son historique d'utilisation et ses retours écrits (cf. [Suivi de l'utilisation](../agents-ia/suivi-de-l-utilisation.md)) | Composition | Supprimés avec lui. Pour conserver cet historique, le jeton est archivé plutôt que supprimé (cf. [Accès par jeton](../agents-ia/acces-par-jeton.md)). |
| Visuel d'édition, Contribution, Intention d'acquisition portant sur l'album, Recherche enregistrée | — | — | Hors la ligne « Toute fiche », suppression sans autre effet (le média d'un visuel est supprimé avec lui). |
