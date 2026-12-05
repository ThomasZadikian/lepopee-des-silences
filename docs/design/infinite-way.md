# Infinite Way 0.1

Lancer `.\scripts\dev\start-dev.ps1`, se connecter, choisir un personnage puis **Nouvelle traversée** depuis le seuil.

- Le Hall ouvre la traversée. Dans chaque pièce, seules les branches reliées au nœud atteint peuvent être choisies. Les chemins convergent vers les portes proposées par le Catalogue. Le moteur valide les liaisons et sauvegarde le nœud courant et l’état des événements.
- Les rencontres du Catalogue, dont le Majordome du Hall, gardent leurs dialogues et leurs conséquences. Objets, récompenses, marchands, lois, malédictions et combats utilisent les services existants.
- La position d’un nœud à l’écran n’influe pas sur le combat. L’ancien Atelier de cartes n’est plus disponible ; l’Île des développeurs utilise le parcours actuel.
- **Animations** règle les effets du graphe. Le graphe reste utilisable sans WebGL.
- Les anciennes parties sur grille ne sont pas reprises. La migration clôt celles encore ouvertes et retire les données propres à la grille, sans réinitialiser les profils. La structure d’une pièce est fixée au lancement de la traversée. Pour tester le Hall à six rangées, démarre une nouvelle traversée.

## Combats d’une traversée

Un nœud **Combat** ouvre le combat de profil au tour par tour. L’ordre d’initiative, les actions, les cibles autorisées et les résultats sont calculés par le Game Engine. Les rencontres ordinaires tirent de un à trois ennemis en privilégiant le bestiaire de la pièce ; les boss conservent leurs rencontres dédiées.

Les trois rangs (**Avant**, **Milieu**, **Arrière**) influent sur la portée physique. Changer de rang utilise l’action du tour. Les cibles hors de portée sont grisées ; l’aperçu indique les dégâts ou soins estimés et l’affinité. Les ennemis montrent leur choix avant le lancement, puis chaque impact s’affiche avant l’action suivante. Les figures et le décor sont générés en Three.js avec cel shading ; le repli SVG reste jouable. À l’ouverture de la rencontre, les unités glissent brièvement vers leur rang. Le journal de combat affiche la description du sort au survol ou au focus clavier. Le réglage **Animations** conserve les informations du combat même lorsqu’il est désactivé.

Après une victoire, prends la récompense pour reprendre le chemin. Une fuite réussie ramène à la traversée sans récompense de combat ; une défaite met fin à la traversée. Recharger une rencontre en cours reprend son état côté serveur.

## Un même Hall en exploration et au combat

Le Hall garde le même décor procédural : tapis, piliers, salon et portes. En combat, la caméra observe le tapis de côté. Le premier plan qui cacherait les combattants est masqué sans déplacer le décor. Les rangs occupent la partie libre du tapis : les nœuds de la traversée ne sont pas des positions de combat.

Au premier essai, utilise **Éteindre les bougies** en exploration, entre dans un combat du Hall, puis rallume-les pendant le combat. Après la rencontre et au rechargement, les bougies restent dans le dernier état choisi. Cet état appartient à l’instance de la pièce : une nouvelle traversée commence éclairée. L’interaction change l’ambiance, sans modifier les règles ni consommer une action. Le repli sans WebGL conserve le tapis et l’état de l’éclairage. Les autres pièces ne sont pas modifiées.

## Exploration du Hall

Le Hall s’étend sur six rangées : cinq décisions, puis les portes du Catalogue. Six événements sont proposés dès l’entrée. Les branches continuent à se rejoindre et au moins un chemin sans combat permet de traverser le Hall.

Survole un nœud disponible, ou amène le focus clavier dessus : le trajet depuis ta position s’illumine, ainsi que les chemins vers les prochaines possibilités. L’aperçu ne sélectionne aucun événement. Clique ou appuie sur Entrée pour t’engager. Les losanges discrets indiquent les nœuds plus lointains : ils ne sont pas directement accessibles. La carte ne promet pas un objet, un adversaire ou un résultat précis avant la rencontre.

La projection du Hall reprend l’ambiance et les figures procédurales du combat lorsqu’une figure existe. Les indications et contrôles restent disponibles sans WebGL et sans animations. Les autres pièces conservent leur présentation de graphe plus simple.

Les rangées de la projection se resserrent vers un point de fuite commun avec l’architecture du Hall. Les figurines lointaines diminuent de taille, mais les boutons et leurs libellés restent lisibles. Le tapis, les quatre piliers, l’escalier et la table du Majordome évoquent le Hall du roman sans ajouter de rencontre. Le repli sans WebGL conserve les mêmes positions et les mêmes choix.

Les nœuds de sortie sont ancrés aux vrais seuils de la projection. Cliquer sur un nœud fait avancer la caméra vers le point de fuite, puis valide le choix. Le cadrage reste à la profondeur du nœud atteint après l’événement ou le rechargement. Les scènes des nœuds bougent légèrement et des lucioles chaudes traversent la pièce. Couper les animations rend le choix immédiat, stabilise les flammes et retire les lucioles.
