# Atelier de terrains tactiques

> Archive : ce document décrit un système retiré. Voir le [guide Infinite Way 0.1](infinite-way.md) pour le jeu actuel.

## Entrer dans l’atelier

Sur une installation de développement, démarrer le client Vite avec
`VITE_GAME_CLIENT_DEVTOOLS_ENABLED=true` et le Game Engine en environnement
`Development` avec `DevTools__Enabled=true`. Sélectionner un personnage avec un compte
Développeur ou Administrateur, puis ouvrir **Île des développeurs → Atelier de cartes**.

## Construire et essayer une salle

- Choisir le nom, le thème et une taille de 4 à 26 cases par côté. Peindre le sol ou le vide,
  les hauteurs (0 à 3), les obstacles, les portes et les emplacements du départ et de la sortie.
- Choisir les revêtements et décors dans la palette procédurale. La collision est une couche
  à part : poser un décor ne rend pas une case infranchissable. Une rencontre standard
  est facultative.
- **Voir l’aperçu** ouvre le vrai rendu isométrique, avec le cel shading. Un brouillon est
  enregistré dans ce navigateur pour le personnage sélectionné. **Exporter le JSON** sert
  à le sauvegarder ailleurs ou à l’importer dans une autre session.
- **Jouer la salle** valide le départ, les cases franchissables, l’accès à l’éventuelle
  rencontre et à la sortie, puis crée une traversée Infinite Way indépendante. La rencontre, si présente, se joue sur le terrain dessiné. Son nœud mène à **Fin du test**, qui termine l’essai sur place. **Retour à l’atelier** retrouve le brouillon.

## Frontières

Le Game Engine reconstruit le terrain de combat et contrôle les données
invalides côté serveur, indépendamment de l’aperçu. Chaque compte a son essai de carte
actif ; un nouveau brouillon valide remplace uniquement cet essai. La partie normale et
le bac à sable développeur gardent leurs propres parties. Les résultats d’un combat
d’essai ne font pas progresser le profil. Aucun brouillon n’écrit dans le catalogue ;
la publication et l’enchaînement de plusieurs salles ne font pas partie de cette version.
