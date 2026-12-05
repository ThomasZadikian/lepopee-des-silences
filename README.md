# Le tome des silences - Infinite way

Roguelite narratif sur navigateur PC. Le jeu est un projet distinct du livre *Le Regard d’Élise*, même s’il réemploie l’univers du Palais. Le nom public est **Le tome des silences - Infinite way** ; l’adresse GitHub et les identifiants techniques `Leds.*` ne changent pas.

Le Hall ouvre une traversée à embranchements. Chaque nœud choisi déclenche un événement, et les branches se rejoignent avant les portes. En combat, l’équipe joue de profil et au tour par tour. Le Carnet du Pèlerin regroupe Équipe, Besace, Lois, Journal et Pause sans quitter la carte. Le code génère les décors et les figures, avec un repli sans WebGL.

**Branche de travail :** `feature/infinite-way`. Le jalon Hall 0.1 n’est pas une mise en production.

## Jouer en local sur Windows

Installe le SDK .NET indiqué dans [global.json](global.json), Node.js 24 et Docker Desktop. Démarre Docker Desktop, puis exécute à la racine :

```powershell
.\scripts\dev\start-dev.ps1
```

Le script installe le client, démarre les trois bases PostgreSQL et les API, applique les migrations et charge le Catalogue. Le client est accessible sur [localhost:5173](http://localhost:5173). Pour arrêter : `.\scripts\dev\stop-dev.ps1`.

En développement uniquement, le mot de passe des comptes de test ci-dessous est `local-development-only`. Configure le MFA au premier accès.

| Compte local | Profil |
| --- | --- |
| `player@leds.test` | Traversée normale |
| `developer@leds.test` | Île des développeurs |
| `admin@leds.test` | Administrateur |

Dans l’Île des développeurs, **DevTools** est près de **Session**, sur la carte et en combat. Le jeton local est affiché par le lanceur ; ne le partage pas. Le lanceur conserve les volumes et les clés locales. N’efface pas de base ou de données de profil pour mettre le jeu à jour sans décision explicite.

## Développer et documenter

Commence par le [portail documentaire](docs/README.md) et les [règles de travail du dépôt](AGENTS.md). Une [SFD Markdown](docs/sfd/) décrit le comportement actuel ; les guides de référence décrivent comment l’étendre sans contredire le jeu.

| Dossier | Responsabilité | Port API local |
| --- | --- | ---: |
| `apps/game-client` | Client Vue 3, TypeScript, Vite et Three.js | 5173 |
| `services/game-engine` | Graphe, traversées, événements et simulation de combat | 5187 |
| `services/player` | Comptes, sessions, personnages, équipement durable, progression | 5189 |
| `services/catalog` | Définitions et contenu versionné | 5193 |

Voir [les vérifications et la livraison](docs/reference/verification-et-livraison.md) avant toute promotion. Aucun passage automatique vers une branche ou un environnement n’est une autorisation de livrer. Le sujet est distinct du lancement local.

## Licence

Le code est sous [AGPL-3.0-only](LICENSE). Les noms, l’univers narratif, les personnages, les textes et les éléments créatifs sont traités séparément dans la [notice](NOTICE.md).
