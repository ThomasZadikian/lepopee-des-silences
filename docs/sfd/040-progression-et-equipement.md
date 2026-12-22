# SFD-040 · Progression, besace et équipement

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

> **État de la branche :** le Hall et son équipement de départ sont disponibles lorsque la boucle de combat du Hall est publiée. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** équipement permanent, inventaire de traversée, aperçu et synchronisation. Ne pas confondre une définition du Catalogue, un exemplaire possédé et un objet utilisable dans une traversée.

## Groupe de départ et profil permanent

La première traversée normale du Hall du Porteur, de Mina, de Thomas et de Mané fournit **40 exemplaires** : neuf pièces communes et une arme par héros. Les objets portés ne prennent pas de place en Besace. Un même exemplaire ne peut pas être porté deux fois ; une pièce retirée peut être équipée par un autre héros compatible. Leur provenance est « Hall du Palais · Équipement de départ ».

Dans cette campagne, les pièces détenues (portées ou en Besace), leur rareté, leur provenance et leurs emplacements sont conservés d’une traversée à la suivante, y compris après un abandon ou une défaite. Une case vidée reste vide. La nouvelle traversée reprend la dernière tenue du même compte, par identité de héros, même pour les compagnons dont l’identifiant de traversée change. Rien ne passe dans l’ancien inventaire Player : le moteur réinstancie la tenue pour la nouvelle traversée. Objets au sol, état du combat et consommables ordinaires ne sont pas repris. L’Île des développeurs reste indépendante.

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

Les bonus des armes se cumulent avec les pièces communes. Ils ne transforment pas l’action physique universelle **Attaque** en sort magique. La garde initiale ne constitue pas un point de garde régénéré chaque round. Une traversée déjà créée n’est pas rééquipée automatiquement. Aucun changement de butin ni d’équipement des ennemis.

## Améliorer le set du Palais

La première traversée normale du Hall reçoit **100 Éclats de forge du Palais** dans une seule pile de la Besace. Une nouvelle traversée conserve le solde de la réserve ; une reprise ou un abandon ne recrée pas d’éclats. La sortie d’un Hall avec au moins un combat résolu ajoute un éclat quand la pile a de la place ; une pile neuve est plafonnée à 100. L’Île des développeurs ne reçoit pas cette dotation ni ce gain de sortie. C’est une réserve commune qui n’entre pas dans la collection du profil.

Dans **Carnet → Équipe → Équipement → Tenue permanente**, le prochain palier d’une pièce portée indique sa rareté et son futur bonus. **Améliorer** consomme un éclat et avance l’exemplaire d’un seul palier. L’instance, l’emplacement, le porteur et la provenance sont conservés. Les éclats de forge ordinaires s’arrêtent au Légendaire. Un objet importé du profil Player ou une pièce d’une autre famille ne sont pas éligibles ; aucun changement en combat. Le moteur vérifie l’ancien palier avant de consommer l’éclat pour éviter une seconde amélioration en cas de requête répétée.

| Rareté | Pièce standard | Esquive (points) | Arme | Vitalité / mana max |
| --- | ---: | ---: | ---: | ---: |
| Commun | +1 | +1 | +5 | +10 |
| Non commun | +3 | +2 | +10 | +12 |
| Rare | +6 | +3 | +15 | +15 |
| Épique | +10 | +4 | +20 | +19 |
| Légendaire | +15 | +5 | +30 | +24 |

La Bague et le Bijou conservent leurs +10 communs ; chaque palier leur ajoute le même écart par rapport au commun qu’aux pièces standards. Un passage au non commun n’abaisse donc jamais un maximum. Les bonus d’équipement sont appliqués avant le bonus de caractéristiques des talents ; l’esquive reste un score en points, sans multiplicateur de talent. Un maximum augmenté ne soigne pas le porteur.

### Palier chromatique

Une victoire contre un monstre **Chromatique** donne un **Éclat chromatique** dans le Butin bonus. Hors combat, le Vestiaire dépense un Éclat chromatique sur une pièce légendaire portée du Palais. Il ne prélève pas d’éclat de forge ordinaire. Le palier Chromatique conserve le bonus légendaire et ajoute exactement **+5** à une seconde caractéristique tirée au sort : attaque physique, défense physique, attaque magique ou défense magique. Si le bonus principal concerne déjà l’une de ces quatre valeurs, elle est exclue du tirage. Ce bonus est acquis avec la pièce et n’est pas relancé à la reprise. La pièce ne peut pas être améliorée une seconde fois.

