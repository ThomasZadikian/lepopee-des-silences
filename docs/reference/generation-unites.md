# Référence : génération des unités

**Le tome des silences - Infinite way.** Cette référence décrit la convention de combat illustré inaugurée sur `feature/room-2`. Le jeu et le livre sont deux projets distincts. « Générer une unité » recouvre trois opérations : définir son identité et ses règles, instancier un combattant pour une rencontre, puis construire son modèle visuel. Le modèle visuel ne décide jamais de ses statistiques ni des cibles qu'il peut atteindre.

## 1. Identité, statistiques et état

| Source | Responsabilité | Où intervenir |
| --- | --- | --- |
| **Catalog** | Définitions et clés stables, registre émotionnel, rôle, sorts, objets, compatibilités et rattachements aux pièces. Le bestiaire doit être publié par pièce dans le Catalogue, pas choisi dans le client. Le bestiaire historique n’est plus injecté au démarrage. | [Reconstruction du Catalogue](reconstruction-catalogue.md), [EnemyDefinition](../../services/catalog/src/Leds.Catalog.Domain/Enemies/EnemyDefinition.cs), [CatalogIntegrityValidator](../../services/catalog/src/Leds.Catalog.Infrastructure/Persistence/CatalogIntegrityValidator.cs) |
| **Player** | Groupe recruté, ordre de sélection, progression et équipement permanent. | [API Player](../../services/player/src/Leds.Player.Api) |
| **Game Engine** | Snapshot de départ, composition de la rencontre, stats effectives, rangs, validation des actions et IA. Le snapshot de statistiques de base est distinct des PV, ressources et effets temporaires de l'instance. | [StartRunCommandHandler](../../services/game-engine/src/Leds.GameEngine.Application/Runs/StartRun/StartRunCommandHandler.cs), [CombatFactory](../../services/game-engine/src/Leds.GameEngine.Application/Combats/CombatFactory.cs), [CombatantBaseStatSnapshot](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/CombatantBaseStatSnapshot.cs), [CombatantRuntimeState](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/CombatantRuntimeState.cs) |
| **Client** | Composition visuelle, sélection et annonces. Il habille l'unité d'après le couple `sourceKey` / camp fourni par le serveur. | [DTO de combat](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Dtos/TacticalCombatRuntimeDto.cs), [adaptateur live](../../apps/game-client/src/features/side-battle/liveBattle.ts), [registre des silhouettes](../../apps/game-client/src/features/side-battle/battleArtRegistry.ts) |

Une même `sourceKey` peut produire deux instances ennemies simultanément. Conserver l'identifiant d'instance pour les PV, les cibles, les animations et le journal ; ne pas utiliser la clé Catalog ni le nom affiché à la place. Une modification de traduction ne doit pas changer la silhouette.

### Alliés : du compte au combat

1. Au début de la run, le moteur récupère le groupe choisi et associe chaque participant à sa [définition de personnage Catalog](../../services/catalog/src/Leds.Catalog.Domain/Gameplay/CharacterCombatDefinitionCatalog.cs). Les slots de la partie ne représentent pas tout le roster du compte : seuls le protagoniste et au plus trois compagnons partent.
2. Il résout l'équipement permanent et les effets qu'il apporte, calcule les stats effectives et fusionne les compétences. Il enregistre dans le snapshot de run la clé de personnage, le registre émotionnel, les stats, les compétences et l'équipement. Le flux de résolution d'un événement adapte ces données aux modifications de la run et les transmet au brouillon de rencontre. Voir [StartRunCommandHandler](../../services/game-engine/src/Leds.GameEngine.Application/Runs/StartRun/StartRunCommandHandler.cs) et [ResolveCurrentEventCommandHandler](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ResolveCurrentEvent/ResolveCurrentEventCommandHandler.cs).
3. La [Lame du Porteur de départ](../../services/catalog/src/Leds.Catalog.Infrastructure/Persistence/CatalogHallStarterEquipmentBootstrap.cs) porte l'effet `neutral-basic-attack`. Elle rend neutre le **registre** de l'attaque de base, pas sa catégorie physique. Elle ne modifie ni la portée de rang ni les sorts. Le [résolveur de compétence](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Effects/CombatSkillEffectResolver.cs) applique cet effet seulement à `skill.basic.strike` et garde la priorité d’un remplacement explicite du registre.

### Ennemis : du bestiaire à la rencontre

Dans une traversée normale Infinite Way, un événement **Combat** lance **1 à 3 ennemis**. Les boss restent des événements distincts. La composition dépend de la graine, de la run et du nœud, pas de l’ordre des données Catalog. Le moteur :

