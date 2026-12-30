# Décors : géométrie réutilisable

Première migration dans le Camp, après les retours du test du 30 décembre.
La carte déclare des polygones de **sol praticable**, pas une série de
trous pour les objets. `assets/prop-geometry.json` est le catalogue partagé
des empreintes : coordonnées normalisées relatives au bas-centre de chaque
image, marge de contact et mode de tri de profondeur. Le placement (position,
dimensions, miroir) transforme exactement cette empreinte dans l'espace du
monde. Une instance spéciale peut surcharger `geometry` ; une pièce portée
par un autre objet déclare `attached` et garde le tri de son support.
Les anciens composites avec empreintes particulières restent compatibles.

Le CampGrid est construit à partir du sol et des objets, avec contrôle précis
pendant les balayages clavier et les segments de trajet souris. L'ordre des
sprites solides correspond à l'extrémité avant de l'empreinte ; les petits
outils/cordes au sol et les cordes d'escalier passent derrière le personnage.
Les tentes fermées ont une empreinte et une profondeur communes à leurs
éléments superposés ; l'auvent ouvert conserve ses quatre poteaux indépendants.
Les ombres des objets solides sont calculées depuis la même empreinte.
Aucun changement des coordonnées du décor ne nécessite de repeindre le masque.

Les autres pièces ne sont pas automatiquement converties : leur géométrie
particulière (rivière, escaliers, dénivelés, passages saisonniers) doit rester
sous contrôle de leurs contrats existants jusqu'à une validation par carte.
