# Règles de design du jeu

Ce guide complète les SFD du jeu **Le tome des silences - Infinite way**. Il distingue le langage à préserver des extensions encore à concevoir. Rien ici ne transforme une proposition en fonctionnalité existante.

La [charte du Gothique des Veilles](gothique-des-veilles.md) encadre les artworks et le rendu en jeu. Les références techniques par support restent applicables.

## Boucle de jeu

Le jeu doit permettre de lancer une traversée courte, décider vite, puis vouloir revenir pour essayer un autre chemin. Une branche n’est pas le « bon » chemin caché parmi des erreurs : elle donne une situation, un risque ou une opportunité différente. Les chemins divergent puis convergent. Le joueur doit pouvoir lire la nature de son prochain choix et ses suites immédiates sans qu’on lui révèle tous les résultats du tirage.

- La carte est un graphe de nœuds, non un sol découpé en cases de déplacement. Clic et clavier sélectionnent une décision ; survol et focus servent à l’anticiper, sans engager la run.
- Le Hall et les autres nouvelles pièces de campagne demandent au moins huit décisions successives avant la sortie. Le circuit propose un Repos aléatoire entre les deuxième et quatrième choix, en alternative à un combat. La carriole d’entrée et le feu de sortie sont des interactions facultatives hors graphe. Place le feu près de la porte, dans une couche lisible qui ne masque ni le seuil ni son bouton. Le graphe se lit dans le Hall : médaillons au ras des dalles, figurines des rencontres accessibles et deux suites éclairées au survol ou au focus. Le décor passe devant ces éléments s’il les cache ; les noms restent sous la scène, pas au-dessus des piliers.
- Le Comptoir d’une pièce de campagne se visite uniquement à son entrée, depuis une carriole hors graphe. Il n’avance pas la traversée et ne prend la place d’aucun choix. Ne place ni nœud de commerce ni Comptoir de sortie.
- Fais une distinction entre un **événement à choisir**, une **conséquence qui persiste** et un **détail qui fait vivre la pièce**. Si un détail d’ambiance n’a pas de véritable choix, ne lui ajoute pas de nœud ni une étape obligatoire.
- Quand une idée ancienne suppose de marcher librement jusqu’à un objet ou de sortir d’une zone d’écoute, transpose sa fonction au graphe au lieu de recréer la navigation de la grille.

Source : [graphe Infinite Way](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/InfiniteWay/InfiniteWayRoomGraph.cs), [plateau](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.vue), [SFD exploration](../sfd/020-exploration-et-evenements.md).

## Une pièce, deux regards

La géométrie d’une pièce nommée est un repère. Ne permute pas ses meubles ni ses portes pour faire entrer un HUD. Le Hall reste accueillant et légèrement étrange : piliers clairs, tapis bordeaux, marches centrales, niches latérales, laiton et bougies chaudes. Garder la silhouette et le point de fuite prime sur l’ajout de décoration. Les sorties de nœud doivent tomber sur des seuils visibles. L’avancée est continue, garde la profondeur confirmée et ne repart pas en arrière après un choix réussi.

La [vidéo de passage en anime 2D](../../apps/game-client/src/assets/cinematics/room-passage.mp4) est la référence visuelle des **scènettes** : poses dessinées, silhouettes fidèles aux portraits, découpage lisible et mouvements de caméra discrets. Elle est rendue à 60 images/s sans uniformiser la cadence des poses. Le passage est une exception approuvée aux décors générés : une seule vidéo réutilisable, sans détail qui identifie la pièce quittée ou la destination. Elle ne remplace ni les modèles animés ni les décors en jeu. L’ouverture approuvée [L’Ouverture du Palais](../../apps/game-client/src/assets/cinematics/palace-opening.mp4) est un second cas, propre au lancement d’une traversée normale : arrivée, quatre regards, poussée collective et franchissement du seuil. Ne pas la réutiliser à chaque changement de salle.

Dans le Hall, les deux modes utilisent la même définition procédurale de la **Galerie des Veilles** : pierre ivoire, boiseries, tapis bordeaux, laiton vieilli et lumière de bougie. Le combat tourne la scène sans changer son échelle et rend le plafond et le côté proche invisibles pour dégager la caméra. Le plateau de table (environ 0,82 unité) et l’assise (environ 0,53) sont des repères communs ; le mobilier et les marches sont hors de l’aire de combat. Les combattants se placent au niveau des dalles, pas sur les accessoires. Garde un axe au sol libre pour les poses et les animations. Masque au rendu ce qui obstrue la vue si nécessaire, plutôt que de déplacer l’architecture. Si une interaction a des effets dans les deux modes, stocke-la sur l’instance de pièce côté moteur, pas seulement sur une mesh. Les bougies en sont le cas existant : l’état est partagé, mais n’a pas d’effet tactique. La réutilisation de la fabrique n’implique ni un renderer persistant, ni un gain de mémoire GPU déjà mesuré.

