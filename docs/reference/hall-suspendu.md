# Hall suspendu

## Essayer

Le diorama est le seul décor d’exploration du Hall. Les anciens paramètres `?hall=classique` et `?hall=diorama` ne changent plus la carte. Sans WebGL2 ou si une texture essentielle ne charge pas, les choix et les portes restent utilisables grâce au graphe HTML/SVG, sans remettre en route l’ancien décor Three.js.

**Îlot** cadre la salle, **Suivi** cadre le groupe, et les flèches font pivoter le décor au clavier. Un glissement déclenche la rotation après six pixels ; molette et pincement règlent le zoom. Le clic ou la validation clavier déclenche directement un nœud accessible ; le survol, le focus, le glissement et le pincement n’avancent pas la traversée. Le cadrage d’une pièce est retenu côté client pendant la session, y compris au retour du combat. Aucun angle n’est enregistré dans la sauvegarde : un nouveau chargement repart du cadrage initial, avec les mêmes emplacements visuels. Nocturne laisse davantage de place au plateau et cadre l’îlot de plus près sur un écran large (environ 1,5 fois la surface projetée du sol à zone de rendu égale). Les nœuds sont davantage espacés sur le diorama, à paliers et chemins identiques. En format étroit le recul s’adapte à la largeur, sans limiter le zoom manuel.

## État du jeu et rendu

- [Le profil visuel de salle](../../apps/game-client/src/features/infinite-way/roomVisualProfile.ts) associe une clé du Catalogue à un décor, à sa caméra, à ses ancres de porte, d’entrée et de marchand et à son fond de combat. Le Hall et le Palier partagent le rendu diorama, avec des coordonnées et des textures propres. L’Île des développeurs et les autres pièces gardent leur présentation. Pour une nouvelle salle, ajouter un profil visuel, pas des conditions de progression dans les composants.

- [La carte Vue](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.vue) reste le point d’entrée pour valider un choix, récupérer un trésor, ouvrir le Comptoir, demander un repos et franchir le seuil. [Le placement de l’îlot](../../apps/game-client/src/features/infinite-way/hallDioramaLayout.ts) transforme uniquement les coordonnées visuelles. Les positions sont dérivées des mêmes nœuds et identifiants ; le graphe, ni ses conditions, ni les migrations ou les contrats de service ne changent.
- [Le décor Three.js](../../apps/game-client/src/features/infinite-way/hallDioramaArt.ts) reprend le socle, le sol 14 × 14, les trois façades, les colonnes, l’éclairage et la coupure du premier plan du prototype validé. [Le rendu de la carte](../../apps/game-client/src/features/infinite-way/hallDioramaBoard.ts) ajoute les chemins et les scènes de la traversée ; ses cibles HTML se projettent avec la caméra active, indépendamment de l’occlusion du mobilier.
- Les WebP, l’atlas de nœuds et les onze sprites autorisés du Hall sont copiés du package remis par Thomas le 17/12/2026. Le HTML, son Three.js, ses PV collectifs, ses récompenses et ses emplacements fictifs ne sont pas distribués. Les anciens personnages de la démo ne sont pas activés. Les illustrations préprojetées restent des références.
- [Le combat](../../apps/game-client/src/features/side-battle/HallCombatBackdrop.vue) utilise **Vitraux de nuit**, dérivé du fond autorisé `Hall-Vitraux.png` du package remis le 17/12/2026. Le fond WebP est affiché derrière la scène de combat transparente, sans appliquer l’éclairage Three.js à l’image. La hauteur du tapis reste fixe dans le cadre ; la largeur se rogne symétriquement sur écran étroit et des marges assombries évitent d’étirer les dalles en ultralarge. L’exploration garde le diorama 3D.
- Ancres de sol, ombres, météo, sceaux, silhouettes, ciblage et effets restent séparés du fond. Le combat garde ce fond en WebGL et en SVG ; aucun ancien décor du Hall ne le remplace. L’illustration de combat n’affecte ni la scène de l’Île ni les autres salles. La cinématique d’ouverture de la porte reste indépendante.
- La carriole d’entrée et la halte de sortie restent optionnelles. L’illustration d’un coffre, d’un pupitre ou d’un fragment n’ajoute pas de nouvel événement. Aucun contenu historique n’est réactivé par l’atlas.

- Le Sous-sol et les Émotions sont posés dans les travées centrales des murs latéraux, avec le point cliquable sur leur seuil. La Tortue reste à droite de l’escalier, encastrée à la place du premier vitrail de cette travée, avec un seuil au ras du sol. Les vantaux reprennent les fleurons et les motifs dorés des textures d’architecture du Hall, sans nouveau chargement. Les murs latéraux et leurs portes se masquent ensemble au passage de la caméra en coupe. La présence d’une porte dans le décor ne crée aucun nœud serveur.

## Points de contrôle

Tester le diorama et les mêmes choix sans WebGL2 ou avec une texture indisponible. Vérifier la lisibilité à chaque angle, l’absence d’activation pendant un glissement, le choix au clavier, la reprise après combat, les cibles au maximum de la formation, le seuil de Him’Lit et la restauration sans WebGL. Un rendu Chromium sur données de test ne valide ni une run sur le serveur ni le nombre d’images par seconde sur une machine de joueur.

## Gabarit de référence de l’exploration : Hall 02

La surface d’exploration du Hall mesure **24 × 20 unités** (largeur × profondeur),
comme le Palier V2, contre 18 × 17 dans le premier agrandissement du Hall.
Cette égalité concerne les sols d’exploration, pas leurs arènes de combat.
La caméra s’ouvre sur le cadrage rapproché validé, avec davantage de recul sur les
écrans étroits afin de préserver les premières destinations et le marchand.

Le graphe est inchangé : le diorama redistribue les positions, mais conserve les
identifiants, les états, les parcours et les événements. Les nouvelles bandes latérales
sont des dalles supplémentaires, pas un décor ou des figurines étirés ; la porte,
le tapis central et les colonnes gardent leur échelle. Le combat et le Palier conservent
leurs dimensions et leurs projections. Le graphe HTML/SVG reste utilisable sans WebGL2.
