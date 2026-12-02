# Rendu procédural PC du Palais

Le même atelier WebGL 2 sert l’exploration et le combat. Il est chargé à la demande et produit
des sprites temporaires, à double résolution. L’exploration et le combat gardent la projection,
les élévations, les coordonnées de clic et l’ordre de profondeur historiques. Aucun fichier
de texture ou de modèle n’est chargé.

| Actifs | Rendu |
| --- | --- |
| Sol ordinaire | Géométrie isométrique Three.js, matériau généré à partir de la palette et du type de surface de la salle. |
| Obstacles | Géométrie selon la famille d’obstacle (grille, colonne, rocher, étagère, tronc, cristal, etc.), sur le socle de la bonne élévation. |
| Mobilier | Kit natif pour 14 décors réutilisables, et conservation des modèles du pilote Hôpital. |
| Porteur et neuf autres figures avec un modèle natif | Maillages du pilote et Veilleur du Tapis, présents dans toutes les salles, avec deux poses de marche mises en cache. |
| Autres objets, personnages et monstres | Silhouettes procédurales existantes avec relief et éclairage WebGL. Aucun changement de variante ni d’ancrage. Ce ne sont pas de nouveaux maillages 3D individuels. |
| Marques métier, surbrillances et temps d’animation | Les signaux de jeu et leur ordre restent dans le compositeur. Les animations de déplacement, de caméra, de sorts et d’impacts réutilisent leurs chronologies et leurs coordonnées monde. |

Le cache des nouveaux bakes privilégie les sprites récemment utilisés et borne son empreinte en
pixels. Un contexte indisponible ou perdu rend la main au Canvas. En quittant une scène, textures,
géométries, cache et contexte sont libérés. Le décor ne modifie ni les cases bloquées ni les règles
de visibilité. L’adaptation mobile n’est pas comprise.

## Vérification

- Examiner les planches de sol et les variantes d’obstacle des 27 salles et 7 thèmes génériques ;
  contrôler les plans surélevés, portes, marques de recherche, danger et trajets.
- En navigation PC : déplacement, clic sur une case surélevée, changement de salle et repli sans
  WebGL 2. En combat : survol, déplacement, fin de tour, animation ennemie, caméra et effets de sorts.
- Vérifier les 27 animations de sort par comparaison de quatre phases temporelles et la remise à
  zéro en fin d’effet. Les entrelacements de plusieurs effets et la vitesse sur GPU physique restent
  à valider avant une promotion de la branche.

## Éclairage cel shading

Les matériaux 3D conservent leurs textures, leur lumière indirecte et leurs ombres portées.
Le terme d’éclairage direct est réparti en paliers, au lieu de posteriser l’image finale.
L’encrage des figures et des petits décors est mis en cache avec leurs sprites. Les ornements
et silhouettes 2D gardent leur transparence et utilisent les mêmes transitions franches.

En combat, un voile bleu discret est ancré aux cases du fond, avec un avant-plan un peu
plus chaud. Il se peint sur le sol avant les sélections et effets : les couleurs, la profondeur,
le clic, les déplacements et les effets tactiques ne changent pas. L’éclairage froid/chaud
propre à l’Hôpital reste prioritaire sur ce voile.
