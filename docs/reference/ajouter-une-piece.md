# Ajouter une pièce ou un événement

Ce guide est une méthode de contribution, pas une promesse de contenu. Pour les règles jouables, ouvrir d’abord la [SFD exploration](../sfd/020-exploration-et-evenements.md).

## Définir la pièce avant de dessiner

Dans une fiche courte, identifier :

- la clé de pièce du Catalogue, son thème, les profondeurs admissibles et ses accès ; les noms affichés ne remplacent pas les clés ;
- la place de la pièce dans la traversée et le choix qu’elle apporte ; préciser ce qui est un **événement**, une **ambiance** ou **un état de la pièce** ;
- les habitants et le bestiaire qui lui appartiennent, et ce que le joueur peut réellement en savoir avant d’y entrer ;
- les repères visuels fixes, la zone libre de combat, les positions de sortie et ce qui doit rester visible sans WebGL ;
- un parcours normal, un parcours qui évite l’événement facultatif et le comportement si la progression s’arrête puis reprend.

Le peuplement de l’ancien Palais a été retiré. Commence par le [statut du Catalogue et les conditions de réouverture](reconstruction-catalogue.md). La liste des liens de Catalogue n’est pas forcément la liste de toutes les portes affichées dans une instance : le générateur et les contraintes de profondeur sélectionnent les destinations. Ne donne pas un statut « jouable » à une pièce dont la définition ne suffit pas à garantir l’accès.

## Raccorder le chemin réel

1. Pour changer le graphe, partir de [DeterministicRunGenerator](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/DeterministicRunGenerator.cs) et [InfiniteWayRoomGraph](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/InfiniteWay/InfiniteWayRoomGraph.cs). Conserver le tirage reproductible de la topologie, l’utilisation de la graine et le filtrage des destinations. Vérifier la connexion de tous les nœuds, la sortie, le regroupement des branches et la route qui évite un combat imposé par erreur.
2. Pour ajouter un contenu, commencer par le type d’événement déjà adapté. Le [cas d’usage de résolution](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ResolveCurrentEvent/ResolveCurrentEventCommandHandler.cs) connecte le résolveur, l’offre ou le dialogue au moteur. Une entrée en base ou du texte dans le Catalogue ne garantit pas qu’un nœud la déclenchera. Prouver la chaîne **définition → éligibilité → nœud sélectionnable → résolution → état sauvé → retour au graphe**.
3. Ne fais arbitrer aucun choix au rendu. Le client peut montrer l’aperçu ou la zone touchée ; le moteur décide et persiste l’effet. Si une conséquence doit être commune à deux modes, la propriété appartient à l’instance de salle. Les appliques fournissent un exemple : [commande](../../services/game-engine/src/Leds.GameEngine.Application/Runs/HallSconces/SetHallSconcesCommand.cs), [mappage de l’état côté client](../../apps/game-client/src/features/runs/stores/runStore.ts).
4. Une rencontre ne se raccorde pas en ajoutant seulement un modèle. Utiliser les liaisons Catalogue et la [référence de génération d’unités](generation-unites.md). Contrôler qu’un groupe peut effectivement apparaître sur plusieurs graines, et ne pas tirer un résident d’une autre pièce à cause d’un repli non vérifié.

## Concevoir avec Palais vivant V2

La V2 est raccordée aux **nouvelles traversées normales du Hall et du Palier**. Pour une nouvelle pièce, ne suppose pas qu’ajouter un profil visuel ou une entrée au Catalogue suffit à l’activer : le moteur filtre les clés de salle, et le diorama utilise aujourd’hui deux implantations distinctes. Les autres salles n’héritent pas automatiquement de l’habillage, des offres ou des mémoires.

