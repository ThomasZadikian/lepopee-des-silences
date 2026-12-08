# SFD-020 · Exploration Infinite Way et Hall

> **État de la branche : traversées suspendues.** Cette SFD décrit les mécanismes conservés par le moteur, pas le contenu jouable du catalogue vide. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** graphe et interactions de la traversée normale. Le Hall est la référence visuelle ; les autres salles n’ont pas nécessairement sa topologie ni sa richesse de décor.

## Choisir un chemin

- Le Game Engine génère et conserve le graphe orienté de la salle : nœuds, parents, événement, risque/profil de récompense et destinations. Le client rend ces liens ; il ne rend pas un nœud disponible sur le seul survol.
- Les voies se séparent puis se rejoignent. Le premier palier du Hall offre six entrées : **Présence, Objet, Souvenir, Repos, Marchand, Combat**. Les cinq paliers jouables contiennent respectivement **6, 5, 3, 4 et 4** nœuds, soit **22 nœuds d’événement** dans le graphe et **cinq événements sur un parcours normal jusqu’aux sorties**. Le sixième palier présente jusqu’à trois sorties selon les destinations retenues.
- Dans le Hall, le survol ou la prise de focus d’un nœud accessible souligne le lien depuis la position courante et ses sorties directes : deux sur les paliers d’événement intermédiaires, puis les portes disponibles. Le clic ou l’activation clavier valide le nœud. Le déplacement avance vers le point de fuite (~620 ms) et ne recule pas après la résolution. L’option Animations coupe le déplacement décoratif, pas la progression logique.
- Les portes débouchent sur des destinations déterminées par le graphe. Les règles du Hall laissent un itinéraire sans combat : ni le Majordome ni un boss ne sont un passage imposé. Un profil de boss peut remplacer le nœud de malédiction du troisième palier.
- Les événements de nœud s’ouvrent au-dessus du plateau assombri ; le plateau reste visible mais les choix du prochain chemin ne doivent pas se superposer à une résolution active. Un combat bascule à l’écran de combat, une sortie change de salle.

## Ce que les événements exécutent

| Événement | Résolution dans le jeu |
| --- | --- |
| Présence | Résolution du PNJ par le contenu associé ; ouverture du dialogue et, le cas échéant, choix puis résultat. Le placement du Majordome à la première entrée est spécifique au Hall. Une silhouette d’aperçu n’est pas systématiquement une garantie d’identité pour les autres rencontres. |
| Objet | Génère une offre à résoudre ; la sélection et la contrainte de place sont traitées par le moteur, pas par l’icône du nœud. |
| Marchand | Ouvre une offre marchande construite par le moteur. |
| Souvenir | Affiche l’écho narratif résolu ; ne pas le confondre avec une quête scénarisée qui en ouvrirait une autre. |
| Repos | Résultat narratif « Respiration du Palais ». Le résolveur et la branche actuelle de résolution n’appliquent pas de récupération de ressources démontrée pour ce nœud, malgré le texte de l’écran. |
| Malédiction / Loi | Choix réel pour les événements prévus par leur résolveur ; distinguer la loi du Palais active ou révélée à l’entrée du Hall d’un embranchement toujours présent dans la topologie. |
| Combat, élite, rare, boss | Ouvre le combat serveur. Les rencontres ordinaires sont formées à partir des profils compatibles dans la salle (voir [SFD-030](030-combat.md)). |
| Sortie | Confirme la transition vers la salle de destination ; aucune récompense n’est déduite d’un portail en tant que tel. |

Ne pas présenter **HF01–HF14**, leurs micro-événements historiques ou les anciens verrous narratifs du Hall comme raccordés à une traversée. Le graphe, les définitions du Catalogue et les résolveurs déterminent ce qui peut réellement arriver.

## Le Hall comme espace partagé

Le décor de référence est généré par code : architecture en perspective, piliers, tapis, table à thé, escaliers, portes, flammes et halos. Les sorties doivent correspondre visuellement aux seuils des portes ; les particules et les animations de nœuds ne portent aucune règle de jeu. Exploration et combat dans le Hall reprennent le même décor logique et son état d’appliques **par instance de salle**, avec cadrage/accentuation propres à chaque mode. Allumer ou éteindre les appliques dans un mode doit se retrouver dans l’autre ; ce contrôle n’est ni une action de combat ni un modificateur de rendement. Cette mutualisation ne démontre ni une scène Three.js unique gardée en mémoire, ni un gain de ressources mesuré.

## Île des développeurs

La terrasse de l’Île est une salle hors canon réservée au parcours d’essai, distincte du Hall. Elle conserve le même langage de perspective, de progression et de chemins, mais se reconnaît à ses arches de pierre claire au-dessus de la mer. Le décor est procédural et repris comme arène lors du combat de profil.

