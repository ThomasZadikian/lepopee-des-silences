# Migrations EF Core en local

Les fabriques EF utilisées par `dotnet ef` et les bundles ciblent par défaut le
PostgreSQL local, sans mot de passe dans le code :

| Service | Port | Base | Variable de chaîne de connexion |
| --- | ---: | --- | --- |
| Game Engine | 5432 | `leds_game_engine` | `GAME_ENGINE_DB_CONNECTION_STRING` |
| Player | 5433 | `leds_player` | `PLAYER_DB_CONNECTION_STRING` |
| Catalog | 5434 | `leds_catalog` | `CATALOG_DB_CONNECTION_STRING` |

La vérification du modèle et la génération d’un bundle ne se connectent pas à
PostgreSQL. Pour appliquer une migration, configure la variable du service ou
utilise un fichier de mots de passe PostgreSQL privé. Avec le profil local par
défaut, la connexion utilise l’hôte `localhost` et l’utilisateur `postgres`.
Ne versionne pas les chaînes de connexion qui contiennent des identifiants.

Ce réglage concerne les outils de migration. La configuration des connexions
des services en exécution n’est pas modifiée.
