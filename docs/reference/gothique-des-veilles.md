# Le Gothique des Veilles

**Charte artistique d’Infinite Way · v3.** Référence commune pour les artworks, les décors, les personnages en jeu, les interfaces, les effets et les cinématiques. **Nocturne** reste le nom de l’interface d’exploration : c’est la déclinaison UI de cette direction, pas un nouveau nom pour le jeu.

> Un gothique symboliste en clair-obscur : le Palais paraît immense et impossible, mais les personnes, les matières et les gestes restent crédibles.

## Aquarelle en clair-obscur et pixel art HD-2D

La direction hybride validée par Thomas s’applique aussi bien au Camp et au Temple qu’aux neuf états du Palais. Le lieu fournit la lumière, les sprites portent le mouvement, les illustrations laissent lire les émotions. Composer à la taille de jeu avant d’ajouter les détails.

- **Lieu.** Poser des lavis indigo et terre d’ombre, laisser le grain du papier affleurer dans les demi-teintes. Réserver les accents d’ocre aux sources lumineuses et aux matériaux qui les réfléchissent. Garder les personnages mobiles et les effets d’état sur des calques indépendants. Pour remplacer un décor, superposer les seuils, obstacles et masques d’occlusion au nouveau fond. Vérifier les chemins et les interactions avant de valider la composition.
- **Personnages.** Garder des contours en pixels nets, des ombres colorées et quelques accents francs sur les silhouettes à l’échelle de la carte. Dessiner les visages et les figures du Tome à l’aquarelle. Retrouver la même coiffure, la même tenue et le même accessoire dans les deux traitements. Pour le combat, respecter le [contrat des atlas](combat-illustre.md).
- **Hizumi Mastore.** Femme adulte d’Asie de l’Est, cheveux bruns relevés, ruban rose et étoffe cramoisie. Les épaules légèrement rentrées, les mains rapprochées autour du petit sceptre à pierre verte et un regard réservé expriment sa timidité. Préserver des traits adultes dans les quatre expressions. Conserver la clé de sauvegarde `character.mane` et les chemins techniques `mane` et `mane-canon`. Les noms affichés sont centralisés dans `src/shared/config/palaceHeroNames.ts`.
- **Tome.** Utiliser le fond ouvert `src/ui/nocturne/art/folio.webp` avec sa reliure centrale. Réserver le papier clair aux illustrations, aux repères et à la sélection du compagnon. Afficher les textes longs en ivoire sur encre sombre. Les écrans denses comme l’équipement et les talents peuvent traverser la reliure sur un fond continu. Garder le texte et les commandes en HTML. Les neuf chapitres restent accessibles au clavier, y compris avec les flèches dans la navigation.
- **Finitions.** Les traitements communs viennent de `src/shared/styles/clair-obscur.css`, ceux du livre de `src/ui/nocturne/folio.css`. Vérifier les dialogues, l’historique, le contraste des états de sélection, les écrans vides et les icônes à 960 et 1 366 px. Les fondus des films doivent respecter les points de pause de `cinematicDialogue.ts`. Renouveler la version des vidéos publiques de Him’Lit lors de leur remplacement.

Depuis `apps/game-client`, lancer `npm run test:e2e -- hybrid-art camp.spec palace-hud palace-scenes` pour contrôler les poses, la navigation et les deux salles. Inspecter aussi les transitions en mouvement et la cohérence des silhouettes sur les fonds les plus clairs.

## Dialogues et bulles du client natif

Le Camp natif validé fixe le rendu : encart encre translucide et filet de laiton, portrait de l’interlocuteur quand il existe, texte ivoire et écriture progressive. Une bulle compacte et ancrée à l’élément interactif affiche son nom et l’action disponible ; la souris et le clavier permettent la même interaction. Le panneau de dialogue s’affiche au premier plan. Voir [le portage Windows natif](client-natif-windows.md).

## Interface Nocturne IV

**Hall peint.** Liseré de papier brossé au bord du viewport et lavis indigo sous les commandes. Dans la vue d’ensemble, agrandir visuellement le Porteur sans déplacer ses appuis ni modifier la carte : la mise à l’échelle s’atténue en vue suivie. Garder les compagnons hors de la carte sauf mise en scène prévue. Ce cadre est propre au Hall ; il n’écrase pas la composition du Palier.