Les Éclats chromatiques ramassés (sans dotation initiale) et le bonus de la pièce suivent la Tenue permanente entre les traversées normales du Hall, indépendamment de la réserve de forge ordinaire. Les éclats restés au sol ne sont pas repris.

### Repère d’équilibrage : premier Hall, niveau 7

Calcul de seuils avec **Attaque** seule, sans pouvoirs actifs, affinités, soutien ni bonus de salles. Le Porteur entièrement légendaire dispose de 198 PV, 24 de garde initiale et 91 d’attaque physique (contre 29 en tenue commune). La garde tactique restante est remise à zéro à la fin de la rencontre et n’est pas reversée dans la suivante.

| Adversaire légendaire | PV + garde initiale | Attaque | Coups du Porteur pour le vaincre | Coups pour vaincre le Porteur |
| --- | ---: | ---: | ---: | ---: |
| Porteur de Plateau | 161 | 34 | 2 | 7 |
| Sentinelle du Seuil | 239 | 28 | 3 | 8 |
| Veilleur (normalement accompagné) | 194 | 26 | 3 | 9 |

Ce n’est pas une simulation de l’IA : l’ordre des tours, les rangs, les techniques et le nombre d’ennemis changent l’issue. Thomas plafonne actuellement au niveau 6. Aucun ajustement du bestiaire n’est appliqué par cette montée en rareté.

## Propriété des données

| Donnée | Autorité | Présentation |
| --- | --- | --- |
| Définitions d’objets, armes et sorts | Catalog : identité, type, métadonnées et effets, rareté, éligibilité à la conservation. | Fiches et descriptions dans l’interface. |
| Personnage et inventaire permanent | Player : possessions, Éclats du Palais du profil, équipement par personnage, sorts et progression permanente. | Équipe, Statistiques, Équipement. |
| Partie active et objets de traversée | Game Engine : groupe, ressources courantes, objets, effets, offres, instantané du profil utilisé pour le combat. | État de l’équipe, Besace, offres de nœud, récompenses. |

À l’ouverture d’une traversée, le Game Engine construit l’état initial à partir du profil Player. En cours de traversée, les échanges passent par des opérations explicites : les interfaces de profil ne pilotent pas directement une fiche de combattant déjà engagée.

## Statistiques dans le Carnet

En traversée, **Équipe → Statistiques** affiche les caractéristiques qui servent à démarrer le combat pour le membre sélectionné, pas la fiche permanente. La base, la contribution des pièces équipées et celle des talents sont distinguées lorsque la base est connue. Les altérations, lois et autres modificateurs propres au combat peuvent changer ces valeurs. Il n’existe plus d’attribution de points de caractéristiques.

## Équiper, comparer, utiliser

1. **Dans le Hall**, le **Vestiaire du Palais** affiche les portraits des membres, cinq emplacements fixes de chaque côté de la silhouette et, à droite, la fiche avec l’objet porté, sa provenance, son palier suivant et les pièces compatibles dans la Besace. La bordure reprend la couleur de rareté, et le texte du volet nomme ce palier. Une amélioration ne déplace pas la case. Hors traversée, le comparatif historique du profil Player reste indépendant.
2. **Équipement de traversée.** Dans le Carnet, choisir **Besace → objet → personnage → emplacement → Équiper**, ou **Équipe → Équipement → Tenue permanente**. Tous les membres présents, même les compagnons de test, peuvent porter les objets de la Besace compatibles avec l’emplacement. Le Game Engine vérifie la possession de cet exemplaire, les maîtrises et les groupes uniques du Catalogue. Cette action est disponible entre les combats et n’ajoute rien au profil.
3. **Remplacement et retrait.** L’objet équipé quitte la Besace. S’il remplace un objet de la traversée, l’objet précédent revient dans la Besace. Retirer un objet depuis **Tenue permanente** le rend à la Besace si une place est libre et restaure la tenue du profil à cet emplacement si un équipement permanent y avait été importé. Le kit du Hall, lui, rejoint simplement la Besace. Les statistiques, le contrat d’attaque de l’arme principale et les sorts des équipements s’appliquent aux combats suivants. Les PV et le mana actuels ne remontent pas ; ils sont plafonnés au nouveau maximum. Après un changement dans la tenue de traversée, la tenue permanente ne l’écrase pas.

