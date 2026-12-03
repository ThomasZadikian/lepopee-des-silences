# Infinite Way : parcours normal

## Ouvrir

Sur `feature/infinite-way`, lancer `.\scripts\dev\start-dev.ps1`. Connecte-toi puis choisis **Nouvelle traversée** depuis le seuil. La route `/infinite-way` reste un atelier de test distinct du parcours normal.

## Contrat

- Une nouvelle traversée normale commence dans le Hall. La grille de déplacement et le brouillard d’exploration laissent place à un graphe : 4 entrées, 5 événements de deuxième niveau, 3 événements de troisième niveau et jusqu’à 3 portes de sortie. Chaque entrée donne accès à 3 événements suivants. Les chemins se rejoignent et l’état de la traversée est conservé.
- L’événement le plus récent détermine les prochains nœuds. Le moteur valide les liens et ne permet ni de franchir une porte prématurément, ni de se déplacer librement sur la grille d’exploration.
- L’entrée persiste les mêmes nœuds, parents, états et positions que le moteur sait déjà sauvegarder. Pas de nouvelle table, de migration de données ou de conversion forcée des anciennes sauvegardes. Une partie amorcée sur l’ancien format garde ce format.
- Les portes viennent de la table des pièces accessibles du Catalogue, avec un tirage reproductible en cas de choix supérieur à trois. Les ambiances, lois, malédictions, PNJ, marchands, récompenses et combats gardent leurs pipelines existants. Le premier PNJ du Hall est le Majordome du Catalogue. Hors des entrées scénarisées du Hall, les types d’événements continuent d’utiliser les profils par famille de pièce ; un scénario distinct n’a pas été écrit pour chacune.
- La génération de terrain d’exploration n’est pas utilisée en Infinite Way. Une arène fixe sert au combat tactique, qui garde déplacements, tours, récompenses et fuite selon le type d’ennemi. Le butin secondaire récupérable est rangé automatiquement après combat ; la récompense principale conserve son choix. Si la besace est pleine, **Butin à comparer** ouvre le choix d’échange existant.
- Les sauvegardes préexistantes, les bacs à sable et l’Atelier de cartes utilisent toujours les mécanismes historiques, conservés pour eux. On peut rétablir l’ancien format **pour les nouvelles parties** via `InfiniteWay__Enabled=false` ; cela ne change pas les parties qui ont déjà été créées.

## Contrôles

Le nouveau plateau affiche les choix disponibles et le trajet effectué. Les repères 3D sont générés par code, avec un plan lisible sans WebGL. **Animations** règle la lumière du trajet choisi, les rotations et particules sans bloquer la résolution d’événement. Le statut de run, la besace, l’équipe, le journal et les commandes de sauvegarde restent ceux du jeu.
