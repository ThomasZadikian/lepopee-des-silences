# Le tome des silences - Infinite way

Roguelite narratif sur navigateur PC. Le jeu est un projet distinct du livre *Le Regard d’Élise*, même s’il réemploie l’univers du Palais. Le nom public est **Le tome des silences - Infinite way** ; l’adresse GitHub et les identifiants techniques `Leds.*` ne changent pas.

**État de `feature/room-2` : le Hall et le Palier sont jouables en traversée normale dans le lanceur local.**
Le Veilleur, le Porteur de Plateau et la Sentinelle du Seuil composent les rencontres ordinaires du Hall ; le Majordome a sa propre rencontre. Quatre départs donnent huit itinéraires de huit étapes, avec un Repos facultatif, une halte près de la sortie et un Comptoir facultatif à l’entrée. Le Comptoir ne vend que le Reste de thé s’il est disponible, sans puiser dans les anciens stocks. À la porte principale, le premier duel scénarisé de Him’Lit se termine sans victoire ni butin ; les héros reprennent la traversée à 1 PV et retrouvent leur vitalité au premier passage vers le Palier. Aucun équipement n’est requis. Selon la génération et le chemin, une à trois portes latérales s’ajoutent au parcours et ramènent provisoirement à l’entrée d’un nouveau Hall.
Le Palier propose trois voies de cinq étapes. Les destinations latérales restent soumises au Catalogue ; la traversée reste possible avec un retour temporaire au Hall. Le combat scénarisé du Tome reste à intégrer. Voir [la note de version en préparation](docs/patch-notes/0.0.2-le-palier.md).
Les anciens objets, sorts, ennemis et butins ne sont pas réinjectés, et le démarrage ne supprime ni les anciennes données ni les sauvegardes.

**Jalon :** [Infinite Way V0.0.1 - Le hall](docs/patch-notes/0.0.1-le-hall.md), intégré à `develop` via la [PR #219](https://github.com/ThomasZadikian/lepopee-des-silences/pull/219). L’intégration Git ne constitue pas une mise en production.

## Lancer le projet en local sur Windows

Installe le SDK .NET indiqué dans [global.json](global.json), Node.js 24 et Docker Desktop. Démarre Docker Desktop, puis exécute à la racine :

```powershell
.\scripts\dev\start-dev.ps1
```

Le script installe le client, démarre les trois bases PostgreSQL et les API, applique les migrations et prépare le Catalogue de travail. Le client est accessible sur [localhost:5173](http://localhost:5173). Pour arrêter : `.\scripts\dev\stop-dev.ps1`.

Les comptes de test locaux couvrent les rôles joueur, développeur et administrateur. Utilise les identifiants configurés par ton environnement de développement et configure le MFA au premier accès. Les identifiants ne sont pas publiés dans cette documentation.

Pour jouer : **Jouer → Nouvelle traversée** depuis le Seuil. Avec un compte
développeur, **Au seuil du Palais** depuis l’Île mène à la même traversée.
L’Île conserve son configurateur isolé, sans butin ni progression du compte.
Une nouvelle traversée du Hall réunit le Porteur, Mina, Thomas et Mané.
Depuis la carte, **Carnet → Équipe → Talents** permet de choisir ou de retirer
les talents du Porteur, de Mina, de Thomas et de Mané avant le prochain combat.
La sélection reste propre à la traversée. Voir [talents en traversée](docs/sfd/110-talents-en-traversee.md).
Le menu **Sorts** du Porteur contient sa **Contre-garde** innée. Les talents sélectionnés dans l’atelier modifient ce sort ; la sélection d’attaques ne change que les adversaires. Les héros ne reçoivent aucun sort de démonstration. Cette session ne donne ni butin ni progression au compte. Le lanceur conserve les volumes et les clés locales. N’efface pas de base ou de données de profil pour mettre le projet à jour sans décision explicite.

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
