# SFD-090 · Le Veilleur

Les valeurs de base suivent les [coefficients de groupe du Hall](030-combat.md#groupes-de-campagne-du-hall) en combat ordinaire avant progression.

Le Veilleur est un gardien **Déni**, au rang Avant, lié au Hall sous sa clé stable
`canon.enemy.veilleur-tapis`. Base : 90 PV, ATQ/DEF physiques 12/12, ATQ/DEF
magiques 10/16, vitesse 9, mana 60, focus 4, garde 0. Une rencontre ne contient
jamais plusieurs Veilleurs : il vient avec un ou deux autres résidents du Hall.
Sur un tirage solo, le Veilleur n’est pas choisi. Sans autre résident publié,
le profil ne suffit pas à ouvrir un Hall normal.

## Départ et niveau

À partir du niveau 2, le Veilleur reçoit une des trois branches. En traversée
classique, son niveau est tiré à un écart maximal d’un niveau du membre de
l’équipe ayant le plus de talents équipés, entre les niveaux 1 et 7. Cette règle
n’utilise pas les talents configurés dans l’atelier.
La rareté suit le tirage commun par salle (SFD-070). Le Veilleur peut faire
partie d’un groupe où un autre adversaire reçoit la rareté la plus élevée.
Rareté et talents s’additionnent sur les caractéristiques de base.

## Inné

**Regard protecteur** (15 mana, 1 tour complet de recharge) désigne un autre allié
vivant pendant trois activations du protégé. Un seul allié est protégé à la fois.
Après la garde, le Veilleur reçoit 25 % des PV que l’allié aurait réellement perdus,
sans recalculer la défense. Les effets qui modifient les dégâts subis du Veilleur
s’appliquent à sa part ; sa propre garde peut l’absorber. Pas de second déclenchement
en chaîne. Au K.-O. du Veilleur, la protection et son bouclier disparaissent.
Réappliquer les marques cumulables ou la brûlure du Veilleur sur la même cible
rafraîchit leur durée. Ce passif reste lorsque l’Inquisition remplace le Regard.

## Branches

Quand **Regard clairvoyant** attire effectivement un héros, un fil suit sa silhouette depuis le Veilleur pendant le glissement vers l’avant. Une cible déjà au premier rang ne rejoue pas le déplacement. Le changement de rang est celui enregistré par le moteur.

| Rang | Vigie | Inquisition | Clairvoyance |
|---|---|---|---|
| 1 | Le Regard soigne aussi 5 % des PV max de l’allié. | Remplace le Regard par une frappe physique de Déni (puissance 17, 15 mana, 1 tour complet de recharge). | Le Regard pose un bouclier consommé par le premier coup direct encaissé. Il renvoie 5 % de ce que la cible a encaissé en PV et garde. |
| 2 | Lorsqu’un allié non protégé subit des dégâts, le Veilleur gagne +2 % de dégâts, cumulable jusqu’à la fin du combat. | Une frappe réussie pose +3 % de dégâts subis. Tous les cumuls repartent pour 3 activations de la cible. | Quand le bouclier se consomme, chaque allié vivant récupère 1 % de ses PV max. |
| 3 | Si le Veilleur subit des dégâts en protégeant un allié, il éteint les appliques du Hall. Elles font perdre 10 points de précision aux deux camps tant qu’elles sont éteintes ; combat et exploration partagent le même état. | Trois cumuls sont consommés pour appliquer **Inquisition éternelle** : +5 % de dégâts subis jusqu’à la fin du combat, cumulable. | **Regard clairvoyant** (12 mana, 2 tours de recharge) : +4 % de dégâts subis et −10 % de vitesse pendant 3 activations. |
| 4 | **Veille éternelle** (3 tours de recharge) : +50 % de dégâts subis durant deux activations du Veilleur. S’il tombe sous cet effet, ses alliés encore vivants subissent −15 % de dégâts pour le reste du combat. | Le Veilleur inflige +5 % de dégâts aux cibles sous son Inquisition éternelle et ignore la portée de rang contre elles. | Regard clairvoyant attire immédiatement la cible à l’Avant, sans l’y bloquer. |
| 5 | **Dernière vigie** : partage à 50 % pendant Veille éternelle. Le malus de Veille éternelle s’applique à la part transférée. | **Sentence transmise** : si Inquisition met K.-O. une cible sous Inquisition éternelle, la prochaine cible différente atteinte reçoit un cumul permanent de 5 % et la marque temporaire normale. | **Reflet accusateur** : renvoie 15 % si l’auteur du coup est sous Regard clairvoyant ; consommation et soin à 1 % inchangés. |

Priorités IA : Vigie protège d’abord les alliés exposés, puis utilise Veille
éternelle lorsqu’elle est blessée ; Inquisition insiste sur une même cible
légale ; Clairvoyance vise l’adversaire qui a retiré le plus de PV dans le
combat, en départageant au premier tour par sa puissance offensive. Une frappe
de base évite l’inaction quand aucun sort ne peut être utilisé.

## Niveau 7 · Lanterne du Veilleur

La lanterne physique n’est ajoutée à la silhouette procédurale qu’au déblocage
du sort final, en WebGL et en SVG. Son impact est magique, de **Déni** et de type
feu pour les règles de feu existantes (puissance 22, 20 mana, recharge 4 tours).
Sur une cible blessée et survivante, la flamme inflige 10 % des PV réellement
retirés par l’impact, arrondis avec un minimum de 1, pendant cinq activations.
Le journal et le cadre indiquent la brûlure, le Veilleur qui l’a posée et sa durée.

## Publication et vérification

Fiche et sorts activables via `CatalogContent:PublishHallWatcher=true` dans
Catalog. Pas de vidage de la base ni de réactivation automatique des runs.
Le contrôle strict exige un autre résidant actif et compatible dans le Hall ;
ni le Porteur de Plateau ni la Sentinelle ne sont inventés ou publiés ici.
Les données d’essai couvrent l’escorte, les seuils de niveau, la protection,
la transmission d’Inquisition après reprise et le renvoi.
