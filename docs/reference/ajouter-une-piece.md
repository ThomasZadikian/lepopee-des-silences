# Ajouter une pièce ou un événement

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

Ce guide est une méthode de contribution, pas une promesse de contenu. Pour les règles jouables, ouvrir d’abord la [SFD exploration](../sfd/020-exploration-et-evenements.md).

## Définir la pièce avant de dessiner

Dans une fiche courte, identifier :

- la clé de pièce du Catalogue, son thème, les profondeurs admissibles et ses accès ; les noms affichés ne remplacent pas les clés ;
- la place de la pièce dans la traversée et le choix qu’elle apporte ; préciser ce qui est un **événement**, une **ambiance** ou **un état de la pièce** ;
- les habitants et le bestiaire qui lui appartiennent, et ce que le joueur peut réellement en savoir avant d’y entrer ;
- les repères visuels fixes, la zone libre de combat, les positions de sortie et ce qui doit rester visible sans WebGL ;
- un parcours normal, un parcours qui évite l’événement facultatif et le comportement si la progression s’arrête puis reprend.

Le peuplement de l’ancien Palais a été retiré. Commence par le [statut du Catalogue et les conditions de réouverture](reconstruction-catalogue.md). La liste des liens de Catalogue n’est pas forcément la liste de toutes les portes affichées dans une instance : le générateur et les contraintes de profondeur sélectionnent les destinations. Ne donne pas un statut « jouable » à une pièce dont la définition ne suffit pas à garantir l’accès.

## Raccorder le chemin réel

1. **Exploration libre.** Déclarer le profil spatial versionné : arrivée, cellules praticables, obstacles, sites et sorties. Le décor ne décide ni où l’on marche ni ce que l’on peut franchir. Voir [le contrat spatial](architecture-c-hall.md). Pour un graphe conservé dans un scénario distinct, partir de [DeterministicRunGenerator](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/DeterministicRunGenerator.cs) et [InfiniteWayRoomGraph](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/InfiniteWay/InfiniteWayRoomGraph.cs). Conserver le tirage reproductible de la topologie, l’utilisation de la graine et le filtrage des destinations. Vérifier la connexion de tous les nœuds, la sortie, le regroupement des branches et la route qui évite un combat imposé par erreur.
2. Pour ajouter un contenu, commencer par le type d’événement déjà adapté. Le [cas d’usage de résolution](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ResolveCurrentEvent/ResolveCurrentEventCommandHandler.cs) connecte le résolveur, l’offre ou le dialogue au moteur. Une entrée en base ou du texte dans le Catalogue ne garantit pas qu’un nœud la déclenchera. Prouver la chaîne **définition → éligibilité → nœud sélectionnable → résolution → état sauvé → retour au graphe**.
3. Ne fais arbitrer aucun choix au rendu. Le client peut montrer l’aperçu ou la zone touchée ; le moteur décide et persiste l’effet. Si une conséquence doit être commune à deux modes, la propriété appartient à l’instance de salle. Les appliques fournissent un exemple : [commande](../../services/game-engine/src/Leds.GameEngine.Application/Runs/HallSconces/SetHallSconcesCommand.cs), [mappage de l’état côté client](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/runs/stores/runStore.ts).
4. Une rencontre ne se raccorde pas en ajoutant seulement un modèle. Utiliser les liaisons Catalogue et la [référence de génération d’unités](generation-unites.md). Contrôler qu’un groupe peut effectivement apparaître sur plusieurs graines, et ne pas tirer un résident d’une autre pièce à cause d’un repli non vérifié.

## Concevoir avec Palais vivant V2

La V2 est raccordée aux **nouvelles traversées normales du Hall et du Palier**. Pour une nouvelle pièce, ne suppose pas qu’ajouter un profil visuel ou une entrée au Catalogue suffit à l’activer : le moteur filtre les clés de salle, et les cartes peintes utilisent aujourd’hui deux implantations distinctes. Les autres salles n’héritent pas automatiquement de l’habillage, des offres ou des mémoires.

1. **Rendre la pièce traversable à l’état Ordinaire.** Définir son gabarit, ses voies et décisions utiles, ses nœuds et sorties admissibles, son entrée, sa rencontre de fin si prévue et une sortie viable. Réserver les emprises des portes, nœuds, trésors, feux et interactions. Contrôler plusieurs graines et la reprise avant d’ajouter des variantes.
2. **Écrire une fiche de variation par état pris en charge.** Elle indique la lumière, les accessoires et sons réutilisés, les créations propres à la salle, les habitants et leurs actions, les rencontres facultatives et les changements perceptibles à plusieurs intensités. Suivre la [charte du Gothique des Veilles](gothique-des-veilles.md) et l’[inventaire des usages](palais-vivant-inventaire.csv). La pièce doit rester lisible si des gestes ou des rondes sont désactivés.
3. **Séparer la vie visible des conséquences jouables.** Les trajets et gestes d’ambiance du client n’inventent ni choix, ni objets, ni changement de graphe. Réserver et tester les zones de circulation ; si une ronde empiète sur le parcours, ne pas l’afficher. Un événement qui bloque réellement une voie doit être décidé, validé et sauvegardé par le moteur avec un chemin de repli vérifié : l’habillage V2 ne fait pas ce travail.
4. **Raccorder explicitement les choix au moteur.** Les définitions d’ambiance V2 proviennent de `Palace.v2.json`, livré avec le Catalogue et embarqué à la compilation du moteur. Pour une nouvelle salle, étendre et tester `PalaceLife` ainsi que le profil de présentation avant de déclarer les états jouables. Le moteur projette les offres dans `RunDto.ambience`, traite une décision une seule fois et garde les traces de la traversée. Les souvenirs de compte sont consommés par Player via l’événement sortant. Garder les anciennes définitions nécessaires aux traversées ouvertes si le contrat ou les clés évoluent.
5. **Valider le chemin réel et les limites.** Tester le parcours Ordinaire et les états effectivement raccordés en exploration et au combat, les trajets facultatifs, la reprise et la non-duplication des choix et souvenirs. Vérifier WebGL, le repli textuel et les mouvements réduits, puis compléter les fixtures par au moins un passage aux services réels avec PostgreSQL. Séparer ces contrôles des mesures sur GPU physique et des essais d’équilibrage sans statistiques renforcées.

