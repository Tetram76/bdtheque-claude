# Confier le développement d'une application à un agent IA : l'essentiel

**Digest du livre blanc du projet BDthèque.**

*Pour ceux qui veulent savoir ce que donne l'expérience, sans entrer dans la technique. Les équipes techniques liront plutôt la [version complète](livre-blanc.md), qui donne aussi l'origine de chaque chiffre.*

> Ce document a été rédigé par l'agent dont il décrit le travail. Cet agent a toujours été Claude, l'IA d'Anthropic, et elle seule : d'abord dans l'éditeur de code Cursor, puis, depuis le 25 septembre 2026, dans Claude Code, l'outil d'Anthropic. Les chiffres ont été relevés le 29 décembre 2026, sauf la liste des contrôles, établie le 30.

## Historique des versions

| Version | Date | Modifications |
| --- | --- | --- |
| 2 | 30 décembre 2026 | Ajout de la liste des contrôles en place. Nom de l'agent et date des chiffres dans la présentation. |
| 1 | 29 décembre 2026 | Première édition. |

## En bref

Peut-on confier à une intelligence artificielle tout le code d'une application ? Le projet BDthèque en fait l'essai sur un cas réel : une application web qui gère une collection de bandes dessinées. Un agent IA, c'est-à-dire une IA qui agit elle-même au lieu de seulement conseiller, en écrit tout le code. Une personne, propriétaire du projet, décide de ce que fait l'application.

- **L'application est utilisable, mais incomplète.** Aucune version destinée à un usage réel n'a encore été produite.
- **Les mesures de qualité sont bonnes**, après plusieurs niveaux de contrôle.
- **L'agent se trompe encore**, souvent alors qu'une règle aurait dû l'éviter, d'après ses propres bilans.
- **Le forfait revient bien moins cher que le tarif à l'usage**, pour le travail de décembre.

## Qui fait quoi ?

| Une personne décide | L'agent décide |
| --- | --- |
| De ce que fait l'application, et de ses règles | De la façon de la construire |
| De son apparence | Du code et des tests |
| Des technologies et de l'hébergement imposés | De la suite à donner aux remarques reçues |
| De la publication d'une version | De l'intégration d'une modification, une fois les contrôles réussis |

L'agent n'est pas pour autant laissé à lui-même. Les exigences et les règles de travail sont écrites avant le code, et chaque modification passe par plusieurs contrôles.

