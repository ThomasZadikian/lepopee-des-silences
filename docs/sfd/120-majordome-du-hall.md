# SFD 120 · Le Majordome du Hall

Les valeurs de base suivent les [coefficients de groupe du Hall](030-combat.md#groupes-de-campagne-du-hall) en combat ordinaire avant progression.

Chaque traversée normale du Hall du Palais réserve une des cinq profondeurs de combat au Majordome. Le tirage dépend de la run et du Hall visité, pas du nœud choisi : tous les chemins rencontrent le Majordome exactement une fois s’ils atteignent la sortie. Les autres combats conservent leur tirage ordinaire. Le Majordome est **Rare**, pas un boss ; ses deux Porteurs de Plateau initiaux sont communs, au niveau du Majordome moins 2 (minimum 1). La figurine de chaque nœud représente l’ennemi le plus rare de sa rencontre réelle ; en cas d’égalité, le premier dans la formation est retenu.

## Profil et techniques

Déni, rang Arrière. Statistiques avant progression : 145 PV, 19/17 en attaque/défense physiques, 16/19 en magiques, 9 vitesse, 10 garde, 125 mana, 5 focus, 5 esquive. Les bonus normaux de rareté, de talents et de salles s’appliquent.

| Niveau | Déblocage |
| --- | --- |
| 1 | **Révérence** : chaque allié vivant, Majordome compris, récupère 5 % de ses PV max et inflige +15 % de dégâts pendant 3 tours. 15 mana, recharge 4 tours. |
| 2 | Révérence ajoute un impact magique d’Effroi de puissance 8 sur chaque héros. |
| 3 | Chaque autre allié vivant retire 15 points au modificateur de dégâts subis du Majordome. Chaque mort alliée lui ajoute 5 points jusqu’à la fin du combat ; une mort sous Révérence lui donne aussi +5 % à ses attaques physique et magique. Les effets de mort se cumulent. |
| 4 | **Appel du Hall** : remplit jusqu’à deux places libres, sans dépasser trois ennemis vivants. Les renforts sont des Porteurs de Plateau communs, niveau du Majordome moins 1 (minimum 1). 0 mana, recharge 4 tours. |
| 5 | Le Majordome reste à l’Arrière tant qu’un autre allié vit. S’il a avancé alors qu’il était seul, un renfort le fait revenir à l’Arrière. |
| 6 | **Un peu de thé ?** : un allié récupère 25 % de ses PV max et gagne +10 % d’attaque physique et magique, ou un héros subit une frappe magique de Déni de puissance 25 puis +10 % aux dégâts subis si le coup réussit. Les modificateurs durent 3 tours. 25 mana, recharge 5 tours. |
| 7 | **Bienvenue**, passif : les héros infligent +15 % de dégâts et en subissent +25 % jusqu’à la fin du combat. |

La victoire donne deux **Éclats de forge du Palais** et un **Reste de thé**. Ils sont affichés séparément sous **Butin bonus**, sans choix supplémentaire. Les objets sont ramassés automatiquement si la besace le permet, sinon restent au sol ; le bilan distingue ces quantités à la victoire. En combat ou hors combat, une tasse rend 35 % des PV max et du mana max à chacun des alliés vivants. Elle ne ranime pas, se cumule en besace (20 maximum par pile) et ne se transmet pas à la traversée suivante.

La silhouette (costume, monocle, haut-de-forme et bâton) est générée en relief Three.js ou en SVG. L’entrée ajoute une révérence pendant le déplacement ; les techniques ont leurs propres gestes.

Quand la chute d’un allié modifie **Entourage**, la garde du Majordome s’ouvre visuellement après cette chute, y compris si elle est due à un dégât sur la durée. Un accent doré distingue le cas où la mort sous Révérence augmente aussi son attaque. Aucun effet ne se rejoue sur un bonus déjà actif.

L’Écho affiche « Bienvenu chez moi ! » au premier tour du Majordome, après l’introduction, l’avertissement de rareté et le portrait de tour, avant sa sélection d’action. La réplique ne se rejoue pas à la reprise d’une sauvegarde. Lorsque l’Appel du Hall fait réellement entrer un ou deux renforts, il annonce « Venez m’aider, mes amis ! » une fois pour cet appel. Le combat attend **Continuer** avant la sélection d’action pour le salut, et avant le geste et l’apparition des renforts pour l’invocation. Ce délai de lecture est laissé au joueur, y compris sans animations. L’Écho affiche la réplique précédente si le joueur en a vu une dans ce combat. Le serveur a déjà résolu les actions : la pause n’ajoute ni décision ni effet, et la lecture reprend au même événement.
