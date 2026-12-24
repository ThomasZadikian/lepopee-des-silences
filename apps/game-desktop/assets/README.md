# Ressources natives d’Infinite Way

Le Camp et le vestibule du Temple chargent les données versionnées de ce
dossier (`camp.json`, `temple/atrium.json`, cartes, masques, portraits et
planches de déplacement). Ces données font partie du projet Godot : aucun
serveur, navigateur, exécutable Node ou autre client n’est utilisé pour les
lire ou les compiler. Les profils de géométrie des ateliers Hall et Palier
viennent de `packages/palace-content/spatial`, à la racine du dépôt.

Les trois outils ponctuels d’import de l’ancien client
(`extract.mjs`, `extract-temple.mjs`, `bake-gait.mjs`) restent consultables
dans l’historique à la révision `85f0aa289290`. Ils ne constituent pas une
chaîne de génération du jeu natif. Les résultats validés des imports
restent versionnés ici, de même que les quatre planches sources des
protagonistes (`porteur.webp`, `mina.webp`, `thomas.webp`, `mane.webp`),
exclues de l’export joueur.