1. Exclut boss et mannequins d’entraînement, privilégie les résidents liés à la clé exacte (ex. `room.halldentree`). À défaut, il cherche parmi les ennemis **sans rattachement** compatibles avec le type ou `Any`, puis les échos ou neutres non liés. Il ne prélève pas un résident d’une autre pièce. Les gardiens à escorte obligatoire, comme le Veilleur, restent uniques dans la rencontre et ne sortent jamais seuls.
2. Essaie des espèces distinctes dans le vivier de la pièce, sans filtre de risque. Ni le libellé de nœud, ni l’ancienne rareté d’une fiche ne forcent une espèce dans le groupe ordinaire.
3. Tire une **rareté indépendante par combattant**, de façon stable pour le nœud et la place dans le groupe : Commun 64,7 %, Non commun 22 %, Rare 9 %, Épique 3 %, Légendaire 1,2 %, Chromatique 0,1 %. L’aperçu ne change pas le tirage ; sur la rangée spéciale, le Majordome reste Rare et ses deux escortes Communes.
4. Tire le niveau des profils à branches à ±1 autour du plus haut niveau de talents équipés dans l’équipe (bornes 1 et 7), indépendamment de la rareté ; les profils sans branche restent au niveau 1. Le [résolveur de l’événement](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ResolveCurrentEvent/ResolveCurrentEventCommandHandler.cs) transmet cette référence à l’ouverture du combat.
5. Joint les sorts et construit le combat. Les profils reconstruits reçoivent leurs stats du Catalogue et leurs bonus de rareté/talents, sans coefficient par groupe. Les fiches historiques non reconstruites gardent les coefficients de taille de groupe (1 / 0,92 / 0,85), la vitalité historique `40 + 50 × BaseDifficulty` mais pas de multiplicateur d’ancien danger. Les anciens bonus de **nœuds** Élite/Rare ne sont plus appliqués dans la campagne. Les objets de récompense restent liés aux tables des ennemis. Les Éclats du Palais sont calculés séparément, par ennemi vaincu selon sa rareté. Boss et ateliers ont leurs propres chemins.

Sources : [EncounterCompositionPolicy](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Combats/EncounterComposition/EncounterCompositionPolicy.cs), [CombatEncounterDraftGenerator](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Combats/EncounterDrafts/CombatEncounterDraftGenerator.cs), [CombatEncounterDraftValidator](../../services/game-engine/src/Leds.GameEngine.Application/Combats/EncounterDrafts/CombatEncounterDraftValidator.cs), [CombatFactory](../../services/game-engine/src/Leds.GameEngine.Application/Combats/CombatFactory.cs).

### Auteur d’un profil ennemi de campagne

Le Catalogue reste propriétaire de l’identité, de la rareté et des techniques complètes (y compris les tags d’IA et les effets). Dans la configuration du Game Engine, `CatalogContent:CampaignEnemyProfiles` est une liste de recettes indexées par `EnemyKey` : `MaxVitality`, `StartingGuard`, `InitialRank` (Front/Middle/Back), `Innate`, `Branches`, `Bands`. Une branche déclare `Name`, ses cinq `Ranks` dans l’ordre et son `Final`. Un nœud déclare `Name` et `Detail`, ainsi que `Grant` et `Remove` si nécessaire : pour modifier une technique, retirer sa clé précédente et ajouter sa variante. Toute clé ajoutée doit être déclarée sur la fiche Catalog, y compris les variantes encore verrouillées. Un texte seul ne crée pas d’effet : un passif qui nécessite une règle nouvelle doit être implémenté et testé côté moteur.

Pour les rencontres à risque déclaré, une bande fixe `MinRisk`, `MaxRisk`, `MinLevel`, `MaxLevel`, bornes incluses et sans recouvrement. La rareté n’est pas déclarée par la branche : en campagne ordinaire, elle est tirée pour chaque place du groupe au nœud. La configuration vide ne publie rien. Un profil exige de 1 à 3 techniques actives à chaque niveau, et exactement trois avec le talent final ; les clés de l’atelier sont refusées. Une variante absente du Catalogue est une erreur, pas un retour silencieux au stock historique. Les profils reconstruits utilisent les caractéristiques du Catalog et ces PV/garde/position de départ ; ils n’empilent pas les coefficients historiques avec rareté et talents (voir la [SFD-070](../sfd/070-talents-ennemis.md)). Le choix est figé dans le combat ; reprendre ne multiplie pas les stats une seconde fois.

### Rangs, IA et lecture du tour