**Profondeur du Hall.** Le fond, le tapis et la grille restent solidaires. Le pilier de premier plan est un sprite peint avec une ancre au sol et une ombre, monté sur une emprise déjà non praticable. La lumière du vitrail est un calque distinct dont le faible décalage se calcule après le cadrage de la caméra orthographique. Pas de décalage en vue d’ensemble ou en mouvement réduit. Les deux couches sont ignorées par la sélection au sol et restent propres au Hall. Le mobilier fixe des galeries reste visible au passage du Porteur : les réservations sont vérifiées à la pose, puis seule la profondeur détermine ce qui masque quoi.

Pour l’exploration, suivre [la fiche d’interface](../sfd/050-interface.md). Garder le centre libre et les quatre héros identifiables. Utiliser les bords brossés sur les fonds et les séparateurs, sans rogner textes et zones de clic. L’humeur colore la lecture du lieu sans changer la signification des jauges.

Depuis `apps/game-client`, modifier `src/ui/nocturne/tokens.json` pour la palette ou le dictionnaire de tracés de `src/ui/nocturne/generate.mjs` pour les icônes. Exécuter `node src/ui/nocturne/generate.mjs` puis vérifier les différences des masques actifs (`portrait`, `meter`, `separator`), de `paths.ts` et de `tokens.css`. Les icônes sont rendues directement depuis `paths.ts`, sans SVG autonome. Le pinceau `art/ink.png` est une source indépendante. Réutiliser NvHud, NvIcon et NvMeter. Les règles partagées des menus vivent dans `src/shared/styles/nocturne-iv.css`.

Avant de livrer une nouvelle pièce, contrôler l’entrée, les quatre portraits, le passage du suivi à la vue d’ensemble, le focus clavier, les libellés longs, l’ouverture et la fermeture du carnet, l’Écho et l’absence de départ involontaire en combat. Essayer aussi le mode sans WebGL et la préférence de réduction des animations.

## Les règles qui ne changent pas

1. **Une lumière que l’on peut situer.** Une flamme réchauffe le laiton et les pierres proches ; une ouverture refroidit les ombres. Garder du détail dans les noirs. Pas de voile qui décolore toute une scène, de néon permanent ni de bloom qui efface les silhouettes.
2. **De la matière avant de l’ornement.** Pierre, marbre, bois, tissu, laiton patiné, cire ou encre doivent se distinguer. L’or souligne un seuil ou un détail ; il n’habille pas chaque bord. L’étrangeté vient d’un motif, d’une échelle d’architecture ou d’un phénomène, pas d’une accumulation d’effets.
3. **Une identité, plusieurs rendus.** Entre portrait, plein pied, sprite et plan de cinématique, on conserve la silhouette, les proportions relatives, les vêtements-signatures et le tempérament. On change le niveau de détail, pas la personne. Un Palais monumental n’implique pas des personnages géants.
4. **Le jeu se lit avant le décor.** Les personnages, cibles et chemins utiles restent reconnaissables à leur taille réelle à l’écran. Un effet peut attirer l’œil, jamais remplacer une indication de jeu ni rendre un choix illisible.

## Ce que chaque support doit montrer

