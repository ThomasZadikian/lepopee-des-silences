# SFD-070 · Talents ennemis : traversées et atelier du Mannequin

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

**Périmètre livré :** **Île des développeurs → Configurer un combat d’essai → Mannequin**, lorsque l’atelier de combat de développement est disponible. Cet atelier ne publie pas les arbres du Hall et ne rouvre pas les traversées normales. Les valeurs et noms ci-dessous servent à éprouver le système, pas à équilibrer le Hall.

## Banc d’équilibrage

Le Mannequin commun de niveau 1 fixe la référence : **65 PV, 12 Attaque physique, 8 Défense physique**, Frappe de bois de puissance **16**. Traverse solide la porte à **19**. Compare le Déni commun niveau 7 (104 PV, 19 Attaque, 13 Défense) et le mannequin de même niveau et branche en rareté **Épique** (185 PV, 34 Attaque, 23 Défense). Les deux ont le même arbre ; seule la rareté change. Sans garde ni critique sur le Porteur (100 PV, 6 Défense), la même frappe inflige respectivement **28**, **37** et **49 PV**. Le bonus par pièce n’est pas appliqué dans ce banc.

Pour que les choix d’IA des branches restent distincts après la hausse de la frappe de base, Grincement passe de 18 à 21 selon le rang, Balayage de 20 à 23 et les techniques finales offensives valent 26 (Effroi) et 30 (Rupture). Les effets et la garde de Déni ne changent pas.

Le Porteur dispose du Coup de poing de puissance **14** et du Soin d’exercice (20 % des PV max de la cible, une activation complète avant de pouvoir le relancer). Le test n’ajoute ni sort permanent ni contenu au Catalogue.

## Configurer et lire un adversaire

On choisit son niveau (1 à 7) et, à partir du niveau 2, l’une de ses trois branches. Le moteur valide la combinaison avant de remplacer le combat de test existant. L’ennemi reste **Commun** ; sa base ne change pas, mais chaque point après l’inné gratuit ajoute **+10 % à ses caractéristiques de départ**, PV compris. Ce bonus s’ajoute à celui de la rareté lorsqu’elle n’est pas commune. Deux adversaires de même définition peuvent avoir des configurations distinctes. Les combats existants ne sont pas modifiés tant qu’on ne les remplace pas.

- **Niveau 1** : Frappe de bois, l’attaque physique innée, sans branche.
- **Niveaux 2 à 6** : un talent supplémentaire par niveau, dans la seule branche choisie.
- **Niveau 7** : les cinq talents de cette branche et Sursaut mécanique, un talent final qui change d’effet selon la branche.

Le niveau apparaît sur le cadre de combat, dans le coin supérieur droit. Hors sélection d’une cible, cliquer sur le Mannequin ouvre son dossier : rareté, niveau, nom de la branche, progression et liste des effets déverrouillés. **Voir les talents** ouvre l’Atlas des Veilles en plein écran et en lecture seule depuis la fiche, avec la constellation de cet ennemi. Dans une rencontre normale, le bouton est donc inaccessible tant que la cible n’est ni analysée ni connue. L’inné est au centre, les anneaux détaillent les talents actifs et le final apparaît uniquement s’il existe dans la configuration. Les ronds vides ne révèlent aucun talent. La vue reprend le montage appliqué par le moteur ; elle n’infère rien à partir du nom ni de la rareté et n’ajoute pas de talents héroïques. Les branches et le tirage des adversaires ne changent pas. Échap revient à la fiche sans lancer d’action. La configuration et les techniques sont conservées si l’on reprend le combat. Les ennemis sans arbre déclaré n’affichent pas de niveau estimé.

| Branche | Progression mise à l’essai | Sursaut mécanique |
| --- | --- | --- |
| Effroi | Grincement gagne des malus d’Attaque et de Vitesse, puis de la puissance et un ciblage de rang. Dès Hésitation, il préfère à couverture égale des cibles qui ne portent pas encore tous ces malus. | Onde magique sur le rang ciblé et ses rangs adjacents, qui réduit la Vitesse ennemie. |
| Rupture | Frappe de bois gagne en puissance. Balayage est une technique distincte qui vise le rang le plus peuplé et réduit la Défense après Fêlure. | Frappe physique renforcée sur un rang. |
| Déni | Arc-bouté accorde une garde plus élevée et un bonus de Défense ; sa recharge diminue. | Donne 18 points de garde et 4 points de Défense. |

