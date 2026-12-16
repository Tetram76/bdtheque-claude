---
type: Choix d'implémentation
title: 'Accès à la base existante (Firebird)'
description: 'Accès à la base Firebird par le Firebird embarqué et l''ICU du dossier fourni, vérifiés, les kits officiels en recours, toujours sur une copie, UDF et procédures de fichiers jamais exécutées ; pistes déjà explorées ; à lire pour la reprise des données.'
generated: { by: claude-code/claude-opus-5-5, at: 2026-12-16T14:53:57Z }
---

# Accès à la base existante (Firebird)

La base est fournie dans un dossier qui contient ce qu'il faut pour s'y connecter ([Base existante](../../contraintes-techniques/reprise-donnees/reprise-des-donnees.md#base-existante)). Les traitements de la reprise lisent la base avec ce **Firebird embarqué et cette ICU**, ceux de la production : les collations `UTF8_FR*`, qui exigent l'ICU 52 de l'application existante, se chargent telles quelles, la base n'est pas modifiée, les requêtes suivent l'ordre français de la production, et rien n'est à télécharger ni à installer. Des essais de l'utilisateur ont montré qu'un agent s'y connecte sans rien d'autre que ce dossier : aucune méthode de connexion ne lui est prescrite au-delà des règles ci-dessous. L'écriture de la reprise dans la nouvelle application par la couche MCP est envisagée, sans être statuée ([Reprise des données](../../contraintes-techniques/reprise-donnees/reprise-des-donnees.md)).

- **Éléments fournis vérifiés, kits officiels en recours** (exigence de l'utilisateur) : les éléments du dossier sont vérifiés avant d'être employés. S'ils ne sont pas suffisants ou ne correspondent pas, les kits officiels **peuvent** être utilisés : Firebird 2.5.9 embarqué ([`Firebird-2.5.9.27139-0_x64_embed.zip`](https://github.com/FirebirdSQL/firebird/releases/download/R2_5_9/Firebird-2.5.9.27139-0_x64_embed.zip), `isql` et `gstat` venant du kit complet de la même release, [`Firebird-2.5.9.27139-0_x64.zip`](https://github.com/FirebirdSQL/firebird/releases/download/R2_5_9/Firebird-2.5.9.27139-0_x64.zip)) et ICU4C 52.1 Win64 ([`icu4c-52_1-Win64-msvc10.zip`](https://sourceforge.net/projects/icu/files/ICU4C/52.1/icu4c-52_1-Win64-msvc10.zip/download), qui exige le [redistribuable Visual C++ 2010 x64](https://download.microsoft.com/download/1/6/5/165255E7-1014-4D0A-B094-B6A430A6BFFC/vcredist_x64.exe) s'il est absent du poste). Ils donnent le même accès, collations d'origine comprises.
- **Alternative écartée (attributs spécifiques des collations effacés sur la copie, avec l'ICU 3.0 des kits officiels)** : rend la base lisible, mais modifie ses métadonnées et remplace l'ordre français par l'ordre `UNICODE` générique.

## Règles de lecture

- **Toujours sur une copie** de la base : Firebird écrit dans son fichier même pour une lecture.
- **UDF** : une UDF qui renvoie un `CSTRING(32767)` est interrogée seule dans sa requête, plusieurs dépassant la taille d'un message Firebird. Les UDF et procédures qui agissent sur le système de fichiers ne sont jamais exécutées, et un paramètre `FILTRE` ne reçoit que des conditions écrites par l'agent.
- **Sortie en UTF-8 dans un fichier**, relu en UTF-8 : les caractères accentués ne dépendent pas de l'encodage de la console.

## Pistes déjà explorées

À ne pas refaire (résultat constaté → enseignement) :

- **ICU 3.0 des kits officiels Firebird 2.5.9** : `COLLATION UTF8_FR_CI_AI … is not installed`, même pour un `count(*)` → l'obstacle est la version d'ICU, pas les données ; aucun ajustement de collation (`LOCALE` recréée : `Invalid collation attributes`) ne remplace ICU 52.
- **Version ODS lue dans l'en-tête du fichier** : seul l'ODS majeur (11), qui ne distingue pas Firebird 2.0, 2.1 et 2.5 → `gstat -h` donne la version complète (11.2).
- **Classe de caractères dans `LIKE`** (`'%[[]%'`, syntaxe SQL Server) : aucune ligne → dans Firebird, `[` est littéral dans `LIKE`.
