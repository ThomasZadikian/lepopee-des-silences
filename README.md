# L’épopée des silences · Infinite Way 0.1

Roguelite narratif sur navigateur PC, inspiré du Palais de *L’Épopée des silences*. **Infinite Way 0.1** fige le Hall, le parcours par nœuds et le combat de profil. C’est un jalon de développement sur `feature/infinite-way`, pas une version déployée.

## Ce qui est jouable

- **Exploration.** Le Hall s’étend sur six rangées, dont cinq d’événements et une de sorties. Chaque choix déclenche un événement ; les branches se rejoignent avant les portes du Catalogue. Survole un nœud ou place le focus dessus pour prévisualiser le trajet. Le jeu sauvegarde le nœud atteint et le cadrage du Hall. Le combat se déroule dans le même décor du Hall : tu peux changer l’éclairage dans les deux modes. Les autres pièces utilisent aussi le graphe, avec une présentation plus simple.
- **Combat.** Les rencontres se jouent de côté, au tour par tour. Un groupe peut compter jusqu’à quatre alliés ; les rencontres ordinaires tirent d’un à trois ennemis en privilégiant ceux de la pièce. Les rangs Avant, Milieu et Arrière limitent la portée des attaques physiques. Changer de rang coûte l’action du tour. Les choix ennemis sont annoncés, chaque impact s’affiche séparément et le journal identifie sa source et affiche la description du sort au survol ou au focus.
- **Événements et progression.** Les PNJ, marchands, repos, souvenirs, objets, malédictions, récompenses et équipements sont toujours en jeu. Le Catalogue fournit le contenu ; le Game Engine valide les événements et les combats ; Player conserve les comptes, les personnages et la progression durable.
- **Rendu.** Le décor et les personnages sont générés par code avec Three.js/WebGL 2, avec un repli sans WebGL. Le réglage **Animations** peut désactiver les déplacements visuels et les effets sans masquer les informations utiles.

Voir le [guide Infinite Way](docs/design/infinite-way.md). Le [Carnet du Pèlerin](docs/design/carnet-menus.md) rassemble **Équipe**, **Besace**, **Lois**, **Journal** et **Pause** sans quitter la carte. Appuie sur **Échap** pour retrouver la traversée. La navigation libre et le combat sur grille ne sont plus jouables ; l’ancien Atelier de cartes est retiré. L’Île des développeurs reste accessible en local et utilise le système actuel.

## Jouer en local sur Windows

Installe le SDK .NET indiqué dans [global.json](global.json), Node.js 24 et Docker Desktop. Ouvre Docker Desktop, puis exécute depuis la racine du dépôt :

```powershell
.\scripts\dev\start-dev.ps1
```

Le script installe les dépendances, démarre les trois bases PostgreSQL et les API, applique les migrations et charge le Catalogue. Le client s’ouvre sur [localhost:5173](http://localhost:5173). Connecte-toi, sélectionne un personnage, puis choisis **Nouvelle traversée**.

| Compte local | Profil |
| --- | --- |
| `player@leds.test` | Joueur |
| `developer@leds.test` | Développeur, accès à l’Île des développeurs |
| `admin@leds.test` | Administrateur |

Le mot de passe de ces comptes jetables est `local-development-only`. Le MFA doit être configuré lors de la première connexion. Ces comptes ne sont créés qu’en développement. Le lanceur conserve les volumes et les clés locales : ne remplace pas la clé MFA si tu veux retrouver les authentificateurs déjà enrôlés. Pour arrêter la session, lance `.\scripts\dev\stop-dev.ps1`.

Pour les **DevTools**, connecte-toi avec le compte développeur ou administrateur, puis ouvre **Jouer → Île des développeurs**. Sur l’Île, le bouton **DevTools** se trouve en haut à droite, près de **Session**, sur le plateau comme en combat. Les onglets **Sorts** et **Objets** donnent accès aux sorts et équipements de test. Au premier accès, colle le jeton local affiché par le script de démarrage. Il est conservé entre deux lancements ; ne le partage pas. Les commandes de test ne s’appliquent qu’à ta sandbox, pas aux traversées normales.

**Sauvegardes.** Une traversée Infinite Way avec le combat de profil reste compatible. La migration clôt les anciennes parties sur grille et les essais de l’Atelier encore ouverts, sans effacer les comptes, les personnages ni les tables de progression. Elle retire les données propres à la grille. Pour revenir à une version sur grille avec les anciennes données, il faut une sauvegarde de la base faite avant migration ; le lanceur ne supprime pas les volumes.

## Structure

| Dossier | Responsabilité | Port local |
| --- | --- | --- |
| `apps/game-client` | Client Vue 3, TypeScript, Vite et Three.js | 5173 |
| `services/game-engine` | Graphe, état des traversées, événements et simulation de combat | 5187 |
| `services/player` | Authentification, personnages, équipement et progression durable | 5189 |
| `services/catalog` | Contenu versionné : pièces, ennemis, compétences, objets, PNJ et lois | 5193 |
| `packages/shared-building-blocks` | Primitives techniques partagées | — |
| `deploy`, `scripts/dev` | Configuration de livraison et outils locaux | — |

Chaque service possède sa base PostgreSQL. Le client envoie des intentions ; il ne décide ni de la légalité d’un chemin ni du résultat d’un combat. Le dépôt contient aussi des dossiers réservés à de futurs portails et services. Les spécifications de l’ancienne grille dans `docs/design` sont des archives, pas des guides d’implémentation.

## Vérification

```powershell
dotnet test services/game-engine/Leds.GameEngine.slnx
dotnet test services/catalog/Leds.Catalog.slnx
dotnet test services/player/Leds.Player.slnx
npm --prefix apps/game-client ci
npm --prefix apps/game-client test
npm --prefix apps/game-client run build
```

Les tests d’intégration qui utilisent Testcontainers nécessitent Docker. Le workflow [CI](.github/workflows/ci.yml) regroupe les vérifications par service, le client et la cohérence EF. La [procédure des migrations locales](docs/quality/migrations-locales.md) est distincte du démarrage normal.

## Licence et propriété intellectuelle

Le code source est distribué sous licence **AGPL-3.0-only**. L’univers narratif, les textes, les noms, les personnages, les visuels, les logos et les éléments du *Tome des silences* restent protégés par droit d’auteur et ne sont pas placés sous AGPL. Voir [LICENSE](LICENSE) et [NOTICE.md](NOTICE.md).
