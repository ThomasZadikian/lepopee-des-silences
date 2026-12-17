# Client web · Le tome des silences - Infinite way

Le client affiche l’exploration par nœuds, le combat de profil et le Carnet du Pèlerin. Le Game Engine décide de la légalité des actions et de leur résultat. Le client ne réimplémente pas une règle de combat pour la prévisualiser.

Lance de préférence la chaîne complète depuis le [README racine](../../README.md). Pour travailler sur le client seul avec les API déjà lancées, utilise les valeurs de [`.env.example`](.env.example) dans un fichier local non versionné :

```sh
npm ci
npm run dev
npm run test:coverage
npm run build
```

- [Portail documentaire](../../docs/README.md)
- [Design et ergonomie](../../docs/reference/regles-de-design.md)
- [Génération d’unités et rendu](../../docs/reference/generation-unites.md)
- [Vérification et livraison](../../docs/reference/verification-et-livraison.md)
