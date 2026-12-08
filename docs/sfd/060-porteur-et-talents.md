# SFD-060 · Le Porteur et ses talents

**Périmètre :** le Porteur uniquement. La classe est liée au personnage, et n'est pas choisie au départ. Les arbres des autres héros et la distribution de leurs rôles ne sont pas définis ici. La suspension publique des traversées depuis la reconstruction du Catalogue reste en place.

## Contre-garde

Capacité signature innée du Porteur. Elle ne demande pas d'objet, n'occupe pas un emplacement de sort à apprendre, et ne restaure aucune donnée de l'ancien seed. Elle dépense l'action du tour. Elle attend un seul coup admissible jusqu'à la prochaine activation du Porteur.

| Attaque adverse contre un autre allié | Interception | Riposte |
| --- | --- | --- |
| Physique directe, monocible, au corps à corps, touche | Oui | Oui si le Porteur reste debout |
| Physique directe, monocible, à distance, touche | Oui | Non |
| Physique avec une zone (rangée, plusieurs cibles ou carte entière) | Non | Non |
| Magique, même monocible | Non | Non |
| Coup manqué ou dégâts sur la durée | Non | Non |

Le rang de l'allié protégé n'est pas une condition. Le type et la portée déclarés de l'attaque gouvernent le résultat, pas le rang de l'attaquant. Une zone ne devient pas monocible parce que les autres cibles sont absentes ou K.-O. L'interception consomme la préparation ; les événements exclus ne la consomment pas. Si la Gardienne a déjà posé sa protection sur la cible et détourne ce coup, elle intervient en priorité et la préparation du Porteur reste active. L'impact utilise les défenses et la garde du Porteur. La riposte est une frappe séparée, pas un renvoi des dégâts encaissés. Elle ne coûte pas une seconde action, ne change pas le rang et ne déclenche pas une chaîne de contre-attaques.

Le menu de combat affiche l'action sur le Porteur sans sélection de cible. Le journal distingue l'attaque détournée, sa cible initiale, les dégâts subis par le Porteur et le coup de retour. Le serveur décide et enregistre le résultat ; le client rejoue ces étapes.

## Arbre permanent : direction à valider

Maquette proposée, sans achats, points ou déblocages fonctionnels connectés au profil. Le Carnet et le Portail distinguent « appris définitivement » et « équipé pour le prochain départ ». La compétence centrale est acquise. Les deux branches sont indépendantes ; elles ne constituent pas deux classes exclusives.

- **Interception** : une amélioration pourrait permettre une riposte après une flèche, sans ouvrir l'interception à la magie ni à la zone.
- **Placement** : Prendre l'avant et Repli couvert ouvrent des actions de mouvement différentes au lieu d'ajouter un bonus passif à chaque nœud.
- **Progression** : un point sur un jalon atteint pour la première fois est une hypothèse. Prix, jalons, nombre de nœuds, compétences équipables et conditions de déblocage restent à valider.

## Acceptation

Tester une action physique de mêlée et une à distance vers des alliés différents (y compris arrière), une zone physique avec une seule personne vivante, la magie, un coup manqué, une interception qui met le Porteur K.-O. et l'expiration sans déclenchement. Contrôler les PV, les rangs, l'ordre des événements et l'unicité de la riposte ; vérifier séparément que la classe reste fixe lors de la création d'un personnage.

Sources : [règles du Porteur](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/TacticalCombat.CounterGuard.cs), [ordre des impacts](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Effects/CombatSkillEffectResolver.cs), [relecture côté client](../../apps/game-client/src/features/side-battle/liveBattle.ts).