- Nouveau parcours : cinq paliers jouables (6, 5, 3, 4 et 4 possibilités), puis une porte de retour vers la terrasse. Le premier palier propose Combat, Présence, Objet, Repos, Marchand et Souvenir. Les paliers suivants permettent notamment de tester une rencontre d’élite et une rencontre rare ; aucune n’est nécessaire pour sortir.
- Le Catalog lie les mannequins et la Gardienne du Phare à cette salle. Choisir la Présence permet de suivre le dialogue et de revenir sur le parcours. Le combat, les objets et le marchand passent par les résolveurs existants.
- La traversée d’essai est distincte de la traversée du Palais. Un graphe déjà enregistré ne change pas quand le Catalog ou la topologie est mis à jour. Pour voir le nouveau circuit depuis une ancienne sandbox, utiliser **Réinitialiser** sur l’Île après confirmation. Ce bouton ne réinitialise pas la traversée normale. Sauvegarder et quitter la terrasse ramène à l’Île ; le bouton **Reprendre** du Seuil reste dédié à la traversée normale.

## Vérification fonctionnelle

1. Lancer une vraie traversée. Compter les six départs, vérifier au survol/focus que rien ne se valide et qu’une branche lisible se dessine. Vérifier une traversée pacifique, p. ex. Repos → Objet → Souvenir → Repos → Souvenir → sortie, en résolvant chaque événement.
2. Répéter avec animations actives puis coupées, et contrôler le cadrage d’une sortie. Vérifier que le changement d’option ne modifie ni liens ni destination.
3. Changer les appliques en exploration, ouvrir un combat dans le même Hall et comparer l’état ; inverser depuis le combat puis revenir en exploration.
4. Contrôler qu’un dialogue, un objet ou un marchand impose de finir sa résolution avant le prochain choix, sans transformer la carte en une nouvelle page.
5. Créer une traversée d’essai sur l’Île. Vérifier la Présence et les trois niveaux de rencontre, puis un itinéraire sans combat vers le retour, par exemple Repos → Objet → Souvenir → Repos → Souvenir → sortie.

## Sources de vérité

- [Graphe du Hall et des salles](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/InfiniteWay/InfiniteWayRoomGraph.cs), [résolution de nœud](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ResolveCurrentEvent/ResolveCurrentEventCommandHandler.cs), [résolveur Repos](../../services/game-engine/src/Leds.GameEngine.Application/Events/Resolvers/RestNodeEventResolver.cs).
- [Intérieur du Hall](../../apps/game-client/src/features/infinite-way/hallInterior.ts), [perspective](../../apps/game-client/src/features/infinite-way/hallPerspective.ts), [chemins et entrée du nœud](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.vue), [appliques côté serveur](../../services/game-engine/src/Leds.GameEngine.Application/Runs/HallSconces/SetHallSconcesCommand.cs), [adaptation au combat](../../apps/game-client/src/features/side-battle/sharedHallStage.ts).
- [Terrasse de l’Île partagée](../../apps/game-client/src/features/infinite-way/islandInterior.ts), [rendu de l’Île sans WebGL](../../apps/game-client/src/features/infinite-way/IslandScenerySvg.vue).
- [Tests du plateau](../../apps/game-client/src/features/infinite-way/hallBoard.test.ts), [tests des appliques](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Runs/HallSconces/SetHallSconcesTests.cs).

## Lanterne du seuil

Si la Lanterne a été emportée au Portail, le bouton **Lanterne du seuil · 1 charge** arme un mode de ciblage au clavier ou à la souris. Un embranchement accessible s’éclaire sans que le groupe avance. Le résultat identifie ses suites directes et leurs niveaux de risque de combat déjà calculés par le moteur ; pas de difficulté inventée pour les nœuds non classés. Ni le graphe ni les nœuds accessibles ne changent. **Annuler**, ou Échap depuis le plateau, ne dépense aucune charge.

Le moteur n’accepte l’action que pour la traversée appartenant au joueur connecté, en exploration libre, sur un nœud accessible non terminal ayant une suite. La dépense et la branche éclairée sont sauvegardées ; la lecture reste visible dans la même pièce après un rechargement. Il s’agit d’une aide à la lecture de la carte, pas d’une révélation de la composition ennemie. La charge ne se renouvelle pas au changement de pièce. Quitter la salle ne détruit pas une charge inutilisée, ne rembourse pas une charge dépensée et ne retire pas l’aperçu dans la même pièce. Le survol normal garde son aperçu de chemin, y compris sans Lanterne.