- Pour une compétence physique hostile, **Avant** atteint tous les rangs, **Milieu** atteint Avant et Milieu, **Arrière** atteint Avant. Un slot visuel ne change pas cette portée. Les compétences non physiques ne sont pas soumises à cette matrice ; elles gardent leurs propres règles de cible, de zone et de coût. Changer de rang consomme une action. Voir [SideBattleTargeting](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/SideBattleTargeting.cs), [SideBattleRank](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/SideBattleRank.cs) et [MoveSideBattleRankCommand](../../services/game-engine/src/Leds.GameEngine.Application/Runs/TacticalCombat/MoveSideBattleRankCommand.cs).
- L'[IA serveur](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Tactical/TacticalEnemyTurnDriver.cs) filtre par cible légale, ressources, recharge et lois, puis arbitre entre le plan scripté, l'utilitaire et l'offensif. Une unité sans cible accessible peut avancer au lieu d'attaquer. Le menu ennemi du client met en scène les options envoyées et l'action réellement jouée ; il n'invente pas de sorts et n'effectue pas le choix.
- Cibles indisponibles grisées, raison d'indisponibilité et estimation dégâts/soins sont des aides de lecture : le [DTO serveur](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Dtos/TacticalCombatRuntimeDto.cs) fournit les cibles et prévisions. Le [client live](../../apps/game-client/src/features/side-battle/liveBattle.ts) annonce chaque action et son impact à l'instant correspondant, sans recalculer la simulation.

## 2. Couverture actuelle des modèles

Le [registre de casting d’exploration](../../apps/game-client/src/features/side-battle/characterCast.json) ne décide ni de l’apparition d’une unité ni de son visuel en combat. Le Catalogue et le moteur gardent l’autorité sur les rencontres.

| Périmètre | Identités et traitement |
| --- | --- |
| Hall | Les quatre héros, le Veilleur (forme avec ou sans lanterne selon le talent), le Porteur de Plateau, la Sentinelle du Seuil, le Majordome et Him’Lit ont des illustrations de combat dédiées. La Marchande reste un PNJ d’exploration. |
| Palier | Les mêmes héros, le Copiste aveugle, la Page inachevée, l’Écho de Politesse et le Porteur de Plateau suivent la même convention. Le Tome Ouvert garde ses pièces animées indépendantes ; ce rendu n’active pas une rencontre. |
| Récit et réserve | Élise et John disposent d’une silhouette d’allié sans rejoindre le groupe de départ. Le Veilleur à la lanterne et les poses du Majordome et de Him’Lit restent des variantes visuelles, pas des combattants nouveaux. Les identités historiques du registre ont une illustration sans être réintroduites dans la campagne. |
| Entraînement | Le Mannequin, sa rareté alternative, le Gardien et le Grand mannequin suivent le même traitement illustré que la campagne. Les variantes d’un même mannequin et ses renforts gardent la clé visuelle de leur définition. |
| Fixtures | `mane`, `elise`, `wayfinder`, `clay`, `mask` sont des silhouettes de démonstration ; ne pas les confondre avec `mane-canon`, `elise-canon` et le bestiaire dédié. |

Une absence dans le registre ne justifie ni l’ajout d’une rencontre, ni la réutilisation de la silhouette d’une autre identité. Le secours technique garde lisibles les données anciennes ou un chargement en échec ; il ne valide pas la publication d’un nouveau combattant. L’exploration conserve ses calques, ses figurines et son comportement, y compris les aperçus de rencontre du Hall et les figurines propres à l’Île.

## 3. Fabrication du visuel

### Illustration de combat (convention du Palier)

1. Dessiner une miniature originale sur fond transparent, au cadrage de jeu. Livrer un **WebP dédié**, séparé du portrait d’interface, du plein pied de dialogue et de l’atlas de déplacement. Orienter les alliés vers la droite, les ennemis vers la gauche. Ancrer les pieds au milieu du bord inférieur `(0,5 ; 1)` dans la convention normalisée depuis le haut.
2. Associer la clé serveur et le camp dans [battleArtRegistry.ts](../../apps/game-client/src/features/side-battle/battleArtRegistry.ts) et l’illustration dans [illustratedCombat.ts](../../apps/game-client/src/features/side-battle/illustratedCombat.ts). Enregistrer le ratio exact largeur/hauteur et la hauteur relative, sans modifier la case, la portée, la sélection ou la mécanique de rang. Une pose spéciale est une variante du même combattant : limiter son usage à son propriétaire et à son déclencheur réel.
3. Vérifier la formation et la projection avec [formation.ts](../../apps/game-client/src/features/side-battle/formation.ts). Three.js et le repli SVG doivent utiliser la même figure et ne superposer ni le modèle de secours ni un sprite à l’illustration chargée. Tester l’ancrage, les ombres, la lisibilité des cadres et les états de survol/ciblage, de mouvement, d’impact et de sortie.
4. Le [contrat de publication graphique](../../apps/game-client/src/features/side-battle/combatIllustrationCoverage.test.ts) relie les définitions de combat, les graines de catalogue et les scénarios d’entraînement au registre et aux vrais WebP. Il vérifie la transparence, les dimensions, les identités dédiées et les alias. Un nouveau chemin d’apparition doit enrichir ce contrôle avant publication.