1. **Rendre la pièce traversable à l’état Ordinaire.** Définir son gabarit, ses voies et décisions utiles, ses nœuds et sorties admissibles, son entrée, sa rencontre de fin si prévue et une sortie viable. Réserver les emprises des portes, nœuds, trésors, feux et interactions. Contrôler plusieurs graines et la reprise avant d’ajouter des variantes.
2. **Écrire une fiche de variation par état pris en charge.** Elle indique la lumière, les accessoires et sons réutilisés, les créations propres à la salle, les habitants et leurs actions, les rencontres facultatives et les changements perceptibles à plusieurs intensités. Suivre la [charte du Gothique des Veilles](gothique-des-veilles.md) et l’[inventaire des usages](palais-vivant-inventaire.csv). La pièce doit rester lisible si des gestes ou des rondes sont désactivés.
3. **Séparer la vie visible des conséquences jouables.** Les trajets et gestes d’ambiance du client n’inventent ni choix, ni objets, ni changement de graphe. Réserver et tester les zones de circulation ; si une ronde empiète sur le parcours, ne pas l’afficher. Un événement qui bloque réellement une voie doit être décidé, validé et sauvegardé par le moteur avec un chemin de repli vérifié : l’habillage V2 ne fait pas ce travail.
4. **Raccorder explicitement les choix au moteur.** Les définitions d’ambiance V2 proviennent de `Palace.v2.json`, livré avec le Catalogue et embarqué à la compilation du moteur. Pour une nouvelle salle, étendre et tester `PalaceLife` ainsi que le profil de présentation avant de déclarer les états jouables. Le moteur projette les offres dans `RunDto.ambience`, traite une décision une seule fois et garde les traces de la traversée. Les souvenirs de compte sont consommés par Player via l’événement sortant. Garder les anciennes définitions nécessaires aux traversées ouvertes si le contrat ou les clés évoluent.
5. **Valider le chemin réel et les limites.** Tester le parcours Ordinaire et les états effectivement raccordés en exploration et au combat, les trajets facultatifs, la reprise et la non-duplication des choix et souvenirs. Vérifier WebGL, le repli textuel et les mouvements réduits, puis compléter les fixtures par au moins un passage aux services réels avec PostgreSQL. Séparer ces contrôles des mesures sur GPU physique et des essais d’équilibrage sans statistiques renforcées.

Le [contrat et la recette de Palais vivant V2](../sfd/020-exploration-et-evenements.md#palais-vivant-v2--branche-de-travail) complètent ce guide. Quand seuls les dessins ou la définition existent, les présenter comme du contenu préparatoire, pas comme une variation raccordée.

## Raccorder le décor et valider

Pour une pièce de campagne, prévois au maximum un nœud Repos dans le graphe. Une halte de sortie, comme celle du Hall, reste hors graphe et ne consomme pas cet emplacement.

Déclare le décor, la caméra, les ancres et le fond de combat dans le [registre des profils visuels](../../apps/game-client/src/features/infinite-way/roomVisualProfile.ts). Le Hall et le Palier partagent la projection [du diorama](../../apps/game-client/src/features/infinite-way/hallDioramaBoard.ts), sans partager leurs coordonnées, leurs chemins ni leur mise en scène. Pour une nouvelle salle, ne duplique pas arbitrairement l’intérieur du Hall. Vérifie les pieds des combattants, les volumes cachés au premier plan et les points de passage. La route, les indications et les boutons restent utilisables au clavier, en repli visuel et quand les animations sont désactivées.

Contrôles minimaux avant publication :

- tests du graphe sur plusieurs graines et variantes de sorties, dont une pièce sans destination exploitable si le code autorise ce cas ;
- test de résolution et de retour au graphe, avec titre ou choix utiles et vérification de l’état après rechargement si l’événement le modifie ;
- contrôle navigateur des seuils, du survol/focus, de la caméra avant et après le choix, puis du combat dans le même espace quand applicable ;
- mise à jour de la SFD concernée. Si seule la définition est ajoutée, la mentionner comme telle, pas comme un nouvel événement jouable.

Voir [Règles de design](regles-de-design.md) et [Vérification et livraison](verification-et-livraison.md).
