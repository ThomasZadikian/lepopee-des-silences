# SFD 125 · Him’Lit au seuil du Hall

La première tentative de franchir la porte principale du Hall en traversée normale conduit à une rencontre contre Him’Lit affaibli. Une porte secondaire ne lance ni ne consomme ce duel : un détour qui ramène à l’entrée du Hall laisse Him’Lit en place. Le gardien est visible devant la porte, séparé du nœud. Cette rencontre n’est ni le combat facultatif du Majordome, ni le combat final contre Him’Lit. Elle ne s’ajoute pas au tirage des adversaires ordinaires. La scène ne se répète pas à chaque boucle du Hall.

## Ouverture

Dans le diorama, Élise utilise la planche directionnelle `map-elise-canon.webp` et garde son portrait dans L’Écho. La Révérence emploie des poses de cinématique dédiées.

1. Devant les quatre héros, Him’Lit se penche pour murmurer à l’oreille d’Élise.
2. À 4,5 s, L’Écho suspend la scène pour Him’Lit et Élise, puis passe en contrechamp sur le Porteur et Mina.
3. Élise se retourne, gravit les marches et franchit la porte. Him’Lit salue brièvement, la main sur le cœur.
4. À 13,5 s, L’Écho suspend la scène pour Him’Lit, puis montre le groupe pour le Porteur, Mané et Thomas.
5. La lumière quitte la lanterne et la déchirure se ferme sur le noir. Le duel prend alors le relais.

Le MP4 muet dure 17,13 s en 1080p à 60 images/s hors temps de lecture. Les deux repères de `hallHimlitDialogue` dans `cinematicDialogue.ts` précèdent chacun une marge de 0,5 s pour les événements du lecteur. Chaque échange attend la validation du joueur sans limite de temps. Les huit répliques sont provisoirement **PLACEHOLDER** : elles sont jouées par L’Écho et ne sont ni gravées ni enregistrées dans la vidéo. Son contenu visuel peut être remplacé sans changer les textes, en mettant à jour les deux points de pause. Si la vidéo est indisponible ou les animations désactivées, les dialogues restent consultables ; le joueur peut passer la scène. Un rechargement sur un affrontement déjà lancé ne rejoue pas son introduction.

## Duel à la porte principale

- **Him’Lit : Légendaire d’origine, Mélancolie, niveau 21.** Ce n’est pas sa version de fin de jeu. Aucun talent actif ni répertoire ordinaire n’est attribué à cette rencontre. Les valeurs techniques du moteur ne sont pas un équilibrage pour le boss final.
- Les héros jouent chacun avant Him’Lit, quelle que soit sa Vitesse ou la règle de tri de l’initiative. Il ne contre-attaque pas. La portée du personnage n’empêche pas de le viser pendant ce duel.
- Analyse reste une action réelle : son effet mécanique et ses dégâts sont résolus normalement. Him’Lit dit « Je suis au delà de votre compréhension ». La fiche accessible après le scan ne montre que **???** pour ses caractéristiques, ressources, techniques et affinités.

### Réécriture infinie

1. Him’Lit s’élève, ouvre un livre au centre de la salle et lui envoie ses paroles sous forme de glyphes.
2. Chaque distorsion déplace les héros encore au-dessus du seuil vers un autre rang choisi par le moteur. Ils perdent environ 10 % de leurs PV max par déplacement (arrondi à l’entier, sans franchir le seuil), jusqu’à 10 %. Un héros déjà sous ce seuil ne récupère pas de PV.
3. Him’Lit passe au milieu du groupe. L’Écho affiche sa réplique **PLACEHOLDER**. La lecture des événements s’interrompt à ce point jusqu’à **Continuer**, y compris en mouvement réduit.
4. L’onde laisse chaque héros à **1 PV**. Les déplacements et dégâts viennent du serveur ; leur durée de lecture n’altère pas l’issue.

### Après le duel

Le duel se conclut par une **défaite scénarisée**, sans Game Over ni butin. Après l’onde, la scène de conclusion part automatiquement. Si l’on recharge avant de l’avoir validée, elle est proposée de nouveau sans replay du combat.

1. Un lien violet relie la main de Him’Lit au livre durant les deux premières secondes. D’un revers de la main, il fait disparaître le livre. L’Écho suspend la scène après ce geste (**2,8 s**).
2. Him’Lit se retourne et marche vers la porte. Un œil, aux contours jaune sombre et à l’iris violet, apparaît dans l’ouverture. La porte claque.
3. En travelling, la caméra revient sur le groupe épuisé. L’Écho suspend la scène à nouveau (**9,0 s**). Les quatre héros se relèvent ensuite et avancent vers la porte.
4. À la fin de la scène ou si le joueur la passe explicitement, le client confirme le passage avec l’identifiant du duel terminé. Le serveur clôt le combat et fait avancer d’une seule salle, sans inscrire de victoire ni attribuer de butin. Après les **1 PV** du duel, le premier passage du Hall vers le Palier rend à chaque héros tous ses PV, sans rendre de mana. Une nouvelle confirmation du même duel ne fait pas avancer ni soigner une seconde fois. En cas d’erreur réseau, le bouton **Réessayer le passage** ne rejoue pas le film.
5. Le film habituel d’ouverture de la porte suit immédiatement, sans réplique supplémentaire. L’exploration et la présentation des lois/de la météo n’apparaissent qu’à la fin du passage.

Les deux échanges contiennent des **PLACEHOLDER** joués par L’Écho, jamais gravés dans le fichier vidéo. Ils restent consultables en mouvement réduit ou si le média ne se charge pas. Le scénario du Him’Lit de fin de jeu n’est pas modifié.
