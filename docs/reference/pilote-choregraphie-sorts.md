# Pilote de chorégraphie des sorts

Cette passe part du client publié à `6529a7a` (`feature/room-2`) et des illustrations
`Sorts-01-Edene` / planches de l’Atelier. Elle ne modifie aucun événement du moteur,
règle de combat, durée de lecture des résultats, réglage de caméra ou cinématique.

## Choix de mise en scène

| Famille | Changements | Signal conservé |
| --- | --- | --- |
| Mané : Jugement | Départ visible aux pieds, front d’onde qui s’élargit jusqu’au-delà des ennemis, puis s’éteint. La première unité soignée n’est plus la destination graphique de l’onde. | Un seul lancement. Les retours (soins, dégâts ou esquives) restent à leur place dans le replay. |
| Mané : Compassion | Un arc de pétales relie le miroir de Mané à la cible soignée, avant le motif de soin. | Pas de trajet de soin s’il n’y a pas de regain confirmé sur la cible sélectionnée. Le tic d’un état périodique reste un signal séparé. |
| Mina : Rémanence | La figure invoquée apparaît près de Mina, prend son élan, rejoint la cible, puis se replie. Les positions et poses natives de Mina ne sont pas déplacées. | La pose de frappe attend l’impact révélé ; esquive, immunité et annulation ne jouent pas une frappe réussie. |
| Thomas : Analyste, Érudition, Synthèse tactique | Des paquets de signes lisibles reviennent des sujets réellement analysés vers un seul grimoire ; le foyer rend la direction identifiable. | Seuls les résultats confirmés sont dessinés par sujet. Synthèse conserve un retour distinct pour une lecture et pour un impact réussi. |
| Porteur de Plateau : Service rapide, Grand service | Le plateau accélère puis retombe sur une courbe lisible ; la traînée le suit. Pour Grand service, le rebond quitte le premier impact avant le second. | Le rebond n’est lancé dans le pilote qu’avec un premier contact et un second résultat vérifiés. Une esquive conserve l’esquive ; elle ne fabrique pas un impact. |

Le mode mouvement réduit conserve des traces fixes sans traversal complet. Le repli
est accessible si un atlas nécessaire échoue, ou par `?painted-fx=off`. Le pilote
réutilise les poses peintes du lot : la mise en scène interpole leur déplacement ;
elle n’ajoute pas de nouvelles poses intermédiaires dessinées image par image.

## Suite

1. **Variantes conditionnelles** : Écho sentinelle, Sillage d’or, Recomposition,
   Temps dérobé. Mieux distinguer marquage, attente, réaction, protection et retour.
2. **Armes et ripostes** : impacts de base, Bond, Rafale, Serment, attaques sur les rangs.
   Donner une anticipation et une fin lisibles au geste existant sans déplacer la zone réelle.
3. **Ennemis et effets au sol** : Sceau, linteau, Révérence, renforts, marques, Palier et
   exercices. Éviter les variations qui ne se distinguent que par leur couleur.
4. **Terrain de recette** : comparer entrée/sortie, ordre des retours et cadrage avant
   de généraliser. Les vidéos de travail sont des captures de la vraie scène client
   avec réponses moteur simulées, pas des cinématiques ni une campagne connectée.
