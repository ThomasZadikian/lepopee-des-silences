# SFD-070 · Talents ennemis : atelier du Mannequin

**Périmètre livré :** **Île des développeurs → Configurer un combat d’essai → Mannequin**, lorsque l’atelier de combat de développement est disponible. Cet atelier ne publie pas les arbres du Hall et ne rouvre pas les traversées normales. Les valeurs et noms ci-dessous servent à éprouver le système, pas à équilibrer le Hall.

## Banc d’équilibrage

Le Mannequin commun de niveau 1 fixe la référence : **65 PV, 12 Attaque physique, 8 Défense physique**, Frappe de bois de puissance **16**. Traverse solide la porte à **19**. Compare le Déni commun niveau 7 (104 PV, 19 Attaque, 13 Défense) et le mannequin de même niveau et branche en rareté **Épique** (130 PV, 24 Attaque, 16 Défense). Les deux ont le même arbre ; seule la rareté change. Sans garde ni critique sur le Porteur (100 PV, 6 Défense), la même frappe inflige respectivement **24–32**, **32–43** et **36–49 PV**. Le bonus par pièce n’est pas appliqué dans ce banc.

Pour que les choix d’IA des branches restent distincts après la hausse de la frappe de base, Grincement passe de 18 à 21 selon le rang, Balayage de 20 à 23 et les techniques finales offensives valent 26 (Effroi) et 30 (Rupture). Les effets et la garde de Déni ne changent pas.

Le Porteur dispose du Coup de poing de puissance **14** et du Soin d’exercice (20 % des PV max de la cible, une activation complète avant de pouvoir le relancer). Le test n’ajoute ni sort permanent ni contenu au Catalogue.

## Configurer et lire un adversaire

On choisit son niveau (1 à 7) et, à partir du niveau 2, l’une de ses trois branches. Le moteur valide la combinaison avant de remplacer le combat de test existant. L’ennemi reste **Commun** ; sa base ne change pas, mais chaque point après l’inné gratuit ajoute **+10 % à ses caractéristiques de départ**, PV compris. Ce bonus s’ajoute à celui de la rareté lorsqu’elle n’est pas commune. Deux adversaires de même définition peuvent avoir des configurations distinctes. Les combats existants ne sont pas modifiés tant qu’on ne les remplace pas.

- **Niveau 1** : Frappe de bois, l’attaque physique innée, sans branche.
- **Niveaux 2 à 6** : un talent supplémentaire par niveau, dans la seule branche choisie.
- **Niveau 7** : les cinq talents de cette branche et Sursaut mécanique, un talent final qui change d’effet selon la branche.

Le niveau apparaît sur le cadre de combat, dans le coin supérieur droit. Hors sélection d’une cible, cliquer sur le Mannequin ouvre son dossier : rareté, niveau, nom de la branche, progression et liste des effets déverrouillés. Le dossier reprend le montage appliqué par le moteur ; il n’infère rien à partir du nom ni de la rareté. La configuration et les techniques sont conservées si l’on reprend le combat. Les ennemis sans arbre déclaré n’affichent pas de niveau estimé.

| Branche | Progression mise à l’essai | Sursaut mécanique |
| --- | --- | --- |
| Effroi | Grincement gagne des malus d’Attaque et de Vitesse, puis de la puissance et un ciblage de rang. Dès Hésitation, il préfère à couverture égale des cibles qui ne portent pas encore tous ces malus. | Onde magique sur le rang ciblé et ses rangs adjacents, qui réduit la Vitesse ennemie. |
| Rupture | Frappe de bois gagne en puissance. Balayage est une technique distincte qui vise le rang le plus peuplé et réduit la Défense après Fêlure. | Frappe physique renforcée sur un rang. |
| Déni | Arc-bouté accorde une garde plus élevée et un bonus de Défense ; sa recharge diminue. | Donne 18 points de garde et 4 points de Défense. |

Au niveau 7, les trois branches disposent de trois sorts : Frappe de bois, la technique de branche et Sursaut mécanique. Le menu de sélection du Mannequin présente toutes ses techniques apprises et grise celles qui ne sont pas disponibles ce tour. Les sorts en recharge portent leur nombre de tours restants au moment du choix. L’IA choisit parmi les techniques réellement disponibles, sans reposer une garde qui ne toucherait que des alliés encore protégés. Les anciens combats du Mannequin doivent être relancés pour tester ce montage. Le test ne crée ni objet, ni butin, ni progression permanente. Les registres offensifs d’essai n’introduisent pas de nouvelles faiblesses dans la matrice neutre de l’atelier.

## Suite prévue, non implémentée

Un arbre distinct par définition d’ennemi, avec un moteur commun pour les branches et niveaux. La rareté ne doit pas limiter le talent final. Le [Grand mannequin d’entraînement](080-grand-mannequin.md) est le premier boss d’essai avec un arbre propre : une seule branche, cinq talents, un inné et un final. Les autres boss restent à traiter. Les arbres du Hall et le tirage des niveaux en traversée ne sont pas livrés par cet atelier.

Sources : [montage Mannequin](../../services/game-engine/src/Leds.GameEngine.Application/DevTools/DeveloperEnemyTalentTraining.cs), [tests moteur](../../services/game-engine/tests/Leds.GameEngine.UnitTests/DevTools/DeveloperEnemyTalentTrainingTests.cs), [dossier ennemi](../../apps/game-client/src/features/side-battle/EnemyBattleDossier.vue).
