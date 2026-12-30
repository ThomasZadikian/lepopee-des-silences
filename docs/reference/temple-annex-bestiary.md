# Les trois créatures des annexes supérieures

Le bestiaire est propre au prologue : bibliothèque (Porcelaire), quartiers des prêtresses (Mue), sanctuaire ancien (Lithophage). Aucun ennemi de ce lot n'apparaît dans le vestibule, la galerie de circulation, le sous-sol ou No'Ooluth. Les formations des trois annexes peuvent varier, notamment un accompagnant. Aucune silhouette d'exploration : la rencontre se déclenche par distance réellement parcourue, sur l'autorité du compteur de la salle.

## Contrat de création

Les valeurs de Thomas sont les **statistiques du niveau 1, rareté commune** :

| Espèce | PV | PM | ATQ P | DEF P | ATQ M | DEF M | VIT | Focus | Registre |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Le Porcelaire | 95 | 45 | 9 | 5 | 4 | 7 | 8 | 1 | Mémoire |
| La Mue | 89 | 55 | 4 | 9 | 8 | 3 | 12 | 2 | Silence |
| Le Lithophage | 135 | 68 | 4 | 12 | 5 | 9 | 6 | 0 | Rupture |

Le rang 1 débloque une seule des trois branches, au niveau 2. Comme aucun talent supérieur n'est encore défini pour ces créatures du prologue, le niveau est borné à 1–2. La rareté reprend la distribution de campagne partagée, sans duplication de coefficients. Les coûts et recharges ci-dessous sont provisoires, à équilibrer en jeu.

- **Recollage** : soin de 15 % des PV max, 6 PM / recharge 2. Jet de porcelaine : puissance physique 8, 5 PM / recharge 1 ; recul de 50 % du dommage effectivement infligé (garde et PV), en PV du lanceur. Colle pâteuse : le soin d'un autre allié applique +20 % DEF P deux activations. Colle toxique : remplace le soin par Poison, 6 PM / recharge 2.
- **Filaments** : puissance magique 6, 5 PM / recharge 1 ; ralentissement. Fil de soie : multiplicateur de dégâts 1,30 sans amplifier l'altération. Branche filamentaire : une deuxième cible au même rang ou au rang voisin, jamais plus de deux. Fil doré : 75 % du dommage effectivement infligé, sans critique de soin supplémentaire.
- **Armure de pierre** : chaque dommage réellement reçu ajoute 2 points de pourcentage de défense physique ou magique selon la catégorie. Représentation cumulative sans le plafond générique de cinq stacks (magnitude / 2). Jet de pierre : 2 puissance par pierre, 5 PM / recharge 1 ; vide les deux compteurs lors du lancer. Griffe de pierre : +2 % ATQ P par dommage au lieu de défense. Tunnel : 7 PM / recharge 3 ; intouchable entre deux activations, puis surgissement (puissance physique 6) automatique au début de la prochaine activation, sans consommer une seconde fois les PM.

**Poison** : clé canonique `poison`, 7 % des PV max par activation, cinq activations. Remplace la définition générique du debug. Ralentissement : clé `slow`, −30 % de vitesse de base, cinq activations ; remplace le ralentissement générique du debug. Poison réappliqué : ajoute 7 points de pourcentage aux dégâts périodiques, sans renouveler la durée ni la cadence. Ralentissement réappliqué : renouvelle la durée, ne multiplie pas le malus. Les effets spécifiquement nommés d'autres talents ou lois (ex. Poison léger de la Troisième Tasse) restent distincts. Les règles globales de résistances, critiques périodiques et manifestation de garde restent applicables.

## Architecture et ressources

`AnnexEnemySkills` est le pendant du catalogue narratif `PrologueEnemySkills` dans le moteur, sans clone de sa résolution. Les actions emploient TacticalCombat, le véritable moteur de ciblage, le resolver, les ticks d'activation et les événements de rejeu. Les compétences ne débloquent pas les Arts avant la scène des lentilles. Le compteur `AnnexEncounterLedger` sauvegarde séparément chaque pièce, 45–65 pas, formation et rareté fixées avant le déclenchement. La victoire valide la transaction, les gains d'expérience (base provisoire 35/35/45), ressources et position ; une défaite conserve le checkpoint précombat. Le rendu utilise le même écran de combat, atlas Pixel expressif A 4 × 4 / 192 × 144, ancre 96,132, figures et portraits illustrés aquarelle clair-obscur. Les petites pièces de porcelaine et pierres sont des extraits de textures, animés indépendamment autour des appuis. Zone de combat haute du temple et plans latéraux peints dédiés, filtre d'horloge existant.

## Vérification

`--annex-bestiary-smoke`, scène `res://AnnexBestiaryProof.tscn` : profils, branches, états, walk réel, écran de combat, victoire et gains. Les scénarios géométrie des annexes et horloge ont leur parcours sans rencontre pour isoler leur sujet ; le nouveau scénario couvre les vrais combats et leur retour.
