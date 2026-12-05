# Infinite Way

Lancer `.\scripts\dev\start-dev.ps1`, se connecter, choisir un personnage puis **Nouvelle traversée** depuis le seuil.

- Le Hall ouvre la traversée. Dans chaque pièce, seules les branches reliées au nœud atteint peuvent être choisies. Les chemins convergent vers les portes proposées par le Catalogue. Le moteur valide les liaisons et sauvegarde le nœud courant et l’état des événements.
- Les rencontres du Catalogue, dont le Majordome du Hall, gardent leurs dialogues et leurs conséquences. Objets, récompenses, marchands, lois, malédictions et combats utilisent les services existants.
- La position d’un nœud à l’écran n’influe pas sur l’arène. L’Atelier conserve son essai de terrain séparé, sans progression permanente.
- **Animations** règle les effets du graphe. Le graphe reste utilisable sans WebGL.
- Les anciennes parties d’exploration sur grille ne sont pas reprises. Démarrer avec des bases de développement propres pour ne pas conserver ces parties. Le lanceur ne réinitialise pas les données et le schéma historique n’est pas écrasé.

## Combats d’une traversée

Un nœud **Combat** ouvre le combat de profil au tour par tour. L’ordre d’initiative, les actions, les cibles autorisées et les résultats sont calculés par le Game Engine. Les rencontres ordinaires tirent de un à trois ennemis en privilégiant le bestiaire de la pièce ; les boss conservent leurs rencontres dédiées.

Les trois rangs (**Avant**, **Milieu**, **Arrière**) influent sur la portée physique. Changer de rang utilise l’action du tour. Les cibles hors de portée sont grisées ; l’aperçu indique les dégâts ou soins estimés et l’affinité. Les ennemis montrent leur choix avant le lancement, puis chaque impact s’affiche avant l’action suivante. Les figures et le décor sont générés en Three.js avec cel shading ; le repli SVG reste jouable. Le réglage **Animations** conserve les informations du combat même lorsqu’il est désactivé.

Après une victoire, prends la récompense pour reprendre le chemin. Une fuite réussie ramène à la traversée sans récompense de combat ; une défaite met fin à la traversée. Recharger une rencontre en cours reprend son état côté serveur. Les anciens combats sur grille déjà engagés peuvent encore être terminés avec leur interface d’origine.

## Exploration du Hall

Le Hall propose six événements dès l’entrée. Chaque choix ouvre deux suites différentes, puis les chemins convergent avant les portes du Catalogue. Une traversée garde trois événements avant sa sortie ; les nouvelles connexions ne rallongent pas le parcours.

Survole un nœud disponible, ou amène le focus clavier dessus : le trajet depuis ta position s’illumine, ainsi que les chemins vers les prochaines possibilités. L’aperçu ne sélectionne aucun événement. Clique ou appuie sur Entrée pour t’engager. Les losanges discrets indiquent les nœuds plus lointains : ils ne sont pas directement accessibles. La carte ne promet pas un objet, un adversaire ou un résultat précis avant la rencontre.

La projection du Hall reprend l’ambiance et les figures procédurales du combat lorsqu’une figure existe. Les indications et contrôles restent disponibles sans WebGL et sans animations. Les autres pièces conservent leur carte actuelle.

Les rangées de la projection se resserrent vers un point de fuite commun avec l’architecture du Hall. Les figurines lointaines diminuent de taille, mais les boutons et leurs libellés restent lisibles. Le tapis, les quatre piliers, l’escalier et la table du Majordome évoquent le Hall du roman sans ajouter de rencontre. Le repli sans WebGL conserve les mêmes positions et les mêmes choix.

Les nœuds de sortie sont ancrés aux vrais seuils de la projection. Cliquer sur un nœud fait avancer la caméra vers le point de fuite, puis valide le choix. Le cadrage reste à la profondeur du nœud atteint après l’événement ou le rechargement. Couper les animations rend le choix immédiat et stabilise les flammes et leurs halos.