4. La **Besace** présente les objets détenus et les actions prises en charge (utiliser, lire un texte narratif, équiper ou transvaser). L’ancien système d’apprentissage par des grimoires n’est plus disponible. Les sorts jouables viennent de la classe, des talents et des effets d’équipement pris en charge.
5. Hors équipement et réserves de forge du Hall, les objets ordinaires ne deviennent pas permanents par simple apparition dans la Besace. L’objet choisi après un combat rejoint la Besace. Si elle ne peut pas le recevoir, il reste au sol dans la salle et le jeu propose de l’échanger contre un objet détenu ou de le laisser. Les objets de combat éligibles à la conservation peuvent ensuite être gardés ou équipés via le parcours de conservation, sans attribution permanente automatique. Hors combat, une offre réglée peut ajouter directement dans Player un objet éligible. Tous les achats utilisent les Éclats du Palais ; les Éclats de forge et les Éclats chromatiques ne servent qu’à améliorer l’équipement.

## Marchand du Hall

- Le Comptoir propose une seule transaction par pièce en campagne. Fermer sans échange ne consomme rien : on peut rouvrir le Comptoir tant qu’on reste à l’entrée. Le seul article proposé à l’achat dans le Hall est le **Reste de thé**, si sa définition est disponible dans le Catalogue, au prix de sa rareté. Si cette définition est indisponible, aucun article de secours n’est proposé ; la vente de consommables admissibles et le départ restent possibles. Le Hall ne lit plus la table historique `reward.item.default`, même si elle est encore stockée. Les usages de cette table hors du Hall ne changent pas.
- Seuls les consommables de traversée utilisables, effectivement dans la Besace, sont repris. Ni pièces d’équipement, ni matériaux d’amélioration, ni objets au sol. Le tarif de cette première version est de 10 % du prix d’achat de la rareté. La vente retire une unité de la pile, inscrit l’échange au journal et crédite les Éclats du Palais au compte via le même mécanisme différé et idempotent que les victoires. Pas de revente créditée en mode test.
- Le serveur vérifie le propriétaire de l’offre, le solde de l’achat et la place en Besace. Un achat impossible laisse l’offre ouverte. L’offre en cours est reprise au rechargement. Si elle date d’avant le retrait du stock historique, les anciens articles à acheter sont masqués et leur sélection est refusée par le serveur ; on peut toujours quitter ou vendre. Un achat ou une vente réussi ne peut pas être répété dans la même pièce.
- Pour vérifier le retrait du stock historique, ouvrir le Comptoir dans un Hall dont le Catalogue contient encore `reward.item.default`. Aucun article de cette table ne doit être proposé. Sans Reste de thé publié, vérifier que l’on peut toujours vendre un consommable admissible ou quitter sans transaction.

### Exploration libre

Dans le Hall libre, la carriole reste à l’entrée. On doit être arrivé à
portée et en vue du Comptoir pour conclure un achat ou une vente. On peut
s’en éloigner et revenir, sans réapprovisionnement et sans étape de carte.
Le Reste de thé publié est un consommable rare à **350 Éclats du Palais**.
L’échange est confirmé expressément, une fois par instance du Hall.

