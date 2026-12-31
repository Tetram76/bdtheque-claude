---
type: Référence visuelle
title: 'Maquettes'
description: 'Maquettes HTML autonomes, propositions de design jusqu''à l''implémentation, l''application faisant ensuite référence ; visionneuse, publication sur claude.ai, décisions finales seulement, reportées sans confirmation ; changement d''ergonomie retenu avant les maquettes de décision sur ses détails, un seul par problème, alternatives permises, tout changement visible présenté en maquette, suites du contrôle ergonomique comprises ; maquettes de décision en artefact temporaire, leur report selon la nature de la décision, et leur forme (formes de l''application, forme unique, même cas d''usage, montrer plutôt qu''expliquer, pas à pas, exploration libre) ; à lire pour toute maquette, et avant de demander toute décision visuelle.'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-31T09:12:00Z }
---

# Maquettes

Les maquettes sont des **pages HTML autonomes**, conservées dans [`maquettes/`](../maquettes) : elles s'ouvrent dans un navigateur, depuis le dépôt, sans autre ressource externe que leurs polices (Google Fonts). Leurs données sont fictives.

- [`maquettes/index.html`](../maquettes/index.html) les liste, en deux sections : **Consultation** et **Administration**.
- Chaque écran a **son dossier**, dont la page `index.html` est une **visionneuse** : elle présente ses versions **côte à côte**, une par thème en lice, à la largeur d'un écran de bureau (1440 px) ou d'un smartphone (414 px, largeur en pixels CSS d'un Pixel 10 XL), avec leurs réglages (exemple présenté, menu ouvert…). Chaque version peut aussi être agrandie, seule en pleine largeur : elle défile alors dans la hauteur de la fenêtre, ce qui montre ce qui reste figé au défilement.
- Chaque maquette est ainsi **déclinée dans le visuel de chaque thème** en lice. Le fichier de chaque écran indique ses sources.
- Le moteur d'affichage des maquettes et la visionneuse sont communs à tous les écrans ([`maquettes/shared/`](../maquettes/shared)).

## Ce que vaut une maquette

Exigence de l'utilisateur (#823) :

- **Une maquette est une proposition de design** : en la validant, l'utilisateur ne valide qu'un aspect visuel et une ergonomie partielle, jamais l'écran tel qu'il sera réalisé.
- **Après l'implémentation, l'application fait référence** : c'est l'implémentation que l'utilisateur valide ([Validation fonctionnelle](../../gestion-projet/revue-tickets/validation-fonctionnelle.md)). Un écart entre un écran réalisé et validé et sa maquette est un retard de la maquette, jamais un défaut de l'écran ni une question à poser : l'agent aligne la maquette sur l'application.
- **Le reste du `.speckit/` garde sa valeur** : cette règle ne départage que l'application et la maquette. Un écran qui s'écarte d'une exigence écrite du `.speckit/` se traite comme toute discordance ([Gouvernance documentaire](../../gestion-projet/gouvernance/gouvernance-documentaire.md)).

## Gestion des maquettes

- **Source des maquettes : le dépôt.** Les maquettes sont conçues et modifiées dans [`maquettes/`](../maquettes), et nulle part ailleurs.
- **Publication systématique sur claude.ai**, pour en faciliter la visualisation et permettre à l'utilisateur de **contrôler chaque modification** : le dossier `maquettes/` est publié tel quel comme artifact claude.ai, <https://claude.ai/artifact/ADvU1T6KZEjKQdPFCRfSAD>, toujours à cette même adresse. Chaque modification des maquettes y est republiée **dès qu'elle est faite**, avant tout commit, Pull Request ou fusion, et jamais seulement une fois fusionnée. Cette publication n'est qu'une copie de consultation : elle n'est jamais modifiée directement, et ne fait jamais foi face au dépôt.
- **Décisions finales seulement** (exigence de l'utilisateur) : les maquettes de référence, dans le dépôt comme dans leur publication, ne portent que la décision finale. Elles ne servent jamais à présenter différentes propositions, ni par un réglage qui les met côte à côte.
- **Décision déjà prise, reportée sans confirmation** (exigence de l'utilisateur, #823) : la mise à jour d'une maquette de référence qui applique une décision déjà prise n'est jamais soumise à la confirmation de l'utilisateur, même si un ticket le demande. L'agent la fait, et la publication ci-dessus lui permet de la contrôler. Seul ce qui n'est pas encore décidé lui est soumis ([Prise de décision](../../gestion-projet/gouvernance/prise-de-decision.md)).

## Maquettes de décision

Toute décision visuelle demandée à l'utilisateur se prend sur une maquette, faite avant de poser la question ([Prise de décision](../../gestion-projet/gouvernance/prise-de-decision.md)) : c'est une **maquette de décision** (exigence de l'utilisateur) :

- **Changement retenu avant les maquettes de ses détails** (exigences de l'utilisateur, #819) : tout changement d'ergonomie est d'abord proposé à l'utilisateur et retenu avec lui : le problème, le changement qui le résout, ou ses alternatives (ci-dessous), et la raison de chacun. Les maquettes de décision sur les détails du changement retenu (couleurs, alignements, positions, etc.) ne viennent qu'ensuite, **jamais avant** qu'il ait été retenu (§ Montrer plutôt qu'expliquer, pour la façon d'en montrer le rendu).
  - **Un problème, un changement** : un problème est résolu par un seul changement. Deux changements cumulés pour résoudre le même problème ne sont jamais proposés : le second est redondant (constaté, #819, suite du contrôle ergonomique : pour les données qui restent à choisir dans une fusion, une pastille sur chacune et un lien dans la barre de fusion vers la première, montrés ensemble dans la même maquette sans avoir été expliqués ni validés, le lien n'apportant rien que la pastille ne donne déjà). Des **alternatives** peuvent en revanche être proposées : plusieurs changements possibles, dont l'utilisateur ne retient qu'un. Dès que le changement, ou l'une de ses alternatives, se voit à l'écran, une maquette le présente, toujours, sans entrer dans les détails qui restent à décider ensuite ; le message dit toujours le problème et la raison de chacun.
  - **Suites du contrôle ergonomique comprises** : la session qui réalise un ticket issu du contrôle propose de même le changement, ou ses alternatives, et le fait retenir avant toute maquette de décision sur ses détails ([Contrôle ergonomique hebdomadaire](../../gestion-projet/revue-tickets/controle-ergonomique-hebdomadaire.md#classement-des-écarts)).

- **Artefact temporaire** : elle est présentée dans un artefact claude.ai temporaire, distinct de celui des maquettes de référence, qui porte les propositions soumises à la décision. Cet artefact est **supprimé une fois la décision consignée**.
- **Report dans les maquettes de référence, selon la nature de la décision** :
  - la maquette retenue entre dans les maquettes de référence ([`maquettes/`](../maquettes)) quand la décision fixe l'apparence ou la disposition d'un écran qui a, ou doit avoir, une maquette de référence : élément ajouté, déplacé ou redessiné (ex. le lien vers la saisie sur les fiches de la consultation, #658) ;
  - elle n'y entre pas quand elle n'a servi qu'à choisir un comportement, un libellé ou une option sans changer le visuel de référence de l'écran : la décision n'est alors consignée qu'en texte (ex. « Nouvelle collection », #620) ;
  - l'utilisateur n'est interrogé, au moment de consigner la décision, qu'en cas de doute **réel** sur sa nature : on ne s'invente pas de doute.
- **Formes de l'application** (exigence de l'utilisateur, #768) : une maquette de décision n'emploie que les formes d'interface que l'application a déjà, reprises telles quelles (ex. le panneau latéral par-dessus l'écran, le menu accroché sous son déclencheur) ; elle n'en invente aucune (ex. une carte flottante qui porte un formulaire, un volet qui monte du bas de l'écran).
- **Même cas d'usage** (exigence de l'utilisateur, #768) : les maquettes d'une même décision montrent toutes le même cas d'usage : le même exemple sur grand écran et sur smartphone, et les mêmes états ouverts d'une proposition à l'autre.
- **Forme unique** (exigence de l'utilisateur) : chaque option reproduit l'état actuel à l'identique et n'en change **que** l'élément sur lequel porte la décision. Toutes les maquettes de décision ont la même forme : un cas par écran ou par action, titré, en colonnes « Actuel » et « Proposé » (ou une colonne par option) de même structure. Le cadre ne montre que ce que l'application affiche : ni exemple décrit, ni libellé, ni note ou commentaire, ni mise en évidence (surlignage, couleur ou gras ajoutés), qui fausserait le rendu, mise en forme comprise. L'exemple, le même pour tous les cas, et les différences de chaque cas sont dits dans le message qui accompagne la maquette ; une version corrigée reprend la maquette entière, dans cette même forme.
- **Montrer plutôt qu'expliquer** (exigence de l'utilisateur) : une question qui porte sur un rendu (couleur, mise en évidence, disposition) se pose par des variantes visibles dans la maquette de décision, une par option et dans chaque thème, accompagnées d'un message bref qui dit quoi regarder ; jamais par une description écrite du rendu.
- **Pas à pas** (exigence de l'utilisateur, #768) : une maquette d'interaction montre comment chaque geste se fait, étape par étape, et pas seulement l'état qui en résulte.
- **Exploration libre** (exigence de l'utilisateur) : des propositions exploratoires (ex. des mises en page possibles d'un écran) ne sont tenues ni par la charte, ni par sa palette et ses polices, ni par la structure de la maquette de référence : chacune a sa propre idée directrice, son propre aspect, et des graphiques dessinés dans l'esprit de cette idée. Le `.speckit/` n'est mis à jour qu'une fois une direction choisie par l'utilisateur, en y notant tout écart à la charte. Les formes d'interface, elles, restent celles de l'application (ci-dessus).
