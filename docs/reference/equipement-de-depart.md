# Équipement de départ du prologue

Le Porteur, Mina, Satyr et Hizumi possèdent chacun six pièces et une arme personnelle **communes** à la création d’une traversée ; ce sont 28 instances distinctes du catalogue d'équipement natif. Aucun objet ne doit être acheté, aucune notification ni bonus de set n'est déclenché. Les autres emplacements restent libres.

| Emplacement | Objet | Bonus |
| --- | --- | --- |
| Torse | Gilet de fouilles | Défense physique +1 |
| Ceinture | Ceinture de cuir | Défense magique +1 |
| Jambes | Pantalon de toile | Défense physique +1 |
| Pieds | Bottes de marche | Vitesse +1 |
| Mains | Gants de travail | Attaque physique +1 |
| Anneau | Anneau de fer | Attaque magique +1 |

Total de la tenue : +1 attaque physique, +1 attaque magique, +2 défense physique, +1 défense magique et +1 vitesse. Les PV, les PM, la garde et le focus restent inchangés. Valeurs initiales de travail, à réévaluer lors de la passe d'équilibrage des talents et des rencontres.

| Personnage | Arme | Bonus |
| --- | --- | --- |
| Le Porteur | Lanterne de voyage | Attaque physique +1 |
| Mina | Bracelet de tissu pour Ourson | Attaque physique +1 |
| Satyr | Livre de poche | Attaque magique +1 |
| Hizumi | Sceptre de bois brut | Attaque magique +1 |

Les six vêtements et les armes sont centralisés dans `NoOoluthEquipment.PrologueKit` et `NoOoluthEquipment.PrologueWeapon`. Chaque arme réutilise l'icône de sa famille et ne peut être équipée que par son propriétaire. L'équipement est visible avant le déverrouillage des Arts, modifiable via les actions habituelles et projeté dans les statistiques réelles du duel et des autres combats. L'ancien cadeau d'explorateur de No'Ooluth reste indépendant et ne remplace jamais une pièce déjà portée.

Une ancienne partie du prologue chargée depuis le titre reçoit le kit une seule fois si elle ne le possède pas. Une ancienne partie possédant déjà les six vêtements par héros reçoit seulement les quatre armes, même dans No’Ooluth. Les armes et les pièces déjà portées ne sont pas remplacées : si l’emplacement est occupé, l’arme de base reste dans l’inventaire. Les anciennes archives d’origine ne sont pas réécrites au chargement ; les sauvegardes suivantes conservent les 28 instances. Aucun kit n’est ajouté aux anciennes parties de No’Ooluth qui n’avaient pas déjà la tenue du prologue.
