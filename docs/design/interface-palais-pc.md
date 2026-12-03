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
