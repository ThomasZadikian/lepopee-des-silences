# Combat illustré · Hall et Palier

Le lot ASTRA **Figures du Palais** fixe les silhouettes et leurs proportions : 89 fichiers contrôlés, 15 poses WebP. Seules les images de combat transparentes du dossier `art` entrent dans le jeu. Les planches PNG, le prototype, les portraits et les atlas d’exploration du lot ne remplacent pas les ressources canoniques.

Le registre [illustratedCombat.ts](../../apps/game-client/src/features/side-battle/illustratedCombat.ts) résout les clés de figurine, jamais le nom affiché. Les deux camps partagent une échelle en unités de scène ; le ratio peint détermine la largeur, et le pivot reste au centre bas. La projection des étiquettes et des cibles emploie la même géométrie. Le niveau et la rareté ne changent pas la taille.

La scène Three.js et le repli SVG donnent priorité à une seule illustration animée par le déplacement de son ancrage, avec un seul substitut si nécessaire. Au repos, les silhouettes fixes ne se déforment pas. L’écriture du Tome et son pupitre restent séparés de ce registre. Les variantes ne doivent s’afficher que sur un déclencheur identifié du combat, au même ancrage que la pose neutre.

Le halo du prototype correspond à `drop-shadow(0 0 5px #ffe192)`. Il suit le contour de la silhouette au survol ou au ciblage, sans réintroduire l’ancien contour posé au sol et sans remplacer les indications de menace ou de statut. Aucun de ces réglages ne pilote un choix du moteur.

Pour contrôler un prochain ajout : comparer les deux pièces, 16:9 et 21:9, deux instances de la même figure, une technique, un K.-O., la reprise de l’exploration et le rendu sans WebGL. Aucun contenu métier ne doit être ajouté par l’enregistrement d’un visuel.
