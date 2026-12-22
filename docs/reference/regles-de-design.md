# Règles de design du jeu

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

Ce guide complète les SFD du jeu **Le tome des silences - Infinite way**. Il distingue le langage à préserver des extensions encore à concevoir. Rien ici ne transforme une proposition en fonctionnalité existante.

La [charte du Gothique des Veilles](gothique-des-veilles.md) encadre les artworks et le rendu en jeu. Les références techniques par support restent applicables.

## Boucle de jeu

Le jeu doit permettre de lancer une traversée courte, décider vite, puis vouloir revenir pour essayer un autre chemin. Une branche n’est pas le « bon » chemin caché parmi des erreurs : elle donne une situation, un risque ou une opportunité différente. Les chemins divergent puis convergent. Le joueur doit pouvoir lire la nature de son prochain choix et ses suites immédiates sans qu’on lui révèle tous les résultats du tirage.

- L’exploration libre fait marcher le groupe sur un sol navigable. La géométrie serveur détermine les trajets ; un décor ou un repère visuel ne crée pas de destination. Les anciens graphes à nœuds ne sont plus le modèle des pièces d’exploration.
- Distinguer un **événement à choisir**, une **conséquence qui persiste** et un **détail qui fait vivre la pièce**. Si un détail d’ambiance n’a pas de véritable choix, ne lui ajoute pas d’étape obligatoire.

Source : [SFD exploration](../sfd/020-exploration-et-evenements.md) et [guide de création des pièces](ajouter-une-piece.md).

## Une pièce, deux regards

La référence d’exploration est le [tableau peint des Veilles](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles) : vue oblique fixe, suivi rapproché et vue d’ensemble. Le décor fixe est peint ; les portes, personnages et éléments qui changent sont des couches indépendantes. Le Hall garde pierre claire, tapis bordeaux et lumière chaude ; le Palier garde son marbre sombre et son axe vers le Tome. Un cadre ou un HUD ne doit pas déplacer un seuil ou son point d’approche.

L’exploration et le combat partagent l’identité visuelle du lieu, mais pas leur composition : chaque arène garde son fond et son espace de jeu propres. Les transitions montées, dont [le passage de porte](../../packages/palace-content/art-source/cinematics/room-passage.mp4) et [L’Ouverture du Palais, conservée dans l’historique](https://github.com/ThomasZadikian/lepopee-des-silences/blob/0014fb9566075d6034e4b19cbb01e99317d62489/apps/game-client/src/assets/cinematics/palace-opening.mp4), sont distinctes de la carte. Ne pas déduire une règle ou un état persistant d’un plan de cinématique.

### Dimensions et itinéraires d’une pièce

- Dimensionner le sol d’après le caractère de la salle et le trajet voulu : vaste Hall, Palier plus resserré, chambre intime. Le format commun de présentation ne fixe ni le gabarit ni le nombre d’interactions.
- Donner à chaque itinéraire une raison d’être : destination, repos avant ou après le risque, rencontre ou événement distinct. Les portes visibles ne sont pas toutes nécessairement accessibles.
- Contrôler les silhouettes, le sol accessible, l’entrée et les zones cliquables en suivi comme en vue d’ensemble. Ne pas donner à un obstacle peint une emprise différente de l’obstacle jouable.

## Unités et combat

- Une silhouette se reconnaît de profil même en petit : forme extérieure, volume dominant, détail signature, contraste avant couleur. Fais différer le Veilleur, le Porteur de Plateau et la Sentinelle par leur posture et leurs formes, pas seulement leur palette.
- Le Hall et le Palier en WebGL utilisent les planches pixel art animées pour les héros et ennemis couverts. Pour le reste, chaque combattant conserve un WebP transparent dédié dans la direction peinte du Palier, y compris en entraînement et dans les prochaines salles. Les proportions, l’orientation, l’ancrage et les poses du registre s’appliquent en Three.js et en SVG. Un portrait, un atlas de déplacement ou un modèle de secours ne vaut pas une illustration de combat. Le Tome Ouvert garde ses pièces animées ; les atlas d’exploration et les cinématiques conservent leurs usages. Voir le [guide des unités](generation-unites.md) et la [référence du combat illustré](combat-illustre.md).
- Les rangs Avant, Milieu et Arrière doivent se lire sans déduire une règle d’une simple taille ou d’un changement de perspective. Tous les combattants doivent rester visibles dans la formation maximale. Les menus apparaissent près de l’unité active, sans couvrir les cibles ou le journal.
- Communique la **portée** séparément d’une **loi**, d’un **coût** ou d’une **immunité**. Le serveur fixe cibles et prévisions ; ne les déduis pas de la position des modèles. Une attaque ou un soin donne un retour à son moment d’exécution, pas à la fin de tous les tours ennemis.
- Le mouvement est un renfort visuel : petites attentes, pas d’approche, impacts et déploiement. Garder le texte, la sélection et les prévisions utilisables quand les animations sont coupées. Le journal reste accessible au verdict.

Source : [SFD combat](../sfd/030-combat.md), [menu et scène de profil](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/HallSideBattle.vue), [journal de combat](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/BattleJournal.vue).

## Interface du Carnet

La traversée normale utilise **Nocturne** : surfaces sombres, traits de laiton, titres serif, portraits et peu de bordures. La carte montre les héros, les destinations autorisées, et le bandeau **Traversée · Équipe · Talents · Besace · Lois · Journal**. La pause garde ses commandes réelles, dans un bouton séparé. **Session** reste indépendant ; **DevTools** reste réservé aux comptes et aux contextes habilités. Les écrans hors traversée et le combat ne sont pas basculés par cette refonte.

- Conserve le seuil et **Reprendre** comme accès rapide. Ouvre une rubrique en un clic et garde une seule surface active quand on change de chapitre. Présente chaque rubrique de traversée en plein écran, avec la barre d’exploration flottante en bas (y compris dans l’Atlas des héros) et un voile d’entrée de 220 ms non bloquant. La barre ne réduit pas la largeur de la page et ne masque pas ses dernières actions. Il disparaît si les animations sont coupées ou si le navigateur demande de réduire les mouvements.
- Un détail d’objet ou un comparatif doit montrer l’objet actuel, le candidat, les variations et l’action sur le même écran. Les dégâts et chiffres des maquettes sont illustratifs, pas une source de statistiques.
- La mise en page de combat est une déclinaison compacte, pas un grand menu modal recouvrant la scène. Les cibles indisponibles restent identifiables, avec libellé et mise en forme.
- Garde les boutons nommés, le focus visible et le retour clavier. Ne mise ni sur la couleur seule, ni sur un fond WebGL, ni sur un survol sans équivalent clavier. Les actions irréversibles restent confirmées.
- Ne fabrique pas un accès fictif pour correspondre à un écran de maquette. L’animation est un réglage existant ; d’autres réglages indépendants ne sont pas déclarés livrés.

Source : [styles du Carnet](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/shared/styles/carnet.css), [écran de menu partagé](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/shared/components/PalaceMenuScreen.vue), [RunPage](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/pages/RunPage.vue), [SFD interface](../sfd/050-interface.md).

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
