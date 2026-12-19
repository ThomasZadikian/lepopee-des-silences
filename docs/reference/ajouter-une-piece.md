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

## Raccorder le décor et valider

Pour une pièce de campagne, prévois au maximum un nœud Repos dans le graphe. Une halte de sortie, comme celle du Hall, reste hors graphe et ne consomme pas cet emplacement.

Déclare le décor, la caméra, les ancres et le fond de combat dans le [registre des profils visuels](../../apps/game-client/src/features/infinite-way/roomVisualProfile.ts). Le Hall et le Palier partagent la projection [du diorama](../../apps/game-client/src/features/infinite-way/hallDioramaBoard.ts), sans partager leurs coordonnées, leurs chemins ni leur mise en scène. Pour une nouvelle salle, ne duplique pas arbitrairement l’intérieur du Hall. Vérifie les pieds des combattants, les volumes cachés au premier plan et les points de passage. La route, les indications et les boutons restent utilisables au clavier, en repli visuel et quand les animations sont désactivées.

Contrôles minimaux avant publication :

- tests du graphe sur plusieurs graines et variantes de sorties, dont une pièce sans destination exploitable si le code autorise ce cas ;
- test de résolution et de retour au graphe, avec titre ou choix utiles et vérification de l’état après rechargement si l’événement le modifie ;
- contrôle navigateur des seuils, du survol/focus, de la caméra avant et après le choix, puis du combat dans le même espace quand applicable ;
- mise à jour de la SFD concernée. Si seule la définition est ajoutée, la mentionner comme telle, pas comme un nouvel événement jouable.

Voir [Règles de design](regles-de-design.md) et [Vérification et livraison](verification-et-livraison.md).
