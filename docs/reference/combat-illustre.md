# Combat illustré · Figures du Palais

> **Archive de l’ancien Palais.** Le contenu spécifique Hall/Palier de ce document est retiré de la campagne active. Les principes génériques réutilisables restent valides lorsqu’ils ne sont pas remplacés par la DA actuelle. Voir [le décommissionnement](../technical/decommission-palais.md).

> **Création de sprites Godot.** Utiliser le [squelette commun et les gabarits Pixel expressif A](sprites-pixel-expressif.md#squelette-commun-de-création) pour les héros, les PNJ et les créatures. Les portraits et les illustrations gardent leurs propres formats.

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

Le lot ASTRA **Palais-01-Edene** reste la référence des figurines peintes hors du Hall et du Palier, ainsi que du rendu SVG. Les bustes, médaillons et pleins pieds restent réservés aux dialogues, menus, HUD et intertours.

## Hall et Palier en WebGL

La [charte hybride](gothique-des-veilles.md) préserve strictement le placement et la taille des combattants. Changer les pigments du décor et les motifs des costumes sans modifier la projection, les rangs, les appuis ni l’échelle. Comparer les limites des pixels opaques pose par pose. Le test `e2e/hybrid-art.spec.mjs` vérifie les seize cases d’Hizumi par rapport à `f02ac8c6`. Les contrôles de formation et de placement restent nécessaires pour les autres personnages.

Dans `src/assets/hall-pixel`, les planches de combat ont 4 × 4 cases de 192 × 144 px, ancrées à (96, 132). Les indices 0 à 3 servent à l’attente, 4 à 11 au geste et 12 à 15 à la réaction. Le contact en case 9 suit la chronologie du sort. Seul un impact de dégâts déclenche la réaction. Chaque instance a ses propres coordonnées UV. Les identités sans planche gardent leur illustration.

Les quatre planches map-* ont 4 × 6 cases de 128 × 128 px, ancrées à (64, 114). Les quatre premières lignes associent repos et marche vers le sud, le sud-est, l’est et le nord. Les deux dernières séparent repos et marche vers le nord-est. Le miroir horizontal complète les huit orientations des héros. Les ennemis sur la carte reprennent les poses d’attente de combat. En mouvement réduit, conserver l’orientation et la pose neutre.

Le Palier réutilise les héros du Hall. Le Copiste aveugle, la Page inachevée et l’Écho de politesse partagent leurs planches entre exploration et combat. Conserver les hauteurs de carte de 1,85, 1,25 et 2,10 unités. Le Tome Ouvert garde son pupitre, ses feuillets mobiles, son encre et son masque de ciblage. Le traitement pixel s’applique aux textures dans leurs coordonnées locales, y compris sur les portes en mouvement. Les halos et les ombres restent continus. Le fond des archives reste indépendant du boss.

## Contrat graphique

- Déclarer la clé réellement émise par le moteur (et ses alias) dans [battleArtRegistry.ts](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/battleArtRegistry.ts). Puis enregistrer une illustration WebP transparente propre au combattant dans [illustratedCombat.ts](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/illustratedCombat.ts). Ne pas utiliser un portrait, un atlas de déplacement ni l’illustration d’un autre combattant. Des clés d’instances ou de rareté peuvent en revanche pointer vers une même identité (exemple : les mannequins de bois).
- Respecter le camp, le ratio exact de l’image, les hauteurs relatives, et le pivot centre bas. Dessiner les alliés tournés vers la droite et les ennemis vers la gauche, sans miroir supplémentaire. Le niveau et la rareté ne changent pas la taille. Préserver la sélection et les ombres aux mêmes points d’ancrage.
- Donner la priorité à une seule illustration à la fois, en Three.js comme en SVG. Les silhouettes restent stables à l’attente, avec une légère dérive des entités spectrales et un flottement particulier pour la Page. Le Tome Ouvert garde ses pièces et animations indépendantes : ne pas l’aplatir en carte fixe.
- Les variantes ne s’affichent que sur un déclencheur du combattant concerné ; retour à la pose neutre après l’action. La Révérence du Majordome dispose d’un déclencheur de combat. La salutation de Him’Lit se déroule dans sa cinématique existante ; sa pose d’accueil séparée n'est plus livrée par le client.
- Le halo suit le contour de la silhouette : vert pour un allié, rouge pour un ennemi. Pendant le ciblage, les combattants légalement ciblables pulsent ; le halo reste fixe si les mouvements sont désactivés. Les indications distinctes de garde, de menace, de rareté et de statut restent en place.

## Vérification d’un nouvel ajout

Le contrôle [combatIllustrationCoverage.test.ts](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/combatIllustrationCoverage.test.ts) relie les clés publiées à leurs illustrations. Il doit passer avant publication ; une identité inconnue est signalée dans la console du client, sans substituer de figurine. Les cartes, les barres et les zones de ciblage restent disponibles. Ce signal doit être traité comme une erreur de raccordement avant publication.

Vérifier au moins deux scènes avec un changement de rang, deux instances de la même figure, une technique, un K.-O., la reprise de l’exploration et le rendu sans WebGL. Pour un dialogue, définir explicitement `neutral`, `pensive`, `alert` ou `reassuring` quand un buste correspondant est disponible. L’absence d’expression et les valeurs non reconnues reviennent au neutre du même personnage.