Pour une autre pièce, relève dans le Catalogue ses sorties, sa population, ses textes et deux ou trois repères visuels. Décline la même grammaire de lisibilité, sans plaquer le Hall ou inventer du canon. L’Île des développeurs est la seconde référence commune : une terrasse hors canon, en pierre claire et ouverte sur la mer. Elle reprend la profondeur du Hall sans en copier le mobilier. Les seuils lisibles et l’aire de combat dégagée priment également sur le décor.

Le [Hall suspendu](hall-suspendu.md) est la référence d’exploration du Hall. Les ressources de décor remises et validées pour cette pièce demeurent une exception ciblée, pas une autorisation d’import générique pour les autres pièces.

Source : [architecture du Hall](../../apps/game-client/src/features/infinite-way/hallInterior.ts), [scène de combat du Hall](../../apps/game-client/src/features/side-battle/HallCombatBackdrop.vue), [contrôle des bougies](../../apps/game-client/src/features/infinite-way/HallSconcesControl.vue).

### Dimensions et itinéraires d’une pièce

- Prendre **24 × 20** comme point de départ pour le diorama. **18 × 16** pour une pièce intime et **32 × 26** pour une pièce monumentale sont des repères de conception, pas des dimensions imposées par le moteur. Le décor validé du Hall et celui du Palier conservent leur gabarit actuel.
- Décrire séparément le nombre de **voies**, les **étapes jouées par voie** et les **choix réellement accessibles** à chaque instant. Une voie peut partager des étapes avec une autre. Huit voies ne signifient donc ni huit boutons ouverts ensemble ni huit exemplaires du même trajet.
- Donner à chaque voie une raison d’être : destination, repos avant ou après le risque, rencontre ou événement distinct. Les portes, le commerce hors graphe et les ramassages ne rallongent pas le parcours. La longueur n’est pas une contrainte commune à toutes les pièces.
- Vérifier le cadrage d’entrée et les zones cliquables avant de densifier. Les accessoires peuvent varier en profondeur et en orientation, mais aucun ne doit masquer durablement un choix ou barrer un parcours.

## Unités et combat

- Une silhouette se reconnaît de profil même en petit : forme extérieure, volume dominant, détail signature, contraste avant couleur. Fais différer le Veilleur, le Porteur de Plateau et la Sentinelle par leur posture et leurs formes, pas seulement leur palette.
- Le Hall et le Palier en WebGL utilisent les planches pixel art animées pour les héros et ennemis couverts. Pour le reste, chaque combattant conserve un WebP transparent dédié dans la direction peinte du Palier, y compris en entraînement et dans les prochaines salles. Les proportions, l’orientation, l’ancrage et les poses du registre s’appliquent en Three.js et en SVG. Un portrait, un atlas de déplacement ou un modèle de secours ne vaut pas une illustration de combat. Le Tome Ouvert garde ses pièces animées ; les atlas d’exploration et les cinématiques conservent leurs usages. Voir le [guide des unités](generation-unites.md) et la [référence du combat illustré](combat-illustre.md).
- Les rangs Avant, Milieu et Arrière doivent se lire sans déduire une règle d’une simple taille ou d’un changement de perspective. Tous les combattants doivent rester visibles dans la formation maximale. Les menus apparaissent près de l’unité active, sans couvrir les cibles ou le journal.
- Communique la **portée** séparément d’une **loi**, d’un **coût** ou d’une **immunité**. Le serveur fixe cibles et prévisions ; ne les déduis pas de la position des modèles. Une attaque ou un soin donne un retour à son moment d’exécution, pas à la fin de tous les tours ennemis.
- Le mouvement est un renfort visuel : petites attentes, pas d’approche, impacts et déploiement. Garder le texte, la sélection et les prévisions utilisables quand les animations sont coupées. Le journal reste accessible au verdict.

Source : [SFD combat](../sfd/030-combat.md), [menu et scène de profil](../../apps/game-client/src/features/side-battle/HallSideBattle.vue), [journal de combat](../../apps/game-client/src/features/side-battle/BattleJournal.vue).

## Interface du Carnet

La traversée normale utilise **Nocturne** : surfaces sombres, traits de laiton, titres serif, portraits et peu de bordures. La carte montre les héros, les destinations autorisées, et le bandeau **Traversée · Équipe · Talents · Besace · Lois · Journal**. La pause garde ses commandes réelles, dans un bouton séparé. **Session** reste indépendant ; **DevTools** reste réservé aux comptes et aux contextes habilités. Les écrans hors traversée et le combat ne sont pas basculés par cette refonte.

