# Architecture de référence

**Le tome des silences - Infinite way** est le jeu web. Il est distinct du livre. Les identifiants techniques `Leds.*`, `leds_*`, les chemins de services et l'adresse du dépôt `ThomasZadikian/lepopee-des-silences` ne sont pas un deuxième nom produit : ne pas les renommer par recherche-remplacement.

## Composants et sources de vérité

| Composant | Autorité | Où commencer |
| --- | --- | --- |
| `apps/game-client` | Présentation des menus, cartes peintes d’exploration libre, scène de combat, saisie, animations et restitution des résultats. Vue 3, TypeScript, Pinia/Vue Router et Three.js. Le client ne décide pas qu'une action est valide, ni de ses dégâts. | [Routes Vue](../../apps/game-client/src/app/router/index.ts), [clients HTTP](../../apps/game-client/src/shared/api), [fonctionnalités](../../apps/game-client/src/features), [dépendances](../../apps/game-client/package.json) |
| `services/game-engine` | Simulation de la run : navigation spatiale et progression, événements, groupe et inventaire de run, combat et récompenses de run. Stockage EF Core / PostgreSQL : `leds_game_engine`. | [API de run](../../services/game-engine/src/Leds.GameEngine.Api/Controllers/RunsController.cs), [cas d’usage](../../services/game-engine/src/Leds.GameEngine.Application), [DbContext](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Persistence/GameEngineDbContext.cs) |
| `services/player` | Compte, authentification, sessions, personnages, progression et équipement persistants hors run. Stockage : `leds_player`. | [Compte](../../services/player/src/Leds.Player.Api/Controllers/AccountController.cs), [API joueur](../../services/player/src/Leds.Player.Api/Controllers/PlayersController.cs), [DbContext](../../services/player/src/Leds.Player.Infrastructure/Persistence/PlayerDbContext.cs) |
| `services/catalog` | Définitions et référentiels publiés : pièces, ennemis, PNJ, compétences, objets et autres règles. Pas de sauvegarde de run ni de fabrication du visuel Three.js. Stockage : `leds_catalog`. | [Contrôleurs](../../services/catalog/src/Leds.Catalog.Api/Controllers), [initialisation et publication](reconstruction-catalogue.md), [validateur](../../services/catalog/src/Leds.Catalog.Infrastructure/Persistence/CatalogIntegrityValidator.cs), [DbContext](../../services/catalog/src/Leds.Catalog.Infrastructure/Persistence/CatalogDbContext.cs) |

Chaque service .NET 10 a une solution `.slnx` et les couches `Api`, `Application`, `Domain`, `Infrastructure`. Placer les règles métier dans le domaine, l'orchestration dans les cas d'usage, la persistance et HTTP sortant dans l’infrastructure, et la traduction HTTP dans les contrôleurs. Les tests unitaires et d’intégration se trouvent sous `services/<service>/tests`. Les échanges entre services utilisent les contrats HTTP, pas des accès SQL interservices. [Briques communes](../../packages/shared-building-blocks) ≠ emplacement des règles métier du jeu.

Dans le Compose de livraison, aucun conteneur RabbitMQ, service indépendant `identity`, `leaderboard`, `audit-gdpr` ou `api-gateway` ne fait partie de la pile. L'entrée web est Caddy dans l'image `game-client`, pas un service `api-gateway`. Les Docker Compose du dépôt décrivent des topologies, pas la preuve d'un environnement déjà déployé.

## Frontières HTTP

Les chemins ci-dessous sont **internes aux services**. En local, Vite utilise des URL d'API dédiées. Dans l'image livrée, Caddy retire le préfixe `/game-engine`, `/player` ou `/catalog` avant transmission. Sur le réseau Compose, les API écoutent sur `:8080`; seul le client/proxy publie un port hôte. Voir le [Caddyfile](../../apps/game-client/Caddyfile), le [Dockerfile client](../../apps/game-client/Dockerfile) et le [Compose de livraison](../../deploy/compose.yml).

