# Hall suspendu

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

## Référence actuelle : le Hall peint

Le Hall libre reprend le cadrage du Camp des fouilles selon la [charte du Gothique des Veilles](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). Le [fond peint](../../apps/game-desktop/assets/palace/hall-painted.webp) préserve les piliers clairs, les tapis bordeaux, les marches centrales et le laiton sous une lumière chaude. La caméra ne tourne pas : elle suit le groupe ou montre l’ensemble avec **V**. Le Hall mesure **36 × 30 unités** sur une grille spatiale de 96 × 80 ; cela n’impose aucune dimension aux autres pièces.

La [projection peinte](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/infinite-way/spatial/paintedRoom.ts) aligne décor, sprites et cibles sur la carte. La [SFD exploration](../sfd/020-exploration-et-evenements.md#cartes-peintes-du-hall-et-du-palier) décrit la marche, le repli accessible et le passage. Le bâti est peint ; chaque nouveau vantail animé doit rester séparé, respecter la perspective de son mur et laisser le seuil praticable lisible. Pour les portes des murs gauche et droit, la présentation presque de profil est la référence retenue. Un repère peint peut indiquer une approche ; seul un passage raccordé au moteur autorise un changement de salle.

## Combat et patrimoine visuel

- [Le combat](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/HallCombatBackdrop.vue) utilise **Vitraux de nuit**, dérivé du fond autorisé `Hall-Vitraux.png` du package remis le 17/12/2026. Le fond WebP est affiché derrière la scène de combat transparente, sans appliquer l’éclairage Three.js à l’image. La hauteur du tapis reste fixe dans le cadre ; la largeur se rogne symétriquement sur écran étroit et des marges assombries évitent d’étirer les dalles en ultralarge.
- Ancres de sol, ombres, météo, sceaux, silhouettes, ciblage et effets restent séparés du fond. Le combat garde ce fond en WebGL et en SVG ; aucun ancien décor du Hall ne le remplace. L’illustration de combat n’affecte ni la scène de l’Île ni les autres salles. La cinématique d’ouverture de la porte reste indépendante.

Le lot **Hall suspendu** du 17 décembre 2026 et son gabarit **Hall 02** (24 × 20 unités) documentent le diorama historique : socle, façades, atlas de nœuds, orbite et caméra en coupe. Ils éclairent l’identité du lieu mais ne prescrivent plus la présentation ni les commandes du Hall libre. Ne pas réintroduire l’orbite, les médaillons ni le graphe pour faire une nouvelle salle.