Voir aussi la [référence du combat illustré](combat-illustre.md). Les profils vectoriels et le relief procédural [constellationArt.ts](../../apps/game-client/src/features/side-battle/constellationArt.ts) restent des chemins de secours, pas des substituts à livrer comme visuel de combat.

### Portraits et exploration

- Pour les interfaces, le registre emploie les médaillons dans les affichages compacts et les figures en pied dans les annonces de tour ou fiches qui les prévoient. Les dialogues disposent d’expressions explicites par identité lorsque les planches en fournissent. Les portraits ne sont ni des vues directionnelles ni des avatars de la carte. Les portraits non remplacés par la livraison restent disponibles.
- Les [atlas d’exploration](../../apps/game-client/src/assets/character-sprites/) restent des PNG RGBA de 192 × 128 px, six cellules de 64 × 64 px : S, SE, E en haut ; N, SW, W en bas ; ancre au sol (32,60) et contours transparents. Le [registre des atlas](../../apps/game-client/src/features/side-battle/characterSprites.ts) ne doit pas servir à fournir l’illustration de combat.
- Pour les portraits de la Marchande et du reste du Hall, les vues d’interface restent transparentes et séparées des décors comme des figurines. Les médaillons de combat sur la carte représentent l’ennemi donné par l’aperçu moteur ; sans aperçu, ne pas inventer d’adversaire.

## 4. Fiche de contrôle pour ajouter une unité

- **Catalog** : clé stable et unique, identité, rôle, registre, stats, sorts actifs, rattachements exacts et butin éventuel. Vérifier que le bootstrap de Catalog valide le tout. Pour un allié, vérifier aussi recrutement/équipement et snapshot au départ d'une run.
- **Simulation** : tester l'inclusion dans la bonne pièce, l'exclusion des autres, un duo ou trio avec deux instances d'espèce identique, la légalité des cibles et les cas dégât, soin ou immunité. Pour l'IA vérifier que la compétence est visible, réellement choisissable et annoncée avec son impact.
- **Rendu** : une vraie run dans le navigateur, plutôt qu'une figure isolée. Vérifier face-à-face, trois ennemis simultanés, un déplacement de rang, lisibilité des cadres, sélection à la souris et au clavier, niveau de zoom, version SVG et mouvements réduits. Réutiliser le même registre et les mêmes proportions dans toutes les salles et dans les deux moteurs de rendu.
- **Tests de référence** : [composition](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Combats/EncounterComposition/EncounterCompositionPolicyTests.cs), [tirage par taille](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Combats/EncounterDrafts/CombatEncounterDraftGeneratorGroupSizeTests.cs), [combat en run](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Combats/Tactical/SideBattleRunTests.cs), [comportements ennemis](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Combats/Tactical/TacticalEnemyTurnDriverTests.cs), [couverture graphique](../../apps/game-client/src/features/side-battle/combatIllustrationCoverage.test.ts), [registre et contours de secours](../../apps/game-client/src/features/side-battle/battleArtRegistry.test.ts), [poses](../../apps/game-client/src/features/side-battle/poses.test.ts), [lecture live](../../apps/game-client/src/features/side-battle/HallSideBattle.live.test.ts), [diorama du Hall](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.diorama.test.ts).

Depuis la racine du dépôt, après installation des dépendances du client :

```sh
dotnet test services/game-engine/tests/Leds.GameEngine.UnitTests --filter 'FullyQualifiedName~EncounterComposition|FullyQualifiedName~CombatEncounterDraftGenerator|FullyQualifiedName~SideBattle|FullyQualifiedName~TacticalEnemyTurnDriver'
npm --prefix apps/game-client test -- combatIllustrationCoverage battleArtRegistry poses formation HallSideBattle.live InfiniteWayRunBoard.diorama roomVisualProfile
```

## Export de références à un artiste

Depuis la racine du dépôt : `python scripts/dev/export-hall-art-kit.py Hall-References.zip`.
Le ZIP contient les portraits des clés `hall`, les noms exacts, le brief et le Porteur de référence.
Ne pas joindre les atlas de réserve, de récit, de l’Île ou des fixtures à cette commande. Pour
préparer une autre salle, attester d’abord que son personnage est réellement raccordé au parcours
normal, puis documenter son périmètre et ajouter la bonne référence graphique. Un PNG trouvé
dans une ancienne archive, un profil déclaré dans le Catalogue ou une entrée du registre de rendu
n’est jamais une preuve d’activation.
