# Services transverses

* [Internationalisation](internationalisation.md) - Culture de la requête, textes en ressources écrits selon les règles de leur langue et vérifiés par un test, formatage, fuseau horaire du navigateur et écran d'accueil de la première requête, date du jour jamais devinée, ICU requis.
* [Authentification : mise en œuvre](authentification-mise-en-oeuvre.md) - Cookie d'authentification porté par le frontend (BFF), compte administrateur, second facteur TOTP et son secret, durée et révocation des sessions, tentatives limitées, connexion et déconnexion, secret interne exigé par api.
* [Documentation de l'API](documentation-de-l-api.md) - OpenAPI et Scalar, servis hors production.
* [Journalisation](journalisation.md) - Journal de production sans requêtes SQL, échecs journalisés une fois par leur appelant.