Le [contrat et la recette de Palais vivant V2](../sfd/020-exploration-et-evenements.md#palais-vivant-v2--branche-de-travail) complètent ce guide. Quand seuls les dessins ou la définition existent, les présenter comme du contenu préparatoire, pas comme une variation raccordée.

## Raccorder le décor et valider

Appliquer la [bibliothèque des cartes peintes](bibliotheque-cartes.md) pour le découpage, les ancrages, les collisions et la validation des passages devant et derrière les objets.

Prévoir au maximum un site de Repos généré par pièce. Une halte de sortie automatique, comme celle du Hall, ne consomme pas cet emplacement.

Prendre pour référence les [tableaux peints des Veilles](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles), pas les anciens dioramas en orbite.

1. Produire un fond peint sans personnage ni interface. Les cartes actuelles utilisent un WebP 16:9 ; cadrer d’abord le sol praticable, l’arrivée et les seuils. Choisir les dimensions spatiales d’après le lieu et son parcours, indépendamment du format de l’image.
2. Livrer les éléments qui changent en calques séparés : vantaux transparents avec pivot et poses, éléments de premier plan si une occlusion est nécessaire, PNJ, objets et variantes d’événement. Faire coïncider lumière, échelle, appuis et perspective avec le fond. Une carte ne doit pas nécessiter un nouvel export complet pour ouvrir une porte ou faire apparaître des débris. Pour le Camp, [les découpes de premier plan](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/camp/campScenery.ts) reprennent la peinture d’origine et sont triées par rapport aux pieds des personnages ; [les emprises au sol](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/camp/camp.ts) décident séparément du passage. Garder les calques visuels hors du ciblage et vérifier les trajets devant et derrière les obstacles en vue d’ensemble et en suivi.
3. Raccorder le fond et les ancres à la [projection peinte](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/infinite-way/spatial/paintedRoom.ts) et au profil spatial. Fond, sprites et prises de clic partagent la même projection. Le Hall et le Palier ont des calibrages propres : une nouvelle carte nécessite son propre raccordement ; une image seule ne crée pas une pièce jouable. Déclarer le fond de combat séparément.
4. Recetter l’arrivée en suivi et la vue d’ensemble, le passage entre les deux, les pieds des sprites, les seuils en mouvement et la prise de clic sur le sol. Vérifier qu’un vantail animé ne change pas à lui seul l’accès, et que clavier, repli visuel et mouvements réduits restent utilisables.

Contrôles minimaux avant publication :

- tests des trajets et des accès sur plusieurs graines, dont les seuils visibles mais non franchissables ;
- test de résolution et de reprise de l’exploration, avec titre ou choix utiles et vérification de l’état après rechargement si l’événement le modifie ;
- contrôle navigateur des seuils, du survol/focus, de la caméra avant et après le choix, puis du combat dans le même espace quand applicable ;
- mise à jour de la SFD concernée. Si seule la définition est ajoutée, la mentionner comme telle, pas comme un nouvel événement jouable.

Voir [Règles de design](regles-de-design.md) et [Vérification et livraison](verification-et-livraison.md).

### Marche des personnages sur une nouvelle carte

Le client partage le [moteur de marche](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/locomotion/gait.ts) entre les cartes du prologue et les pièces peintes du Palais. Il ne modifie ni les vitesses ni les trajectoires. Le groupe reste soumis aux règles de mise en scène de la pièce.

- En Vue, instancier `WalkingFigure` avec une clé stable par personnage. Passer sa position au sol avant zoom, la largeur du sprite dans ces mêmes unités et le résultat de `walkFacing(dx, dy)`. Conserver le dernier cap au repos. Ancrer les pieds des héros à 114/128 de la hauteur.
- Sur une carte peinte Three.js, passer par `createHallPixelActors` pour les héros et par `createPalaceLayer` pour les habitants. Une instance conserve sa phase de pas et ses ressorts. Libérer les textures à la sortie de la pièce. Ne pas appliquer un second rebond à la géométrie.
- Les secteurs sont ordonnés sud, sud-est, est, nord-est, nord, nord-ouest, ouest, sud-ouest. Les cinq lignes sources sont ordonnées sud, sud-est, est, nord, nord-est. Les trois vues ouest utilisent une symétrie horizontale. Les patrouilles sans vue arrière réutilisent les panneaux de leurs costumes. Pour une nouvelle silhouette, vérifier la coiffe, les mains et les accessoires dans les huit secteurs.
- Les planches des héros ont huit colonnes. La marche articulée utilise des découpes fixes et des points de pivot dans [hero.ts](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/locomotion/hero.ts). Ne pas faire défiler simultanément les colonnes en CSS. Les gestes de travail, les échanges et la chute du plateau conservent leurs poses dédiées.
- Tester départ, arrêt, demi-tour, zoom mobile, reprise après changement d’onglet et préférence de mouvement réduit. Depuis `apps/game-client`, lancer `npm test -- src/features/locomotion src/features/camp/prologueMotion.test.ts` et `npm run test:e2e -- e2e/locomotion.spec.mjs e2e/camp.spec.mjs e2e/temple-preview.spec.mjs e2e/palace-scenes.spec.mjs`.
