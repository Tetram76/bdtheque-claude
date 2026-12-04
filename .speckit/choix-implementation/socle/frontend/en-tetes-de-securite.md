---
type: Choix d'implémentation
title: 'Frontend : en-têtes de sécurité'
description: 'Politique de sécurité du contenu et interdiction de deviner le type, posées par le frontend sur chacune de ses réponses, scripts et styles en ligne autorisés par un nonce propre à la requête ; à lire pour tout script, style ou ressource d''une page, ou toute connexion qu''elle ouvre.'
applies_to:
  - 'src/Bdtheque.Frontend/Security/**'
  - 'src/Bdtheque.Frontend/Program.cs'
  - 'src/Bdtheque.Frontend/Components/App.razor'
  - 'src/Bdtheque.Frontend/Components/WelcomeScreen.razor'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-04T09:55:33Z }
---

# Frontend : en-têtes de sécurité

- **Le frontend pose lui-même ses en-têtes de sécurité, sur chacune de ses réponses** (`Security/SecurityHeaders.cs`), au moment où la réponse part : une page, un fichier statique, une redirection ou une erreur les portent toutes, même une réponse vidée en route. Le frontend est le seul conteneur exposé à Internet ([Frontend derrière le reverse proxy du NAS](../../deploiement/frontend-derriere-le-reverse-proxy-du-nas.md)) : ce qu'il ne pose pas, aucun maillon de l'application ne le pose.
  - **Alternative écartée (en-têtes posés par le reverse proxy du NAS)** : hors du dépôt, ni testés ni vérifiés par le test d'intrusion, qui attaque l'application seule ([Test d'intrusion hebdomadaire](../../../gestion-projet/depot/test-d-intrusion-hebdomadaire.md)) ; et la politique dépend des scripts que l'application écrit, dont le nonce change à chaque requête.
  - **Le reverse proxy relaie la politique sans y toucher** : nginx, sur lequel repose celui du NAS, transmet par défaut au navigateur les en-têtes de la réponse, hormis `Date`, `Server` et ses propres en-têtes (documentation de nginx, `proxy_hide_header`) ; la documentation de Synology, elle, ne garantit pas les en-têtes de son proxy. Le proxy ne doit ni retirer la politique, ce qui laisserait la page sans protection, ni en ajouter une autre, que le navigateur appliquerait en plus de celle de l'application et qui refuserait ses scripts. Le test d'intrusion ne passant pas par le proxy, la procédure d'installation fait vérifier, une fois le proxy configuré, qu'une page reçue à travers lui ne porte qu'une politique, celle de l'application.
- **Politique de sécurité du contenu** (`Content-Security-Policy`), restreinte à ce que l'application sert elle-même : scripts, styles, polices et images de son origine ; images en `data:` aussi, que dessinent les scripts d'un thème ; aucun objet embarqué ; formulaires et adresse de base vers son origine seule ; la page jamais dans un cadre (`frame-ancestors 'none'`). Un script, un style ou une connexion qui sortirait de l'application est refusé par le navigateur, ce qui borne l'effet d'une injection qui échapperait à l'encodage de Blazor.
  - **Scripts et styles en ligne autorisés par un nonce**, tiré au hasard pour chaque requête (16 octets) et porté par chacun d'eux : la carte des modules de Blazor (`ImportMap`) dans chaque page, le script et le style de l'écran d'accueil. Un composant qui écrit un script ou un style en ligne lui donne le nonce de la requête (`SecurityHeaders.NonceOf`), qui échoue si la requête n'a pas reçu la politique, plutôt que de laisser le navigateur le refuser en silence.
  - **Attributs `style` autorisés** (`style-src-attr 'unsafe-inline'`) : l'application porte des valeurs calculées par le serveur dans un attribut `style` (couleurs du jour d'un thème), et Blazor comme les scripts en posent. Un attribut `style` n'exécute rien ; sa seule portée est la présentation de l'élément qui le porte.
  - **Connexion du circuit de Blazor nommée** (`connect-src` avec `ws:` ou `wss:` et l'hôte de la requête) : tous les navigateurs ne couvrent pas le WebSocket par `'self'`. L'hôte n'est repris que s'il a la forme d'un hôte, port compris ; sinon la politique n'autorise que `'self'`, plutôt que de recopier dans l'en-tête ce que la requête a envoyé.
  - **Politique de Blazor écartée** : le rendu interactif pose par défaut sa propre politique (`frame-ancestors 'self'`) ; elle est désactivée (`ContentSecurityFrameAncestorsPolicy = null`) pour qu'une réponse n'en porte qu'une, celle-ci, que le navigateur appliquerait sinon toutes les deux.
  - **Alternative écartée (`'unsafe-inline'` pour les scripts et les styles)** : elle annule l'essentiel de la politique, qui ne bornerait plus une injection.
  - **Alternative écartée (empreintes des scripts et styles en ligne)** : la carte des modules de Blazor change avec les empreintes des fichiers à chaque construction, et l'écran d'accueil avec son contenu ; une empreinte à recalculer à chaque changement, là où le nonce n'en demande aucune.
  - **Alternative écartée (politique dans une balise `<meta>`)** : elle ne couvre ni `frame-ancestors` ni les réponses qui ne sont pas des pages.
  - **Alternative écartée (`upgrade-insecure-requests`)** : le frontend est servi en HTTP derrière le reverse proxy, qui porte seul le HTTPS ; la directive ne protège rien que le proxy n'assure déjà, et casserait un accès direct en HTTP.
- **Interdiction de deviner le type** (`X-Content-Type-Options: nosniff`) : le navigateur s'en tient au type que le frontend annonce, et n'exécute pas comme script ce qui ne l'est pas.
- **Vérifiés par les tests de bout en bout** : toute page qu'ils pilotent tourne sous la politique, et un refus de la politique que rapporte le navigateur fait échouer le test, quoi qu'il vérifie (`BrowserTest`).