Au niveau 7, les trois branches disposent de trois sorts : Frappe de bois, la technique de branche et Sursaut mécanique. Le menu de sélection du Mannequin présente toutes ses techniques apprises et grise celles qui ne sont pas disponibles ce tour. Les sorts en recharge portent leur nombre de tours restants au moment du choix. L’IA choisit parmi les techniques réellement disponibles, sans reposer une garde qui ne toucherait que des alliés encore protégés. Les anciens combats du Mannequin doivent être relancés pour tester ce montage. Le test ne crée ni objet, ni butin, ni progression permanente. Les registres offensifs d’essai n’introduisent pas de nouvelles faiblesses dans la matrice neutre de l’atelier.

## Traversées normales

Le parcours Infinite Way sait instancier un profil de talents propre à une définition ennemie active du Catalogue. Un profil de campagne indique les PV et la garde de base, le rang initial, l’inné, les branches de cinq talents, et leur final. Une instance reçoit l’inné et au plus une branche, choisie de façon reproductible à partir de la graine, de la traversée, du nœud et de sa place dans le groupe. À l’ouverture de chaque nouveau combat, le niveau de référence est le plus haut niveau de talents équipés dans l’équipe de la traversée. Pour un profil à branches, le tirage va de ce niveau −1 à ce niveau +1, dans les limites 1 à 7 : une équipe sans talents supplémentaires rencontre des niveaux 1 à 2, et une équipe avec un héros niveau 7 des niveaux 6 à 7. Modifier les talents agit sur les prochaines rencontres, sans toucher un combat déjà ouvert ni changer sa rareté. Les talents peuvent ajouter ou remplacer une technique du Catalogue. Les sorts actifs, leur ordre, leur recharge et leurs effets restent ceux résolus par le moteur ; le dossier affiche le montage sauvegardé, pas un nouveau tirage.

La rareté de l’instance vient du [tirage par salle](../reference/generation-unites.md#ennemis--du-bestiaire-%C3%A0-la-rencontre), séparé de la branche et du niveau. Pour un profil reconstruit, les statistiques partent de la fiche et reçoivent **en une seule application** le bonus de rareté et **+10 % par point après l’inné**. La classe de danger des anciens nœuds ne sélectionne plus les niveaux et ne multiplie ni les stats ni les dégâts. Les anciens coefficients Élite/Rare et de taille de groupe ne s’appliquent pas à ces profils. Les modificateurs explicites de la salle demeurent. Un ennemi sans profil reçoit aussi une rareté tirée, mais conserve les anciens coefficients du combat ordinaire pour ses stats de base. Le bonus du parcours multiplie ces caractéristiques déjà bonifiées : facteur `1 + 0,02 × pièces franchies`, sans arrondi intermédiaire.

La [référence de génération](../reference/generation-unites.md) décrit le contrat de configuration. Le raccordement n’injecte aucun mannequin, ne publie aucun profil du Hall et ne rouvre pas les traversées.

## Contenu restant à écrire

Un arbre distinct par définition d’ennemi, avec un moteur commun pour les branches et niveaux. La rareté ne doit pas limiter le talent final. Le [Grand mannequin d’entraînement](080-grand-mannequin.md) est le premier boss d’essai avec un arbre propre : une seule branche, cinq talents, un inné et un final. Les autres boss restent à traiter. Le [Veilleur](090-veilleur-du-hall.md) est le premier profil défini du Hall ; les deux autres restent à définir. Aucun mode de déblocage permanent des talents du Porteur n’est introduit ici.

Sources : [montage Mannequin](../../services/game-engine/src/Leds.GameEngine.Application/DevTools/DeveloperEnemyTalentTraining.cs), [tests moteur](../../services/game-engine/tests/Leds.GameEngine.UnitTests/DevTools/DeveloperEnemyTalentTrainingTests.cs), [dossier ennemi](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/EnemyBattleDossier.vue).