Un solde insuffisant laisse la possibilité de retenter un **nouvel** achat
plus tard. Si la réponse au paiement est incertaine, le jeu permet de
vérifier le **même** échange après rechargement. Tant qu’il est en attente,
on ne peut ni quitter la pièce, ni modifier la Besace, ni abandonner la
traversée. L’objet n’apparaît qu’après confirmation. La vente et son crédit
gardent les règles du Comptoir historique. Voir le
[contrat de règlement spatial](../reference/architecture-c-hall.md#lot-18--le-comptoir-du-hall-en-exploration-libre).

## Vérification fonctionnelle

- Comparer deux exemplaires pour un emplacement, lire les variations, annuler, vérifier que le personnage n’a pas changé, puis confirmer et recharger l’écran.
- Équiper le Gantelet de trempe depuis la Besace sur un compagnon de traversée. Vérifier la disparition du même exemplaire de la Besace, ses bonus d’attaque, l’absence d’ajout au profil et le retour de l’exemplaire après retrait. Avec une arme, vérifier séparément le contrat de l’attaque de base.
- Accepter un objet et observer la Besace, puis vérifier séparément que l’ajout permanent dépend de l’éligibilité. Tester aussi le parcours d’un échange au sol et un achat sans fonds suffisants ; l’objet ne doit pas être acquis silencieusement.
- Améliorer le casque, vérifier que sa case ne bouge pas, retirer une cape, abandonner la traversée puis en lancer une nouvelle : palier, défense, cape en Besace et solde de forge doivent être conservés.
- Vérifier les opérations en combat : aucun rééquipement de profil ne doit se répercuter sur un combat déjà actif via la resynchronisation.

## Sources de vérité

- [Vestiaire et onglets](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/pages/TeamHubPage.vue), [comparaison/confirmation d’équipement](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/runs/components/team-management/ItemManagementTab.vue), [Besace](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/shared/components/BesacePanel.vue).
- [Commandes d’équipement Player](../../services/player/src/Leds.Player.Application/Players/Equipment/EquipmentCommands.cs), [commandes d’équipement de traversée](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ChangeRunEquipment/ChangeRunEquipmentCommand.cs), [instantané de départ](../../services/player/src/Leds.Player.Application/Players/GetPlayerRunSnapshotQueryHandler.cs), [synchronisation du groupe](../../services/game-engine/src/Leds.GameEngine.Application/Runs/SyncPartyStats/SyncPartyStatsCommandHandler.cs).
- [Reconstruction du Catalogue](../reference/reconstruction-catalogue.md), [construction des offres](../../services/game-engine/src/Leds.GameEngine.Application/Rewards/RewardOfferFactory/RewardOfferFactory.cs), [sélection d’une récompense](../../services/game-engine/src/Leds.GameEngine.Application/Rewards/SelectReward/SelectRewardCommandHandler.cs).
- [Tests du comparatif](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/runs/components/team-management/ItemManagementTab.test.ts), [tests de sélection de récompense](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Rewards/SelectReward/SelectRewardCommandHandlerTests.cs).

## Techniques de combat

Le Grimoire et les sorts hors talents sont décommissionnés : il n’y a plus d’apprentissage ou d’équipement manuel de sorts, ni d’injection par les DevTools. Les nouvelles rencontres composent les actions des héros à partir des actions de base et des techniques innées ou débloquées par leurs talents. Les kits des ennemis restent gérés par leurs définitions et arbres propres. Les records historiques ne sont pas supprimés, mais ne fournissent plus de sorts autonomes aux nouveaux combats.

## Choisir un allié en exploration

- Le sélecteur de Statistiques et d’Équipement affiche toute l’équipe de la traversée. Un compagnon limité à la traversée reste sélectionnable pour consulter son état et équiper ses objets ; le vestiaire du Hall réassocie les héros par définition Catalogue à la traversée suivante. Les offres des PNJ ne recrutent plus de compagnon permanent.
- La Besace propose un destinataire vivant pour les baumes et consommables de mana compatibles. Les PV et le mana sont modifiés sur ce membre uniquement, puis conservés pour le prochain combat. Un objet de charge de traversée cible le protagoniste ; un objet de réanimation se joue en combat sur un allié K.O.

### Éclats du Palais à la victoire

En traversée normale, chaque adversaire effectivement vaincu donne des **Éclats du Palais** à la victoire :
commun 2–5, non commun 6–9, rare 11–15, épique 17–22, légendaire 30.
Les adversaires de même espèce sont comptés individuellement. Les tirages sont déterministes pour le combat ;
le bilan affiche le total, puis la monnaie est créditée automatiquement au compte. Aucun crédit en cas de
fuite, de défaite, ou en atelier. Cette monnaie n'est ni un objet de besace ni un Éclat de forge du Palais.
