# Les horizons du Palais

Le [lot Horizons](../../apps/game-client/src/assets/horizons) fournit un ciel commun peint et trois vues WebP de salles : Hall éclairé, Hall aux appliques éteintes et Palier. Les vues représentent l’architecture seule. Les aperçus et les fichiers de production du lot ne sont pas inclus dans le client.

> Référence du diorama historique. La [carte peinte à angle fixe](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles) ne dévoile pas la pièce précédente en tournant la caméra. Une éventuelle déclinaison sur fond peint doit être conçue séparément ; l’orbite ne fait pas partie du nouveau standard.

## Présentation et état

Le ciel fait partie du diorama d’exploration, pas du combat ni des cinématiques. La vue de la dernière salle traversée se dévoile lorsqu’on tourne vers l’entrée de la salle actuelle (+Z pour le Hall et le Palier). L’angle, l’inclinaison et le zoom règlent la position et le fondu de la vue ; la salle courante et les objets restent devant. Le ciel ne dérive pas quand le mouvement est désactivé. Le repli sans WebGL conserve son décor fixe.

[Le suivi de traversée](../../apps/game-client/src/features/infinite-way/palaceHorizon.ts) conserve au plus la salle courante et la clé graphique de la précédente, dans le stockage de session de l’onglet. La vue ne passe pas d’une traversée à une autre. Une reprise sans historique, une salle non référencée ou une vue manquante laissent le ciel seul. Aucun rendu 3D supplémentaire, aucune capture de la partie et aucune écriture dans la sauvegarde.

## Ajouter une salle

Exporter une vue WebP sur fond transparent, depuis le décor en jeu, sans unités, nœuds, lignes ni interface. Associer sa clé de catalogue à sa clé de vue dans le suivi, puis enregistrer la ressource dans le [plateau](../../apps/game-client/src/pages/HallSpatialPreviewPage.vue). Pour un diorama dont l’entrée n’est pas orientée sur +Z, adapter le calcul d’angle à son axe d’entrée. Vérifier la visibilité face à l’entrée, sa disparition en tournant, la reprise et la lisibilité des sélections.
