# Contenu partagé du Palais

`spatial/` contient les profils communs de géométrie du Hall et du Palier. Les
fichiers ont été repris à l’identique de la révision `85f0aa289290`. Godot et
Game Engine embarquent les mêmes fichiers et conservent leurs identifiants
`InfiniteWay.HallSpatial.v1` et `InfiniteWay.PalierSpatial.v1`. Une évolution
du découpage des salles doit être apportée ici, avec les tests de géométrie
correspondants ; ne pas créer de copie propre à un client.

Le Hall et le Palier restent des ateliers séparés du prologue natif. Le
déplacement des fichiers n’ajoute aucun raccordement ou événement jouable.
