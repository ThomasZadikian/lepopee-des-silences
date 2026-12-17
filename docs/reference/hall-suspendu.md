# Hall suspendu

## Essayer

Dans la traversée Nocturne, le diorama du Hall est le rendu par défaut. `?hall=classique` rétablit l’autre carte ; `?hall=diorama` force le diorama lorsque le rendu est disponible. Sans WebGL2, la carte de repli reste utilisable. Cette option ne choisit pas le cadrage du combat.

**Îlot** cadre la salle, **Suivi** cadre le groupe, et les flèches font pivoter le décor au clavier. Un glissement déclenche la rotation après six pixels ; molette et pincement règlent le zoom. Le clic ou la validation clavier déclenche directement un nœud accessible ; le survol, le focus, le glissement et le pincement n’avancent pas la traversée. Le cadrage d’une pièce est retenu côté client pendant la session, y compris au retour du combat. Aucun angle n’est enregistré dans la sauvegarde : un nouveau chargement repart du cadrage initial, avec les mêmes emplacements visuels. Nocturne laisse davantage de place au plateau et cadre l’îlot de plus près sur un écran large (environ 1,5 fois la surface projetée du sol à zone de rendu égale). Les nœuds sont davantage espacés sur le diorama, à paliers et chemins identiques. En format étroit le recul s’adapte à la largeur, sans limiter le zoom manuel.

## État du jeu et rendu

- [La carte Vue](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.vue) reste le point d’entrée pour valider un choix, récupérer un trésor, ouvrir le Comptoir, demander un repos et franchir le seuil. [Le placement de l’îlot](../../apps/game-client/src/features/infinite-way/hallDioramaLayout.ts) transforme uniquement les coordonnées visuelles. Les positions sont dérivées des mêmes nœuds et identifiants ; le graphe, ni ses conditions, ni les migrations ou les contrats de service ne changent.
- [Le décor Three.js](../../apps/game-client/src/features/infinite-way/hallDioramaArt.ts) reprend le socle, le sol 14 × 14, les trois façades, les colonnes, l’éclairage et la coupure du premier plan du prototype validé. [Le rendu de la carte](../../apps/game-client/src/features/infinite-way/hallDioramaBoard.ts) ajoute les chemins et les scènes de la traversée ; ses cibles HTML se projettent avec la caméra active, indépendamment de l’occlusion du mobilier.
- Les WebP, l’atlas de nœuds et les onze sprites autorisés du Hall sont copiés du package remis par Thomas le 17/12/2026. Le HTML, son Three.js, ses PV collectifs, ses récompenses et ses emplacements fictifs ne sont pas distribués. Les anciens personnages de la démo ne sont pas activés. Les illustrations préprojetées restent des références.
- [Le combat](../../apps/game-client/src/features/side-battle/sharedHallStage.ts) réutilise le même décor côté client, orienté et mis à l’échelle pour sa caméra latérale. Le plateau de combat est un montage séparé avec le renderer existant du combat : le nombre de visualisations et leurs ressources suivent le cycle de vie normal de la carte et du combat. Les formations, l’UI, le ciblage et les effets proviennent du chemin de combat d’origine. La cinématique d’ouverture de la porte reste indépendante ; le vantail peint n’est pas animé en 3D.
- La carriole d’entrée et la halte de sortie restent optionnelles. L’illustration d’un coffre, d’un pupitre ou d’un fragment n’ajoute pas de nouvel événement. Aucun contenu historique n’est réactivé par l’atlas.

## Points de contrôle

Tester les deux rendus avec la même traversée. Vérifier la lisibilité à chaque angle, l’absence d’activation pendant un glissement, le choix au clavier, la reprise après combat, les cibles au maximum de la formation, le seuil de Him’Lit et la restauration sans WebGL. Un rendu Chromium sur données de test ne valide ni une run sur le serveur ni le nombre d’images par seconde sur une machine de joueur.
