# SFD-040 · Progression, besace et équipement

> **État de la branche :** le Hall et son équipement de départ sont disponibles lorsque la boucle de combat du Hall est publiée. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** équipement permanent, inventaire de traversée, aperçu et synchronisation. Ne pas confondre une définition du Catalogue, un exemplaire possédé et un objet utilisable dans une traversée.

## Groupe de départ et profil permanent

Une nouvelle traversée normale du Hall part avec le Porteur, Mina, Thomas et Mané. Chacun commence avec neuf pièces communes et son arme. Les **40 exemplaires** appartiennent uniquement à la traversée. Ils sont équipés au départ et ne prennent pas de place dans la Besace tant qu’ils sont portés. Une fois retirée, chaque pièce peut être équipée par un autre membre depuis la Besace, dans un emplacement compatible. Un même exemplaire ne peut pas être porté deux fois. La provenance est « Hall du Palais · Équipement de départ ».

| Pièce | Emplacement | Bonus |
| --- | --- | --- |
| Casque du Palais | Tête | +1 défense physique |
| Cou du Palais | Cou | +1 focus |
| Cape du Palais | Cape | +1 défense magique |
| Brassards du Palais | Poignets | +1 attaque physique |
| Main du Palais | Mains | +1 attaque magique |
| Jambière du Palais | Jambes | +1 point de pourcentage d’esquive |
| Pied du Palais | Pieds | +1 garde au début du combat |
| Bague du Palais | Anneau I au départ | +10 vitalité maximale |
| Bijou du Palais | Bijou / relique | +10 mana maximal |
| Épée du Palais (Porteur) / Livre du Palais (Thomas) | Arme principale | +5 attaque physique |
| Bâton du Palais (Mina) / Sceptre du Palais (Mané) | Arme principale | +5 attaque magique |

Les bonus des armes se cumulent avec les pièces communes. Ils ne transforment pas l’action physique universelle **Attaque** en sort magique. La garde initiale ne constitue pas un point de garde régénéré chaque round. Ni la tenue permanente, ni une traversée déjà créée, ni l’Île des développeurs ne reçoivent automatiquement ce kit. Aucun changement de butin ni d’équipement des ennemis.

## Propriété des données

| Donnée | Autorité | Présentation |
| --- | --- | --- |
| Définitions d’objets, armes et sorts | Catalog : identité, type, métadonnées et effets, rareté, éligibilité à la conservation. | Fiches et descriptions dans l’interface. |
| Personnage et inventaire permanent | Player : possessions, monnaies du profil, équipement par personnage, sorts et progression permanente. | Équipe, Statistiques, Équipement, Grimoire. |
| Partie active et objets de traversée | Game Engine : groupe, ressources courantes, objets, effets, offres, instantané du profil utilisé pour le combat. | État de l’équipe, Besace, offres de nœud, récompenses. |

À l’ouverture d’une traversée, le Game Engine construit l’état initial à partir du profil Player. En cours de traversée, les échanges passent par des opérations explicites : les interfaces de profil ne pilotent pas directement une fiche de combattant déjà engagée.

## Équiper, comparer, utiliser

1. **Équipement permanent.** Au seuil ou via **Tenue permanente**, sélectionner un personnage du profil puis un exemplaire et un emplacement. Le plan Player indique l’objet actuellement porté, les variations de statistiques et les motifs de refus. Le vestiaire permanent et la tenue de traversée ne partagent pas les objets acquis pendant cette partie.
2. **Équipement de traversée.** Dans le Carnet, choisir **Besace → objet → personnage → emplacement → Équiper**, ou **Équipe → Équipement → Tenue de traversée**. Tous les membres présents, même les compagnons de test, peuvent porter les objets de la Besace compatibles avec l’emplacement. Le Game Engine vérifie la possession de cet exemplaire, les maîtrises et les groupes uniques du Catalogue. Cette action est disponible entre les combats et n’ajoute rien au profil.
3. **Remplacement et retrait.** L’objet équipé quitte la Besace. S’il remplace un objet de la traversée, l’objet précédent revient dans la Besace. Retirer un objet depuis **Tenue de traversée** le rend à la Besace si une place est libre et restaure la tenue du profil à cet emplacement si un équipement permanent y avait été importé. Le kit du Hall, lui, rejoint simplement la Besace. Les statistiques, le contrat d’attaque de l’arme principale et les sorts des équipements s’appliquent aux combats suivants. Les PV et le mana actuels ne remontent pas ; ils sont plafonnés au nouveau maximum. Après un changement dans la tenue de traversée, la tenue permanente ne l’écrase pas.
4. **Grimoire** et **Besace** sont distincts : l’un présente les sorts du personnage, l’autre les objets de la traversée. Les usages sont définis par les objets/effets réels et leur contexte (p. ex. utiliser, lire un grimoire ou transvaser lorsque l’action est supportée). On ne peut pas déduire qu’un objet est utilisable ou équipable du seul fait qu’il s’affiche.
5. Les objets inéligibles à la conservation ne deviennent pas permanents par simple apparition dans la Besace. L’objet choisi après un combat rejoint la Besace. Si elle ne peut pas le recevoir, il reste au sol dans la salle et le jeu propose de l’échanger contre un objet détenu ou de le laisser. Les objets de combat éligibles à la conservation peuvent ensuite être gardés ou équipés via le parcours de conservation, sans attribution permanente automatique. Hors combat, une offre réglée peut ajouter directement dans Player un objet éligible. Les coûts sont en monnaies attendues par l’offre, pas déduits d’un libellé de rareté.