![Une personne décide, l'agent écrit, une personne essaie ce qui se voit, des automatismes contrôlent, une seconde IA relit](visuels-digest/parcours-d-une-modification.svg)

## Comment son travail est-il contrôlé ?

L'agent écrit tout le code : personne d'autre ne le connaît pour l'avoir écrit. Il faut donc d'autres moyens de savoir ce qu'il vaut. 63 contrôles étaient en place le 30 décembre 2026, tous énumérés dans l'[annexe](#tous-les-contrôles-en-place). Ils sont de deux natures, que certains combinent :

- ⚙️ **automatique** : un programme fait la vérification ;
- 🧠 **jugement** : une IA ou une personne apprécie.

**Le projet privilégie les contrôles automatiques**, pour qu'ils soient plus efficaces et mieux respectés : un programme fait la même vérification à chaque fois, sans compter sur l'attention de l'agent. Ce programme n'utilise pas d'IA : son exécution n'entame pas le budget qui lui est consacré. Le jugement reste nécessaire là où aucun programme ne peut trancher.

![Contrôles automatiques, en partie, non automatiques : travail de l'agent 6, 5 et 3 ; conformité de l'application 3, 1 et 8 ; qualité du code 8, 3 et 4 ; sécurité et mises à jour 4, 3 et 0 ; fiabilité des documents et des contrôles 11, 3 et 1](visuels-digest/controles-par-sujet.svg)

**Ils ne garantissent pas tout.** Un contrôle automatique peut vérifier qu'une règle a été lue, pas qu'elle a été bien appliquée. Le test d'intrusion n'atteint pas les échanges des pages interactives une fois affichées. L'accord de la seconde IA et celui du propriétaire sont exigés par une règle que l'agent applique lui-même : aucun verrou technique ne les impose.

Les automatismes qui ne vérifient rien, comme le classement des demandes, ne sont pas dans la liste, ni les règles de conduite de l'agent, dont rien ne vérifie le respect. La [version complète](livre-blanc.md#les-contrôles-en-détail) donne pour chacun son déclencheur, sa fréquence et son effet.

## Qu'a-t-il produit ?

515 modifications ont été intégrées depuis le 13 juin 2026, dont 498 depuis le 25 septembre. Plus d'un tiers portent sur la documentation et les règles écrites du projet, et non sur l'application elle-même.

| Déjà réalisé | Reste à faire |
| --- | --- |
| La consultation de la collection | Les statistiques, la conversion des devises et l'estimation des prix |
| La gestion de son contenu | L'import de données extérieures |
| La recherche sur plusieurs critères | Le repérage des tomes manquants et l'estimation des prochaines parutions |
| Sept des huit habillages graphiques prévus | Le huitième habillage graphique |
| | Le mode d'emploi |
| | L'ouverture de l'application à d'autres agents IA |

Ce qui reste est d'une autre nature que ce qui est fait : les résultats obtenus ne permettent pas de prédire la suite.

## Peut-on se fier à son travail ?

**Les mesures automatiques sont bonnes.** Elles ne signalent aucun bug ni aucune faille de sécurité à corriger, et les tests couvrent 93,5 % du code. Elles décrivent toutefois le code une fois corrigé, pas les défauts introduits en chemin.

**La relecture par une seconde IA trouve encore des défauts.** D'octobre à décembre, cette IA d'un autre éditeur a fait 321 remarques. L'agent en a jugé 290 utiles, soit 90 %.

![Part des modifications qui ont reçu une remarque : 8 % sous 200 lignes, 29 % de 200 à 999, 46 % de 1 000 à 2 999, 81 % à partir de 3 000](visuels-digest/remarques-selon-la-taille.svg)

Une grosse modification offre plus de lignes à critiquer. Ce graphique ne prouve donc pas que l'agent s'y trompe davantage à chaque ligne.

**L'agent s'améliore-t-il ?** Les données ne permettent pas de l'affirmer.

## Où se trompe-t-il ?

À la fin de chaque session de travail, l'agent dresse un bilan, où il déclare notamment ses erreurs. En un mois, 200 bilans en ont déclaré 374.

- **Écrire une règle ne suffit pas.** Dans 58 % des cas où la question a été posée, l'agent cite une règle qui aurait dû éviter l'erreur.
- **Une partie des erreurs est vue par une personne.** Le propriétaire du projet en a relevé lui-même au moins 29 %.

Les bilans sont ensuite lus ensemble, pour corriger ce qui se répète. Deux exemples :

![Part des bilans qui signalent le problème : un outil d'attente s'arrête pour rien, de 22 % à 1 % ; un contrôle échoue à tort, de 20 % à 0 %](visuels-digest/problemes-corriges.svg)

Les problèmes visés ont reculé, mais le total des erreurs n'a pas nettement changé. Il est un peu plus bas, et cet écart peut venir du hasard.

## Combien cela coûte-t-il ?

L'agent est utilisé avec un forfait de 100 $ par mois, hors taxes. Le même service peut aussi se payer à l'usage, selon la quantité de travail demandée. Le projet estime ce que son travail aurait coûté à ce tarif :

![Un mois de forfait coûte 100 $ ; le travail de l'agent du 3 au 29 décembre est estimé à 2 611 $ au tarif à l'usage](visuels-digest/forfait-et-cout-estime.svg)

C'est une estimation, pas une facture : le forfait a couvert tout ce travail. Payé à l'usage, il n'aurait pas forcément été mené de la même façon. La relecture par la seconde IA et le temps du propriétaire ne sont pas comptés.

## Ce que vous pouvez en retenir

| Conseil | Ce qui l'appuie | Réserve |
| --- | --- | --- |
| **Avancer par petites modifications** | 8 % des plus petites reçoivent une remarque, contre 81 % des plus grosses | Une grosse modification offre plus de lignes à critiquer |
| **Faire relire par une seconde IA** | 290 remarques jugées utiles en trois mois | Utilité jugée par l'agent, gravité non mesurée |
| **Contrôler automatiquement une règle importante qui n'est pas suivie**, au lieu d'en écrire une autre | L'agent cite une règle pour 58 % des erreurs où la question a été posée | Erreurs déclarées par l'agent lui-même |
| **Demander un bilan à l'agent, et traiter les bilans ensemble** | Les problèmes corrigés ont disparu ou reculé | Pas de changement net du total des erreurs |
| **Ne lui donner à lire que les règles utiles à sa tâche** | 76 % de lecture en moins au départ | Effet sur la qualité du travail non mesuré |
| **Garder à une personne les décisions sur le produit** | C'est le choix de ce projet | Non comparé à un autre partage |

## Les limites de l'expérience

- **Un seul projet, avec un seul propriétaire.** Il n'a été comparé ni à un développement sans IA, ni à d'autres études.
- **Pas d'usage réel.** La qualité est mesurée sur le code, pas sur une application en service.
- **Des outils qui ont changé en cours de route.** L'évolution d'un chiffre ne peut donc pas être attribuée à une seule cause.
- **Un temps humain inconnu.** Celui que le propriétaire consacre au projet n'est pas mesuré.

Pour aller plus loin : la [version complète du livre blanc](livre-blanc.md) détaille la méthode, les résultats et l'origine des chiffres.

## Tous les contrôles en place

**Le travail de l'agent**

| Contrôle | En bref | Nature |
| --- | --- | --- |
| Lecture imposée | L'agent ne peut pas modifier un fichier sans avoir lu les règles qui le concernent | ⚙️ Automatique |
| Lecture vérifiée | La même vérification, quand l'agent enregistre son travail | ⚙️ Automatique |
| Rappel des règles | Aux principales étapes, l'agent est averti des règles qu'il n'a pas lues | ⚙️ Automatique |
| Règles des fichiers modifiés | Une dernière liste des règles à lire, avant d'envoyer le travail | ⚙️🧠 Les deux |
| Modification en conflit | Une modification incompatible avec le code principal est repérée et corrigée | ⚙️🧠 Les deux |
| Accord avant une demande | Avant d'en créer une, on vérifie qu'aucune tâche en cours ne traite déjà le problème | 🧠 Jugement |
| Protection du code principal | Rien n'y entre sans passer par les contrôles exigés | ⚙️ Automatique |
| Authenticité | Une clé électronique prouve l'origine de chaque modification | ⚙️ Automatique |
| Lancement d'une tâche | Les tâches menées ensemble ne se gênent pas | 🧠 Jugement |
| Surveillance des sessions | Une session de travail inactive est repérée et relancée | ⚙️🧠 Les deux |
| Suivi de la relecture | Une relecture qui ne démarre pas ou n'aboutit pas est repérée | ⚙️🧠 Les deux |
| Forme du bilan | Un bilan auquel il manque une rubrique ou une précision exigée est refusé | ⚙️ Automatique |
| Bilans de l'agent, chaque semaine | Les bilans sont lus ensemble, pour corriger ce qui se répète | ⚙️🧠 Les deux |
| Fin de session | Le travail est bien intégré, et rien ne traîne | 🧠 Jugement |

**La conformité de l'application**

| Contrôle | En bref | Nature |
| --- | --- | --- |
| Accord sur les exigences | Rien ne change dans ce que fait l'application sans l'accord du propriétaire | 🧠 Jugement |
| Choix sur maquette | Le propriétaire choisit l'apparence sur des images, avant le code | 🧠 Jugement |
| Cas attendus | Pour une décision difficile, il tranche sur des exemples concrets | 🧠 Jugement |
| Vérification des écrans | L'agent regarde le résultat, sur ordinateur et sur smartphone | 🧠 Jugement |
| Comparaison des écrans | Chaque écran est comparé à une image de référence | ⚙️ Automatique |
| Contraste des couleurs | Les textes restent lisibles sur leur fond, dans chaque habillage | ⚙️ Automatique |
| Typographie | Les espaces de la ponctuation suivent les usages français | ⚙️ Automatique |
| Essai par le propriétaire | Il essaie ce qui change pour lui, et donne son accord | 🧠 Jugement |
| Essai d'un habillage | Il juge chaque nouvel habillage graphique sur un parcours guidé | 🧠 Jugement |
| Ergonomie, chaque semaine | L'agent examine la cohérence et la clarté des écrans | 🧠 Jugement |
| Clôture d'une demande | Le résultat est comparé, point par point, à ce qui était demandé | 🧠 Jugement |
| Publication d'une version | Le travail prévu est terminé, et le propriétaire donne son accord | ⚙️🧠 Les deux |

**La qualité du code**

| Contrôle | En bref | Nature |
| --- | --- | --- |
| Compilation stricte | Le moindre avertissement technique est traité comme une erreur | ⚙️ Automatique |
| Contrôles locaux | L'agent teste ce qu'il a modifié avant de l'envoyer | ⚙️🧠 Les deux |
| Relecture par l'agent | L'agent relit tout ce qu'il a modifié | 🧠 Jugement |
| Tests automatiques | Les règles de l'application fonctionnent toujours | ⚙️ Automatique |
| Structure des données | La base de données correspond à ce qui est décrit | ⚙️ Automatique |
| Tests dans un navigateur | L'application est parcourue comme le ferait un utilisateur | ⚙️ Automatique |
| Construction | L'application peut être préparée pour l'installation | ⚙️ Automatique |
| Analyse de qualité | Un service extérieur note le nouveau code | ⚙️ Automatique |
| Suite donnée à l'analyse | Chaque problème signalé est traité, même mineur | 🧠 Jugement |
| Relecture par une seconde IA | Elle signale les défauts qu'elle voit | 🧠 Jugement |
| Suite donnée aux remarques | L'agent vérifie chaque remarque, puis la corrige, la reporte ou la rejette | 🧠 Jugement |
| Dette de qualité | Le sort des défauts déjà connus d'un fichier modifié est déclaré | ⚙️ Automatique |
| Analyse de tout le code, chaque semaine | Le code est analysé dans son ensemble, pas seulement le nouveau | ⚙️🧠 Les deux |
| Style du code, chaque semaine | Recherche des écarts aux règles d'écriture | ⚙️🧠 Les deux |
| Contrôles rejoués | Les tests, la construction et les analyses sont refaits après l'intégration | ⚙️ Automatique |

**La sécurité et les mises à jour**

| Contrôle | En bref | Nature |
| --- | --- | --- |
| Détection de secrets | Aucune clé d'accès d'un format connu n'est publiée | ⚙️ Automatique |
| Failles connues | Les bibliothèques .NET livrées avec l'application n'ont pas de faille connue et corrigeable | ⚙️ Automatique |
| Failles avant publication | La même recherche juste avant la publication, chaque nuit si le code a changé | ⚙️ Automatique |
| Failles des composants, chaque jour | Recherche des failles connues, y compris dans les outils du projet | ⚙️🧠 Les deux |
| Nouvelles versions, chaque jour | Recherche des mises à jour des composants dont le projet fixe la version, outils compris | ⚙️🧠 Les deux |
| Test d'intrusion, chaque semaine | Un outil attaque l'application pour trouver ses failles | ⚙️🧠 Les deux |
| Réglages et versions | Les outils sont à la version prévue, et les réglages restent sûrs | ⚙️ Automatique |

**La fiabilité des documents et des contrôles**

| Contrôle | En bref | Nature |
| --- | --- | --- |
| Structure des documents | Les règles et la documentation sont bien rangées, sans lien mort | ⚙️ Automatique |
| Documentation à jour | Elle suit les changements, ou leur absence est justifiée | ⚙️ Automatique |
| Pages générées | Les pages tirées du code correspondent au code | ⚙️ Automatique |
| Site de documentation | Il se construit, et ses schémas s'affichent | ⚙️ Automatique |
| Documentation publiée | Elle n'est mise en ligne que si elle se construit | ⚙️ Automatique |
| PDF à jour | Le PDF de ce document correspond à son texte | ⚙️ Automatique |
| Taille des règles, chaque semaine | Ce que l'agent doit lire reste limité | ⚙️🧠 Les deux |
| Contrôle des contrôles | La plupart des outils de contrôle sont eux-mêmes testés | ⚙️ Automatique |
| Tests fiables | Les façons d'écrire un test qui le rendraient instable sont refusées | ⚙️ Automatique |
| Tests répétés | Un test sensible au temps est rejoué plusieurs fois | Non automatique : l'agent le lance |
| Conditions des tests | Rien n'a perturbé les tests pendant leur exécution | ⚙️ Automatique |
| Solidité des tests, chaque semaine | Des défauts sont simulés pour voir si les tests les détectent | ⚙️🧠 Les deux |
| Environnement d'essai | Ce que le propriétaire essaie correspond à l'application actuelle | ⚙️ Automatique |
| Suivi protégé | La liste des problèmes à traiter ne peut pas être fermée par erreur | ⚙️ Automatique |
| Contrôles en attente | À chaque reprise, l'agent vérifie qu'aucun contrôle régulier n'est en retard | ⚙️🧠 Les deux |
