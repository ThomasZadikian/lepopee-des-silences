# Client web · Infinite Way 0.1

Interface du jeu de rôle et d’exploration de *L’Épopée des Silences*. Le Hall présente les chemins du graphe au survol ; chaque nœud accessible ouvre un événement. Les rencontres utilisent le combat de profil au tour par tour, avec les rangs Avant, Milieu et Arrière.

Le client utilise Vue 3, TypeScript et Vite. Les décors et personnages sont générés par le code avec Three.js/WebGL 2, avec un rendu de repli sans WebGL. Le moteur de jeu valide les choix de nœuds, les cibles et les actions de combat ; le client rejoue les événements reçus.

Pour lancer le jeu complet (services, bases et client), suivre le [README du dépôt](../../README.md). Pour travailler uniquement sur le client avec les services déjà démarrés :

```sh
npm ci
npm run dev
npm run test:coverage
npm run build
```

Le fichier [`.env.example`](.env.example) indique les URL de développement des API.