## Vérification fonctionnelle

- Comparer deux exemplaires pour un emplacement, lire les variations, annuler, vérifier que le personnage n’a pas changé, puis confirmer et recharger l’écran.
- Équiper le Gantelet de trempe depuis la Besace sur un compagnon de traversée. Vérifier la disparition du même exemplaire de la Besace, ses bonus d’attaque, l’absence d’ajout au profil et le retour de l’exemplaire après retrait. Avec une arme, vérifier séparément le contrat de l’attaque de base.
- Accepter un objet et observer la Besace, puis vérifier séparément que l’ajout permanent dépend de l’éligibilité. Tester aussi le parcours d’un échange au sol et un achat sans fonds suffisants ; l’objet ne doit pas être acquis silencieusement.
- Vérifier les opérations en combat : aucun rééquipement de profil ne doit se répercuter sur un combat déjà actif via la resynchronisation.

## Sources de vérité

- [Vestiaire et onglets](../../apps/game-client/src/pages/TeamHubPage.vue), [comparaison/confirmation d’équipement](../../apps/game-client/src/features/runs/components/team-management/ItemManagementTab.vue), [Besace](../../apps/game-client/src/shared/components/BesacePanel.vue).
- [Commandes d’équipement Player](../../services/player/src/Leds.Player.Application/Players/Equipment/EquipmentCommands.cs), [commandes d’équipement de traversée](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ChangeRunEquipment/ChangeRunEquipmentCommand.cs), [instantané de départ](../../services/player/src/Leds.Player.Application/Players/GetPlayerRunSnapshotQueryHandler.cs), [synchronisation du groupe](../../services/game-engine/src/Leds.GameEngine.Application/Runs/SyncPartyStats/SyncPartyStatsCommandHandler.cs).
- [Reconstruction du Catalogue](../reference/reconstruction-catalogue.md), [construction des offres](../../services/game-engine/src/Leds.GameEngine.Application/Rewards/RewardOfferFactory/RewardOfferFactory.cs), [sélection d’une récompense](../../services/game-engine/src/Leds.GameEngine.Application/Rewards/SelectReward/SelectRewardCommandHandler.cs).
- [Tests du comparatif](../../apps/game-client/src/features/runs/components/team-management/ItemManagementTab.test.ts), [tests de sélection de récompense](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Rewards/SelectReward/SelectRewardCommandHandlerTests.cs).

## Sorts de test de la traversée

**DevTools → Sorts** cible un membre de l’équipe effectivement présente, y compris un compagnon ajouté par les DevTools. Un nouveau sort rejoint sa réserve sans être équipé. Dans **Équipe → Grimoire**, le même membre peut équiper ou déséquiper ses sorts de test entre deux combats. Seuls ceux équipés sont proposés en combat. Le choix reste dans la sauvegarde de la traversée et ne prend aucun emplacement du grimoire permanent. La synchronisation du grimoire permanent garde les sorts de test distincts ; un sort normal de même clé est prioritaire. Les sorts réservés aux ennemis ne sont pas proposés.

## Choisir un allié en exploration

- Le sélecteur de Statistiques, Équipement et Grimoire affiche l’équipe de la traversée. Seuls les personnages présents dans le profil peuvent modifier leur équipement et leur grimoire permanents. Un compagnon limité à la traversée reste sélectionnable pour consulter son état et équiper ses objets de traversée ; il ne possède pas de vestiaire permanent à modifier. Un compagnon recruté via une offre de PNJ rejoint le profil et participe aux prochaines traversées selon la composition de départ.
- La Besace propose un destinataire vivant pour les baumes et consommables de mana compatibles. Les PV et le mana sont modifiés sur ce membre uniquement, puis conservés pour le prochain combat. Un objet de charge de traversée cible le protagoniste ; un objet de réanimation se joue en combat sur un allié K.O. Les grimoires utilisables gardent leur sélection par personnage.
