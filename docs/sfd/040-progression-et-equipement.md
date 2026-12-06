# SFD-040 · Progression, besace et équipement

**Périmètre :** équipement permanent, inventaire de traversée, aperçu et synchronisation. Ne pas confondre une définition du Catalogue, un exemplaire possédé et un objet utilisable dans une traversée.

## Propriété des données

| Donnée | Autorité | Présentation |
| --- | --- | --- |
| Définitions d’objets, armes et sorts | Catalog : identité, type, métadonnées et effets, rareté, éligibilité à la conservation. | Fiches et descriptions dans l’interface. |
| Personnage et inventaire permanent | Player : possessions, monnaies du profil, équipement par personnage, sorts et progression permanente. | Équipe, Statistiques, Équipement, Grimoire. |
| Partie active et objets de traversée | Game Engine : groupe, ressources courantes, objets, effets, offres, instantané du profil utilisé pour le combat. | État de l’équipe, Besace, offres de nœud, récompenses. |

À l’ouverture d’une traversée, le Game Engine construit l’état initial à partir du profil Player. En cours de traversée, les échanges passent par des opérations explicites : les interfaces de profil ne pilotent pas directement une fiche de combattant déjà engagée.

## Équiper, comparer, utiliser

1. Depuis **Équipe → Équipement**, sélectionner un personnage puis un emplacement ou un exemplaire de l’inventaire. Le comparatif par emplacement charge un plan Player avec l’objet actuel, le candidat, les variations de statistiques et si la pose est permise. Vérifier notamment l’exemplaire et la position réellement choisis lorsqu’il existe plusieurs copies.
2. Survoler/mettre le focus informe ; équiper un exemplaire identifié passe par la confirmation du plan. Le code comporte encore un chemin par clé pour les possessions sans identifiant d’exemplaire : ne pas le prendre comme modèle pour une nouvelle interaction. En cours de combat l’équipement est verrouillé par l’interface et la resynchronisation des statistiques est refusée par le Game Engine.
3. Après changement hors combat pendant une traversée, `sync-stats` relit les objets équipés, calcule les bonus et met à jour les statistiques et emplacements de la projection. **Limite :** cette commande ne reconstruit pas à elle seule la définition de l’attaque de base à partir de la nouvelle arme. Vérifier séparément fiche, statistiques de traversée et attaque de base du prochain combat avant de déclarer que toutes les propriétés d’une arme se propagent à chaud.
4. **Grimoire** et **Besace** sont distincts : l’un présente les sorts du personnage, l’autre les objets de la traversée. Les usages sont définis par les objets/effets réels et leur contexte (p. ex. utiliser, lire un grimoire ou transvaser lorsque l’action est supportée). On ne peut pas déduire qu’un objet est utilisable ou équipable du seul fait qu’il s’affiche.
5. Les objets inéligibles à la conservation ne deviennent pas permanents par simple apparition dans la Besace. Une offre d’objet, de marchand ou de récompense doit être réglée ; lors de la sélection, la mécanique de récompense peut enregistrer dans Player un objet explicitement éligible, en plus de l’objet lié à la traversée. L’encombrement et l’échange avec un objet au sol sont des interactions du Game Engine. Les coûts sont en monnaies attendues par l’offre, pas déduits d’un libellé de rareté.

## Vérification fonctionnelle

- Comparer deux exemplaires pour un emplacement, lire les variations, annuler, vérifier que le personnage n’a pas changé, puis confirmer et recharger l’écran.
- Équiper hors combat en traversée et comparer l’équipement du profil, les statistiques du groupe et le prochain combat. Ne pas utiliser une variation de statistiques comme preuve que les caractéristiques propres de l’attaque de base ont changé.
- Accepter un objet et observer la Besace, puis vérifier séparément que l’ajout permanent dépend de l’éligibilité. Tester aussi le parcours d’un échange au sol et un achat sans fonds suffisants ; l’objet ne doit pas être acquis silencieusement.
- Vérifier les opérations en combat : aucun rééquipement de profil ne doit se répercuter sur un combat déjà actif via la resynchronisation.

## Sources de vérité

- [Vestiaire et onglets](../../apps/game-client/src/pages/TeamHubPage.vue), [comparaison/confirmation d’équipement](../../apps/game-client/src/features/runs/components/team-management/ItemManagementTab.vue), [Besace](../../apps/game-client/src/shared/components/BesacePanel.vue).
- [Commandes d’équipement Player](../../services/player/src/Leds.Player.Application/Players/Equipment/EquipmentCommands.cs), [instantané de départ](../../services/player/src/Leds.Player.Application/Players/GetPlayerRunSnapshotQueryHandler.cs), [synchronisation du groupe](../../services/game-engine/src/Leds.GameEngine.Application/Runs/SyncPartyStats/SyncPartyStatsCommandHandler.cs).
- [Contenu du Catalogue](../../services/catalog/src/Leds.Catalog.Infrastructure/Persistence/PalaceItemSeedRunner.cs), [construction des offres](../../services/game-engine/src/Leds.GameEngine.Application/Rewards/RewardOfferFactory/RewardOfferFactory.cs), [sélection d’une récompense](../../services/game-engine/src/Leds.GameEngine.Application/Rewards/SelectReward/SelectRewardCommandHandler.cs).
- [Tests du comparatif](../../apps/game-client/src/features/runs/components/team-management/ItemManagementTab.test.ts), [tests de sélection de récompense](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Rewards/SelectReward/SelectRewardCommandHandlerTests.cs).

## Sorts de test de la traversée

**DevTools → Sorts** cible un membre de l’équipe effectivement présente, y compris un compagnon ajouté par les DevTools. Un nouveau sort rejoint sa réserve sans être équipé. Dans **Équipe → Grimoire**, le même membre peut équiper ou déséquiper ses sorts de test entre deux combats. Seuls ceux équipés sont proposés en combat. Le choix reste dans la sauvegarde de la traversée et ne prend aucun emplacement du grimoire permanent. La synchronisation du grimoire permanent garde les sorts de test distincts ; un sort normal de même clé est prioritaire. Les sorts réservés aux ennemis ne sont pas proposés.