| Besoin | Contrat d’entrée |
| --- | --- |
| Se connecter, gérer un compte, une session ou le MFA | Player, `/api/v2/account`, voir `AccountController`. |
| Lire ou modifier une fiche joueur ou son équipement persistant | Player, `/api/v2/players`, voir `PlayersController`. |
| Démarrer, lire ou abandonner une traversée | Game Engine, `POST /api/v2/runs`, `GET /api/v2/runs/{runId}` et `POST /api/v2/runs/{runId}/abandon`. Une nouvelle traversée normale est spatiale. Les anciennes sauvegardes à nœuds restent lisibles et abandonnables ; les routes de déplacement par nœuds ont été retirées. |
| Marcher et interagir dans une pièce spatiale | Game Engine, `/api/v2/runs/{runId}/rooms/{roomId}/spatial` ; session, commandes et interactions selon la pièce. Voir le [contrat d’exploration libre](architecture-c-hall.md). |
| Commander le tour par tour latéral ou lire l’état combat | Game Engine : en exploration libre, routes de combat sous le préfixe spatial ; l’atelier emploie aussi les routes de `/api/v2/runs/{runId}/tactical-combat`. Le segment historique `tactical-combat` ne désigne pas un mode jouable sur grille. |
| Lire les définitions de jeu | Catalog, `/api/v2/catalog/*`, via les contrôleurs par type de définition. |

- **Source des données de run** : Game Engine récupère le profil et l’instantané joueur via ses [passerelles Player](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Players) ; il lit les définitions via sa [passerelle Catalog](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Catalog). Player appelle aussi Catalog pour les définitions [d’archétypes et d’équipement](../../services/player/src/Leds.Player.Infrastructure/Catalog).
- **Retour vers la progression persistante** : Game Engine dispose d’un [dispatch d’outbox](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Outbox) vers `/api/v2/internal/projections/run-outcomes`, géré par [Player](../../services/player/src/Leds.Player.Api/Controllers/InternalProjectionsController.cs). Ce chemin est HTTP et asynchrone : ne pas décrire la mise à jour des deux services comme une transaction SQL unique. Examiner les tests de projection quand on change une récompense ou une condition de fin.
- **État partagé par les vues** : un effet visuel lié à un état métier doit lire l’état de la traversée et ne pas créer une seconde sauvegarde côté scène. L’[ancien endpoint des appliques du Hall](../../services/game-engine/src/Leds.GameEngine.Api/Controllers/HallSconcesController.cs) n’est pas utilisé dans la traversée spatiale normale.

## Garde-fous de maintenance

- Distinguer une **définition** Catalog, un **état de run** Game Engine et une **progression de compte** Player. Pour chaque changement traversant ces frontières, repérer le producteur, le consommateur, les clés métier et le test qui démontre leur raccordement.
- À la création d'une action, reproduire la frontière de validation côté serveur et documenter les erreurs ou cas non ciblables ; le masquage d’un bouton ou d’une route Vue n’est pas un contrôle d’accès. L’activation de JWT dans le démarrage des API [Game Engine](../../services/game-engine/src/Leds.GameEngine.Api/Program.cs) et [Player](../../services/player/src/Leds.Player.Api/Program.cs) ne vaut pas contrôle d’autorisation ou de propriété sur tous les contrôleurs. Vérifier ces garanties route par route avant toute exposition.
- Caddy filtre les routes Player internes et l'en-tête de service entrant ; ne jamais désactiver ce filtre pour un besoin d’UI. Le serveur du jeu et Player configurent séparément la clé de service. Ne jamais copier clés, jetons, secrets de seed ou chaînes d’accès réelles dans les documents ou tests.
- Ne pas maintenir un ancien mode par défaut pour préserver des sauvegardes locales. Cela n’autorise ni une suppression automatique des données, ni une migration mal définie : voir [Vérification et livraison](verification-et-livraison.md).


### Vestiaire du Hall

L’équipement de cette campagne est un cas de progression porté par le Game Engine : les compagnons du Hall peuvent ne pas avoir d’instance Player. La dernière traversée normale résolue du même compte conserve le vestiaire, ses emplacements et la réserve de forge. La projection relit seulement les lignes d’inventaire détenues et les affectations d’équipement, sans charger l’ancien graphe. Le moteur réassocie les héros par définition Catalogue, alloue des identifiants locaux distincts et recalcule leurs effets au démarrage. Aucun double écrit dans Player ; aucune importation depuis les modes développeur.