- Conserve le seuil et **Reprendre** comme accès rapide. Ouvre une rubrique en un clic et garde une seule surface active quand on change de chapitre. Présente chaque rubrique de traversée en plein écran, avec la barre d’exploration flottante en bas (y compris dans l’Atlas des héros) et un voile d’entrée de 220 ms non bloquant. La barre ne réduit pas la largeur de la page et ne masque pas ses dernières actions. Il disparaît si les animations sont coupées ou si le navigateur demande de réduire les mouvements.
- Un détail d’objet ou un comparatif doit montrer l’objet actuel, le candidat, les variations et l’action sur le même écran. Les dégâts et chiffres des maquettes sont illustratifs, pas une source de statistiques.
- La mise en page de combat est une déclinaison compacte, pas un grand menu modal recouvrant la scène. Les cibles indisponibles restent identifiables, avec libellé et mise en forme.
- Garde les boutons nommés, le focus visible et le retour clavier. Ne mise ni sur la couleur seule, ni sur un fond WebGL, ni sur un survol sans équivalent clavier. Les actions irréversibles restent confirmées.
- Ne fabrique pas un accès fictif pour correspondre à un écran de maquette. L’animation est un réglage existant ; d’autres réglages indépendants ne sont pas déclarés livrés.

Source : [styles du Carnet](../../apps/game-client/src/shared/styles/carnet.css), [écran de menu partagé](../../apps/game-client/src/shared/components/PalaceMenuScreen.vue), [RunPage](../../apps/game-client/src/pages/RunPage.vue), [SFD interface](../sfd/050-interface.md).

### L’Atlas des Veilles

L’Atlas des héros reprend le ciel sombre et le laiton de Nocturne : le réseau reste central, le talent consulté et son éventuel remplacement se lisent à côté. Une sélection provisoire n’est pas une configuration appliquée. Les indicateurs et brouillons distinguent les héros et les modes, mais la configuration est validée ensemble par le moteur pour préserver les prérequis. L’écran de combat et l’Atlas ennemi ne changent pas.

Dans l’Atlas plein écran accessible via **Talents** ou **Équipe → Talents**, l’inné ouvre une carte astrale de **cinq voies de dix rangs**. Le trait doré relie les talents sélectionnés, quelle que soit leur famille. Les pointillés orange entre deux astres identifient un vrai prérequis du talent consulté ; la couleur d’une voie ne fixe aucun verrou. Les talents non équipés sont légèrement grisés, restent inspectables et gardent un nom lisible. Les ronds libres ne sont ni des talents ni des points de progression. Le final reste distinct et accessible après les rangs classiques réellement définis. L’Héroïque s’ouvre sur une carte séparée. Les libellés, le zoom et la sélection sont utilisables au clavier ; la carte est dessinée en SVG, sans WebGL. Un fond commun aux héros et aux ennemis anime quelques étoiles et une nébuleuse en CSS, sans détourner l’attention des astres interactifs ; il respecte le réglage d’animations et le mouvement réduit. Sur la fiche ennemie, les anneaux en lecture seule montrent toujours les seuls talents que le combattant possède.

## Vérifier avant de décliner

1. Éprouve un parcours court dans la vraie route du jeu. Compare la situation avant/après, sans te limiter à une capture recadrée.
2. Vérifie le changement de foyer clavier, l’absence d’action en arrière-plan d’une modale, les libellés, les textes longs, les erreurs, les écrans vides et les confirmations.
3. Pour une figure, vérifie la formation maximale, les silhouettes en mouvement et les retours des actions. Pour une pièce, vérifie les passages, les positions partagées, le rendu sans WebGL et la préférence d’animations réduites.
4. Mesure un besoin de cache, de vitesse ou de mémoire avant de promettre le gain. Préfère la réutilisation de ressources et leur libération à un cache permanent sans borne.
5. Le périmètre est PC et navigateur ; ne transforme pas un changement de menu en chantier mobile ou en rééquilibrage. Renvoie à [la vérification et livraison](verification-et-livraison.md) pour les commandes, les branches et les preuves.

### Lecture du combat de profil

Les actions, la liste des techniques et le choix d'une cible ou d'un rang occupent le même dock, sans empilement. Le retour restitue le focus à l'action précédente. L'annonce de tour dure au plus deux secondes et affiche le portrait plein pied seul, sans le HUD ; elle peut être passée. L'interface de combat utilise des fonds sombres, avec les couleurs de registre et de rareté conservées comme repères. Les rangs structurent les positions, sans quadrillage ni étiquette sur le terrain. Les cibles valides et les effets au sol restent explicites. Les figurines K.O. libèrent la scène ; le portrait du groupe reste disponible pour la réanimation.
