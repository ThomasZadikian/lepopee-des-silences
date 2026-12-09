# SFD-080 · Grand mannequin d’entraînement

**Île des développeurs → Configurer un combat d’essai → Grand mannequin (boss).** Combat hors canon, sans équipement, butin ni progression de compte, disponible seulement lorsque l’atelier de combat de développement est ouvert. Le Hall n’est pas modifié ; le [petit Mannequin](070-talents-ennemis.md) sert de référence pour les combats ordinaires.

## Rencontre

Grand mannequin, registre **Effroi**. L’exemple ci-dessous utilise un boss **Épique niv. 7** et deux mannequins communs niv. 1. Le configurateur laisse choisir ses compagnons et leur nombre, ainsi que son niveau et sa rareté. L’aura violette signale le boss, pas un niveau ni tous les ennemis épiques. Il arrive à l’arrière, accompagné de deux mannequins d’entraînement à l’avant (65 PV chacun dans ce scénario). Son arrivée fait trembler le sol sans dégâts.

Les valeurs ci-dessous sont les **bases**, avant bonus. L’arbre complet ajoute +60 % et la rareté Épique +40 %. Ce boss démarre donc à **500 PV**, avec **50** dans chaque caractéristique physique, **70** dans chaque caractéristique magique, **20** en Vitesse et en Garde, **300** en Mana, **10** en Focus et en Mouvement.

| PV | Attaque et Défense physiques | Attaque et Défense magiques | Vitesse | Garde | Mana initial / max | Focus | Mouvement |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 250 | 25 chacune | 35 chacune | 10 | 10 | 150 / 150 | 5 | 5 |

## Référentiel jouable

La Frappe de bois massive garde sa puissance **20**. Cocher **Équipe renforcée** pour comparer avec le profil à 220 PV et 19 de Défense, distinct du Porteur de départ (100 PV, 6 de Défense). Sans garde, critique ni autre effet et avec la Terreur : **49–67 PV** contre le profil renforcé et **62–84 PV** contre le profil de départ.

Dans l’atelier uniquement : Coup de poing de puissance **14** ; Soin d’exercice à **20 % des PV max de la cible**, avec une activation complète de recharge. La **Frappe d’ouverture** coûte 20 mana, se recharge en trois activations complètes, et ne peut viser que le Grand mannequin à l’avant si son talent Faiblesse est actif dans l’arbre. Elle permet à l’équipe d’essai de concentrer ses dégâts pendant l’ouverture sans changer les techniques du jeu normal.

## Arbre et combat

Une seule branche. Au niveau 7, la fiche du boss expose l’inné, les cinq talents, le final et le niveau calculé sur ses propres talents. Le moteur accepte également une branche de taille plus courte ; seuls les rangs et le final effectivement déverrouillés sont actifs.

- **Aura menaçante (inné)** : +10 % aux attributs de combat des autres mannequins (attaques, défenses, vitesse, focus et mouvement), pas aux réserves de PV, garde et mana. Le bonus disparaît avec le boss.
- **Montée en force** : après une attaque, avance d’un rang, cumule +2 % aux deux Attaques et −2 % aux deux Défenses jusqu’au Balayage.
- **Balayage de bois** : s’il commence son action à l’avant, frappe le rang de sa cible en entier, saute à l’arrière et efface les cumuls de Montée en force.
- **Secousse du retour** : ce saut arrière ôte 2 % des PV max de toutes les unités debout, boss compris. Arrondi à l’unité, minimum 1, sans passer par la garde.
- **Bouclier forcé** : à l’arrière, détourne un coup qui le touche vers son mannequin debout le plus avancé (puis ordre de formation). Ce mannequin reçoit ×1,5, avec sa propre défense et sa garde.
- **Faiblesse** : lors d’un même passage à l’avant, les impacts directs qui retirent des PV (pas la garde) se cumulent. Dès 15 % de ses PV max (75 PV avec l’arbre complet et la rareté Épique), le boss est repoussé à l’arrière et lui fait passer deux activations. Pendant ce temps il subit +15 % de dégâts. Ses alliés gagnent +5 % de dégâts jusqu’à la fin du combat ou la chute du boss. Le compteur survit à la reprise mais repart de zéro quand le boss quitte l’avant. Le recul forcé n’est pas le saut du Balayage.
- **Terreur (final)** : tant que le boss est debout, les héros subissent +4 % de dégâts ordinaires.

**Rotation mortelle** : bond jusqu’au rang du milieu des héros, trois frappes physiques séparées de 25 % des dégâts normaux chacune. Le rang avant perd 15 % de Vitesse pour sa prochaine activation. Coût 20 mana, quatre activations complètes de recharge. La Rotation requiert une cible au milieu et le mana disponible ; à l’avant le Balayage est prioritaire. Les autres attaques privilégient les héros aux PV restants + garde les plus faibles parmi les cibles à portée.

- **À 50 % de PV ou moins**, il appelle un seul renfort à l’avant. Si trois ennemis sont debout, l’appel attend un emplacement libre. Le nouvel ennemi remplace visuellement le K.O. de la place reprise et rejoint l’initiative au round suivant. Un cartouche central « Le mannequin invoque un allié » reste visible pendant l’invocation.
- **À 25 % de PV ou moins**, une seule fois, dès qu’il n’est plus sous Faiblesse, le boss parcourt les rangs depuis sa position : rejoint l’arrière s’il ne s’y trouve pas, repasse par le milieu et l’avant (cumuls), balaie puis saute à l’arrière (réinitialisation et secousse). Pas de mécanique obligatoire additionnelle.

Le renfort et les seuils consommés sont conservés à la reprise. La couleur, le gabarit et les mouvements sont procéduraux ; chaque impact et changement de rang est rejoué dans l’ordre et la chronologie reste lisible sans animations.

Sources : [scénario](../../services/game-engine/src/Leds.GameEngine.Application/DevTools/DeveloperBossTraining.cs), [mécaniques](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/TacticalCombat.TrainingBoss.cs), [chronologie](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Effects/CombatSkillEffectResolver.TrainingBoss.cs), [tests](../../services/game-engine/tests/Leds.GameEngine.UnitTests/DevTools/DeveloperBossTrainingTests.cs).
