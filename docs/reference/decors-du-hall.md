# Le Hall : décor statique en pixels, unités procédurales

Le pilote est limité au Hall du Palais. L’exploration et le combat utilisent la même définition architecturale dans `hallInterior.ts`, sans image importée. Les motifs et matières des surfaces statiques se dessinent texel par texel dans `hallPixelTextures.ts`, puis se plaquent sur leur géométrie Three.js. Les flammes, halos, personnages et animations sont composés par leurs passes habituelles, sans sous-échantillonnage de la scène ni filtre HD-2D. Le secours SVG reste disponible, sans les textures WebGL.

- Les grands repères (portes, colonnes et escalier) et les positions tactiques ne changent pas. Les surfaces sont déterministes, mutualisées dans chaque scène, libérées à sa fermeture.
- Le meuble se règle par rapport à une figurine humaine debout, ici Thomas : assise au genou, table à hauteur de taille. Le salon et ses bougies restent regroupés. Les dalles sont du décor, pas une grille de déplacement. Le tapis n’est pas une limite de l’arène.
- Pour une autre salle, compose les matières en fonction de la caméra en jeu. Vérifie la lecture en traversée, en formation de combat et avec les lumières éteintes. Ne déduis pas la qualité en jeu d’un agrandissement de la seule texture.
