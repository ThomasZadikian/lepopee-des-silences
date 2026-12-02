# Pilote d’exploration : décor procédural de l’Hôpital

Le pilote s’active dans la salle Catalog `room.hopital`. La carte assemble le décor à partir de la grille et du plan de dessin existants. Aucune carte séparée, API ou donnée persistante à configurer.

- `hospitalScene.ts` décrit les recettes : dalles à joints et arêtes, parois lointaines à plinthes et faïence, lit à cadre tubulaire et drap plissé, armoire, perfusion, plateau, bandages et fleurs. Géométrie, bruit des matériaux et variantes sont générés par code, sans modèle ni texture chargés depuis un fichier.
- WebGL 2 rend chaque recette vers un Canvas en mémoire. La carte compose ensuite les résultats sur sa grille existante. Les images ne sont ni enregistrées dans le dépôt, ni rendues à chaque image. Angles, ancres au sol et déplacements restent ceux de la carte tactique.
- Les cases de jeu et leurs indicateurs restent sous le rendu actuel. Les autres salles, les personnages et les combats ne changent pas.
- La bibliothèque graphique est chargée à la demande dans l’Hôpital. Si WebGL 2 ne démarre pas, le rendu Canvas existant reste utilisable. Les ressources et le cache du pilote sont libérés en quittant la salle.

Vérification manuelle : comparer le même parcours dans l’Hôpital avec et sans WebGL 2. Contrôler les cases atteignables, les clics, les éléments derrière une paroi et le changement de salle. Mesurer le premier affichage et les déplacements sur un appareil modeste avant de généraliser.
