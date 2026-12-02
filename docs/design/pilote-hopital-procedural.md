# Pilote d’exploration et de combat : décor procédural de l’Hôpital

Le pilote s’active dans la salle Catalog `room.hopital`. La carte assemble le décor à partir de la grille et du plan de dessin existants. Aucune carte séparée, API ou donnée persistante à configurer.

- Les travées sont assemblées à partir de l’identité et de la géométrie de la salle : deux lits, une armoire, un paravent, une perfusion et un chevet. L’axe de passage et les accès restent libres. La position du groupe ne fait pas réattribuer le mobilier.
- La salle est montrée en coupe : parois hautes au fond et bords bas au premier plan. Une fenêtre fournit la lumière froide et une lampe de chevet la lumière chaude. Une grille de lumière commune calcule l’atténuation et les ombres simplifiées des meubles sur les dalles voisines, avant les marqueurs de jeu. Le sol de passage utilise une matière plus calme.
- `hospitalScene.ts` décrit les recettes du décor. `hospitalCharacters.ts` compose six alliés et trois ennemis de l’Hôpital, avec un accessoire et une silhouette propres à chacun. Le Porteur et les personnages compatibles utilisent ces variantes dans l’Hôpital, en exploration et au combat. Les figures sans recette conservent leur dessin actuel.
- WebGL 2 rend chaque recette vers un Canvas en mémoire. Aucun modèle, texture ou aperçu n’est chargé ou stocké. Les autres salles, les règles de jeu et les API ne changent pas.
- La bibliothèque graphique est chargée à la demande dans l’Hôpital. Si WebGL 2 ne démarre pas, le rendu Canvas existant reste utilisable. Les ressources et le cache du pilote sont libérés en quittant la salle.

En combat PC, le même kit dessine les sols en relief, les cloisons au fond et le mobilier des cases
déjà bloquées (lit, armoire, paravent, chevet). Les textures sont calculées selon la matière :
veines du terrazzo, fil du bois, trame du tissu et patine du métal. Les cases traversables restent
dégagées ; les élévations, les vides, les surbrillances et l’ordre de profondeur suivent toujours
le champ de bataille du moteur. Le décor ne modifie ni les déplacements ni les lignes de vue.
Ce chantier ne comprend ni adaptation mobile, ni extension aux autres salles.

Vérification manuelle : comparer le même parcours dans l’Hôpital avec et sans WebGL 2. Contrôler les cases atteignables, les clics, les éléments derrière une paroi et le changement de salle. Mesurer le premier affichage et les déplacements sur un appareil modeste avant de généraliser.
