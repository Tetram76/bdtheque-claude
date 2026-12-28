---
type: Choix d'implémentation
title: 'Packages et compilation'
description: 'Versions des packages centralisées sans fichiers de verrouillage, avertissements des commentaires XML en erreur, version du SDK .NET ; à lire pour modifier les packages, les propriétés de compilation ou le SDK.'
applies_to:
  - 'Directory.Packages.props'
  - 'Directory.Build.props'
  - 'global.json'
generated: { by: claude-code/claude-opus-5-6, at: 2026-12-28T13:40:00Z }
---

# Packages et compilation

- **Versions des packages centralisées**, dépendances transitives comprises, à la racine de la solution ; restauration **sans fichiers de verrouillage**.
  - **Alternative écartée (fichiers de verrouillage, restauration verrouillée)** : le frontend porte un package implicite à la version du SDK qui restaure, si bien qu'une restauration verrouillée échoue avec tout autre SDK (`NU1004`, `dotnet/sdk` n° 48795) ; il faudrait imposer une version exacte du SDK à chaque poste et régénérer les fichiers à chaque correctif du SDK. La reproductibilité est déjà acquise par les versions exactes, nuget.org ne remplaçant jamais un package sous une même version.
- **Commentaires XML vérifiés par le compilateur, tout avertissement en erreur** : rien d'autre ne signalerait un commentaire devenu faux après une modification du code. Documenter chaque membre ou paramètre n'est pas exigé, les commentaires expliquant le pourquoi ([Qualité du code](../../gestion-projet/gouvernance/qualite-du-code.md)) ; les fichiers de documentation ne sont pas publiés.
  - **Alternative écartée (liste choisie d'avertissements en erreur)** : elle laisserait passer ceux qu'elle oublie (ex. une balise `<param>` en double).
- **Version du SDK identique dans les Dockerfiles et les workflows**, vérifiée par un test ; `global.json` n'en fixe que le minimum, pour que les postes gardent le SDK de leur environnement.
  - **Alternative écartée (version lue dans `global.json` par le workflow)** : avec une montée automatique, la version changerait sans modification du dépôt ([Mises à jour des dépendances](../../gestion-projet/depot/mises-a-jour-des-dependances.md)) ; avec une version exacte, `global.json` l'imposerait à chaque poste.
