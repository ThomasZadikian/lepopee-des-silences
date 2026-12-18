# Combat illustré · Figures du Palais

Le lot ASTRA **Palais-01-Edene** est la référence graphique. Les figurines de combat peintes du Palier sont utilisées dans toutes les salles, y compris les entraînements, sans changer le décor de chacune. Les bustes expressifs, médaillons et pleins pieds livrés sont réservés aux dialogues, menus, HUD et intertours. Les atlas de la carte, les animations de déplacement et les cinématiques existantes restent inchangés.

## Contrat graphique

- Déclarer la clé réellement émise par le moteur (et ses alias) dans [battleArtRegistry.ts](../../apps/game-client/src/features/side-battle/battleArtRegistry.ts). Puis enregistrer une illustration WebP transparente propre au combattant dans [illustratedCombat.ts](../../apps/game-client/src/features/side-battle/illustratedCombat.ts). Ne pas utiliser un portrait, un atlas de déplacement ni l’illustration d’un autre combattant. Des clés d’instances ou de rareté peuvent en revanche pointer vers une même identité (exemple : les mannequins de bois).
- Respecter le camp, le ratio exact de l’image, les hauteurs relatives, et le pivot centre bas. Dessiner les alliés tournés vers la droite et les ennemis vers la gauche, sans miroir supplémentaire. Le niveau et la rareté ne changent pas la taille. Préserver la sélection et les ombres aux mêmes points d’ancrage.
- Donner la priorité à une seule illustration à la fois, en Three.js comme en SVG. Les silhouettes restent stables à l’attente, avec une légère dérive des entités spectrales et un flottement particulier pour la Page. Le Tome Ouvert garde ses pièces et animations indépendantes : ne pas l’aplatir en carte fixe.
- Les variantes ne s’affichent que sur un déclencheur du combattant concerné ; retour à la pose neutre après l’action. La Révérence du Majordome dispose d’un déclencheur de combat. La salutation de Him’Lit se déroule dans sa cinématique existante ; sa pose d’accueil séparée n'est plus livrée par le client.
- Le halo suit le contour de la silhouette : vert pour un allié, rouge pour un ennemi. Pendant le ciblage, les combattants légalement ciblables pulsent ; le halo reste fixe si les mouvements sont désactivés. Les indications distinctes de garde, de menace, de rareté et de statut restent en place.

## Vérification d’un nouvel ajout

Le contrôle [combatIllustrationCoverage.test.ts](../../apps/game-client/src/features/side-battle/combatIllustrationCoverage.test.ts) relie les clés publiées à leurs illustrations. Il doit passer avant publication ; une identité inconnue est signalée dans la console du client, sans substituer de figurine. Les cartes, les barres et les zones de ciblage restent disponibles. Ce signal doit être traité comme une erreur de raccordement avant publication.

Vérifier au moins deux scènes avec un changement de rang, deux instances de la même figure, une technique, un K.-O., la reprise de l’exploration et le rendu sans WebGL. Pour un dialogue, définir explicitement `neutral`, `pensive`, `alert` ou `reassuring` quand un buste correspondant est disponible. L’absence d’expression et les valeurs non reconnues reviennent au neutre du même personnage.