| Support | Référence retenue | À conserver |
| --- | --- | --- |
| **Artworks, portraits et pleins pieds** | [Figures du Palais](combat-illustre.md), lot Palais-01-Edene | Illustration peinte, matières lisibles, ombres colorées, traits propres et silhouettes distinctes. Les expressions prolongent le visage canonique. Élise garde sa retenue, Him’Lit sa maîtrise et Mané sa réserve ; pas de même visage ou de posture héroïque générique pour tout le monde. |
| **Exploration** | [Hall suspendu](hall-suspendu.md), [Palier V2](palier-v2.md), [Horizons](horizons-du-palais.md) | Tableau peint à angle fixe, avec sol praticable clair, sprites ancrés et éléments mobiles séparés. Suivre la référence d’exploration ci-dessous. |
| **Sprites et figurines** | [Contrat du combat illustré et des atlas](combat-illustre.md) | Le pixel art du Hall et du Palier adapte les identités peintes avec des pixels nets et des proportions lisibles. Portrait, sprite de carte et figurine de combat ont chacun leur usage : ne pas poser un artwork en guise de sprite. Une seule représentation à l’écran ; taille indépendante de la rareté. |
| **Interface** | [Nocturne et ses règles d’interface](regles-de-design.md#interface-du-carnet) | Surfaces sombres, filet de laiton, titres serif, texte courant sobre, états lisibles et focus visible. En combat, pas de panneau crème ni d’empilement sur la scène. Les couleurs de rareté, de type et de ciblage restent sémantiques ; on ne les recycle pas pour décorer. |
| **Effets de combat** | [Contrat des animations](animations-techniques-palais.md) | Chaque geste donne à lire son effet et son contact. Lumière locale, encre, particules ou traînée selon la technique. Halos discrets au contour : allié vert, ennemi rouge. Un effet au sol suit la perspective et passe derrière les personnages ; les retours multicibles suivent les impacts. Pas de grand cadre au survol ni d’aura arc-en-ciel envahissante. |
| **Cinématiques et mini-cinématiques** | [L’Ouverture V3 (historique)](https://github.com/ThomasZadikian/lepopee-des-silences/blob/0014fb9566075d6034e4b19cbb01e99317d62489/apps/game-client/src/assets/cinematics/palace-opening.mp4), [La Révérence](../sfd/125-himlit-au-seuil.md) et [le passage au Palier](palier-v2.md#passage-depuis-le-hall-et-ancienne-cinématique) | Gestes sobres, appuis visibles, déplacements continus, regard puis mouvement. Ne pas déplacer les personnages pour fabriquer un contrechamp. Tenir un plan stable le temps du dialogue. Une cinématique est montée ; une mini-cinématique se joue dans le moteur, avec le décor actif. Les dialogues sont pilotés par le jeu, pas gravés dans la vidéo. |

**Mouvement et export.** Les 60 images/s des films actuels servent la caméra, les trajectoires et les effets ; ils n’obligent pas à interpoler artificiellement les poses dessinées. Conserver un master de production séparé du média livré au jeu. Comparer les encodages sur les aplats sombres, la brume et les bords des sprites ; relever le poids en plus de la résolution. Un gros fichier n’est pas un critère d’acceptation, et le débit ne se choisit pas à partir du seul nombre d’images par seconde.

## Exploration : les tableaux peints des Veilles

**Direction validée le 21 décembre 2026.** Le cadrage du Camp des fouilles, repris par le Hall et le Palier, devient la référence des nouvelles pièces d’exploration. C’est la déclinaison du **Gothique des Veilles** pour les cartes : un tableau de décor en **2,5D**, en perspective oblique fixe, avec l’architecture et les matières peintes, et des sprites qui se déplacent dans la scène. Ce n’est ni un diorama librement rotatif ni un écran statique.

- **Composer à angle fixe.** Choisir une perspective et une lumière cohérentes. Peindre le point de fuite, l’architecture, les matières et les ombres du bâti ; garder le sol, les seuils et les silhouettes lisibles. La pièce s’affiche entière à l’arrivée. **V** ou le bouton de caméra bascule entre cette vue d’ensemble et le suivi rapproché, sans changer l’angle.
- **Conserver l’identité de chaque lieu.** Le Hall respire : pierre claire, bordeaux, laiton vieilli, lumière chaude. Le Palier est plus intime : marbre sombre, rayonnages, encre et lumière retenue autour du Tome. On standardise la présentation, pas l’échelle, la palette ou le plan des salles.
- **Peindre ce qui ne bouge pas.** Le bâti et l’encadrement fixe d’une porte appartiennent au fond ; ses vantaux sont des éléments séparés, alignés sur le seuil, animés selon leur état. Même principe pour les habitants, les objets, les lumières variables et les débris d’un événement. Ne pas incruster un état qui doit changer dans l’image de fond.
- **N’afficher que le Porteur pendant la marche libre.** Le groupe reste complet côté jeu ; les compagnons apparaissent en carte sur demande d’une scène précise. Au camp, les recrues encore indépendantes restent visibles. Combats, portraits et cinématiques ne changent pas.
- **Garder les règles hors du tableau.** Une porte visible ou animée n’implique pas une sortie accessible. Les collisions, portées, interactions et passages sont définis séparément du rendu. Le fond de combat, les portraits, les effets de combat et les cinématiques conservent leurs références propres.

Voir [le guide de création](ajouter-une-piece.md#raccorder-le-décor-et-valider) pour le découpage des assets et la recette, et [la SFD](../sfd/020-exploration-et-evenements.md#cartes-peintes-du-hall-et-du-palier) pour le comportement en jeu.

### Calques de profondeur des cartes peintes

Le clair-obscur doit rester lisible à l'arrêt, en vue d'ensemble comme en suivi. Garder le fond et le sol peints au même cadrage. Depuis la validation du Camp V2 le 22 décembre 2026, suivre la [bibliothèque des cartes peintes](bibliotheque-cartes.md) pour chaque nouvelle carte. Séparer aussi les pièces réutilisables, les plans proches, les supports, les accessoires et leurs effets. Garder leur ancre au sol et laisser les clics traverser les silhouettes de décor. En vue entière, la parallaxe accentuée à 1,56× suit la position du personnage sur les plans flottants. Les éléments posés au sol, notamment les tentes et le mobilier, restent rigides et ancrés. Le mouvement réduit désactive le décalage. Conserver les portes, la grille de déplacement et les collisions à leur place. Pour un élément déjà peint dans le fond, redessiner son contour au même emplacement ; pour lui donner une parallaxe propre, demander en production un fond complété sans l'objet et un calque transparent séparé, jamais deux exemplaires superposés.

Les lumières et brumes indépendantes sont non interactives. Leur décalage se calcule sur la **position réellement cadrée de la caméra**, est borné et reste nul en vue d’ensemble et en mouvement réduit. Distinguer une source locale ancrée (feu, lanterne, pied de lampe) du voile d’ambiance qui peut glisser. Choisir la couleur et l'amplitude pour chaque pièce, sans filtre global : le vitrail du Hall, la lumière froide de l’arcade du Palier, le soleil orange rasant peint dans le décor du Camp des fouilles, sur des ombres bleu encre, avec la brume fraîche et le feu sur des calques indépendants et le rayon rasant avec lanterne dans le vestibule du Temple. Le Camp combine ses chemins avec les empreintes des objets ; les jambages du Temple sont découpés dans leur peinture et ne modifient pas l'ouverture de l'arche. Sur le Palier, le Tome conserve ses propres plans, sans ajouter de mobilier artificiel.

La taille des silhouettes mobiles varie avec la profondeur du pied sur le sol peint, entre 80 % au fond et 110 % près de la caméra par rapport à leur taille en vue d’ensemble précédente. Cet effet s’efface pendant le zoom ; une fois en suivi, le facteur vaut 1 quelle que soit la position. Il ne concerne ni le mobilier fixe ni les silhouettes intégrées à un décor indivisible. Appliquer le facteur à la silhouette autour de son pied, jamais au trajet, à la cadence de marche ou aux règles d’interaction.

Pour une nouvelle carte, noter la position de chaque source et le pied de chaque masque, puis vérifier un aller-retour derrière et devant le décor, un clic au sol, un passage de porte, les deux cadrages et le mouvement réduit.

## Validation avant intégration

1. **Nommer le support et sa référence** dans le brief. Partir d’un visuel validé du jeu avant d’ajouter une référence extérieure.
2. **Montrer l’asset isolé et en contexte**, à sa taille finale. Pour un personnage : comparer côte à côte portrait, sprite et voisin de même échelle. Pour une salle : vue d’ensemble et cadrage rapproché au passage le plus encombré. Pour du mouvement : montrer un arrêt, une action et leur transition.
3. **Vérifier identité, appuis, lisibilité et cohérence lumineuse.** En interface ou en combat, vérifier aussi clavier, mouvement réduit et états indisponibles lorsque le support les prévoit.
4. **Ne pas intégrer une divergence non validée.** Joindre les preuves dans la livraison. Une exception doit nommer la pièce ou la scène concernée, la règle dérogée et la raison ; elle reste locale jusqu’à validation explicite de Thomas. Une maquette non retenue ou un ancien asset ne prévaut pas sur la référence intégrée.

Le nom et le vocabulaire constituent la charte ; les fichiers et notes techniques liés restent la source pour les dimensions, pivots, clés, validations et palettes d’exécution. Cette charte ne change ni les mécaniques ni les règles de progression.
