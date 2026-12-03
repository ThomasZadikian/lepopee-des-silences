# Interface PC du Palais

L’interface est intégrée aux composants du jeu. La maquette HTML n’est pas embarquée : salles, PNJ, effets, objets et journal viennent des données réelles. Le rendu procédural Three.js/WebGL 2, le cel shading et le repli Canvas ne sont pas modifiés.

## Exploration

- Les déplacements conservent le clic sur la carte et les flèches quand la carte est focalisée.
- Un PNJ visible à portée de conversation peut recevoir l’action **Parler** (bouton près de la figure, ou **E** quand la carte est focalisée). La scène ne propose pas d’interaction nouvelle si elle est verrouillée ou qu’une décision de nœud occupe déjà la place.
- **Carnet** et **J** ouvrent le Carnet du Pèlerin si la partie a débloqué l’objet permanent correspondant. L’atelier de cartes ne reçoit pas ce bouton.

## Table tactique

- L’initiative est horizontale. Les portraits restent des boutons qui ouvrent les fiches ; le journal du combat s’ouvre au-dessus du terrain, sans redimensionner la caméra.
- Choisir une compétence par son bouton ou son chiffre, puis choisir une case au clic ou avec les flèches et **Entrée**. La zone, l’affinité et les estimations disponibles sont présentées avant envoi.
- **Confirmer**, ou **Entrée** de nouveau sur la case choisie, valide l’action ; **Annuler** ou **Échap** revient à l’état sans ciblage. Le serveur conserve la décision finale. Le déplacement sans compétence armée, la fin de tour et la confirmation de sacrifice conservent leur logique.

## Carnet du Pèlerin

- À gauche, l’itinéraire réunit les salles qui ont réellement une entrée dans le journal ; ce n’est pas un plan de connexions.
- À droite, **Échos** réunit le journal de la partie, **Objets** reflète la besace et **Notes** affiche les Échos épinglés. Les épingles sont locales à la session du navigateur et isolées par partie.

## Direction Signal

Le centre reste accessible : ordre des tours compact, actions et réponse de ciblage dans un dock court, journal repliable. Le HUD annonce le tour par un libellé et l’état du combattant actif par la forme et la couleur. Le Carnet reprend les mêmes surfaces sobres, sans texture papier. Les boutons natifs et les raccourcis continuent à appeler les mêmes actions.

## Caméra

- Le plateau conserve ses dimensions à l’ouverture du journal et au changement de tour. Le HUD s’efface sans changer la surface de projection.
- Le cadrage automatique essaie de conserver le lanceur, la cible et la zone annoncée. Il ne translate que si nécessaire, avant le télégraphe ou l’animation, sans changer l’échelle. Une zone trop large privilégie les protagonistes ; le joueur peut afficher le plateau entier.
- **V** alterne **Vue d’ensemble** et le cadrage précédent ; **R** revient au cadrage tactique près du combattant actif. Les boutons font la même chose. Le réglage système de mouvement réduit retire le suivi continu et rend les déplacements de caméra instantanés.

## Cache terrain de combat

Le cache retient un seul plan projeté visible et les références de ses sprites résolus, sans créer un autre canevas ni recopier les pixels. Un nouveau plan, un décor différent ou la disponibilité des sprites Three.js invalident les références. La profondeur est fusionnée avec les unités : aux égalités, l’ordre du tri stable précédent est conservé. Unités, lumières, surbrillances et effets restent dessinés à chaque frame.

Dans un microbenchmark Chromium à plan fixe (620 entrées de terrain, 8 unités, 720 frames), les résolutions de références passent de 446 400 à 620. Ce résultat porte sur la préparation du dessin dans un scénario isolé. Il ne mesure pas les FPS du jeu ni les gains sur un PC d’entrée de gamme.
