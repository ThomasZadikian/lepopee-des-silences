# SFD-030 · Combat de côté au tour par tour

> **Décision validée le 23 décembre 2026 : SideBattle constitue l’unique système de combat d’Infinite Way.** Tous les combats du scénario et du futur mode Infinity Way, y compris les boss et les tutoriels, utilisent la scène Godot `SideBattle.tscn` et le domaine C# `TacticalCombat`. Le moteur web et ses variantes graphiques (WebGL/SVG) ne sont pas des solutions de secours. Les spécifications historiques ci-dessous restent une référence pour la parité, non une confirmation que chaque animation ou fonctionnalité a été portée. Voir [architecture native du combat](../reference/combat-natif.md).

> **État de la branche :** la boucle du Hall est jouable lorsque son contenu est publié. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** combat normal d’Infinite Way. Pas de grille, pas de déplacements par cases, pas d’accès POC. Les classes et routes historiques nommées `TacticalCombat` sont toujours utilisées par le combat de côté ; leur nom n’est pas une preuve de l’existence d’un deuxième moteur de jeu.

La formation et les actions des combats précédents ne modifient pas l’IA.
Les lois, le climat et les modificateurs de progression s’appliquent indépendamment.

## Actions natives

**Attaque** est une action monocible de mêlée, disponible aux héros et aux ennemis sans équipement ni sort. Elle consomme l’action, pas le mana. Elle part du score **d’attaque effective**, équipement, talents et modificateurs compris : physique par défaut, magique pour Mina et Mané. Le montant non critique est arrondi(attaque effective × 20 / (20 + défense correspondante effective)), avec un minimum de 1 si l’attaque est positive ; cette courbe ne peut jamais amplifier l’attaque gratuite. Le critique utilise le Focus et le multiplicateur tactique ×1,6. Pas de jet de précision/esquive ordinaire, ni variation, ni affinités ; les immunités spécifiques et l’Aveuglement continuent de s’appliquer. La prévision par cible indique le montant non critique après défense et garde. La garde et les protections restent applicables. Une attaque magique ne déclenche pas les interceptions réservées aux coups physiques. Le journal affiche les PV réellement retirés.

**Garde** est une action native de même niveau qu’Attaque, réservée à soi-même. Elle consomme l’action, ne coûte ni mana ni charge et confère 5 points de garde par défaut. Les points existants continuent d’absorber les dégâts avant les PV. L’IA ne relance pas sa garde de base si elle possède déjà de la garde. **Contre-garde** reste une technique distincte du Porteur.

## Précision et esquive

Une technique infligeant des dégâts part de **97 % de précision**, pour les deux camps. Le moteur effectue un jet par frappe et par cible. Il applique les bonus ou malus de précision (par exemple −10 points si les bougies du Hall sont éteintes), puis l'esquive de la cible. Les seuils de réussite sont bornés de 0 à 100 % ; un surplus de précision peut compenser une partie de l'esquive.

- **Raté** : le jet échoue même contre une cible sans esquive.
- **Esquivé** : le jet aurait réussi sans l'esquive de la cible.
- **Immunisé** : le coup a touché, mais l'affinité annule les dégâts. Ce n'est ni un raté ni une esquive.

Avec 1 point d'esquive et aucun modificateur de précision, les probabilités sont 96 % de toucher, 1 % d'esquive et 3 % de raté. Le résultat réel est distinct pour chaque cible dans le journal et à l'impact, même sans animation. L'action universelle **Attaque**, les soins et les effets non offensifs sans dégâts directs ne prennent pas ce jet.

## Ouverture et tour

La **Vitesse effective** (équipement, talents et statuts inclus) fixe l’ordre des tours à chaque round. Les plus rapides jouent d’abord, sauf sous **Sablier renversé** : les plus lents ouvrent, dans les deux camps, sans modification de leur score de Vitesse. À égalité, le moteur trie par nom puis identifiant. Le score d’Initiative ne figure plus dans les caractéristiques ou les comparatifs d’équipement. La frise d’ordre des tours est conservée.

1. Un nœud de combat demande au Game Engine de composer la rencontre et de l’ouvrir. Pour une rencontre ordinaire d’Infinite Way, le groupe est tiré de 1 à 3 ennemis ; privilégier les résidents déclarés pour la salle. Le tirage est déterministe pour la graine, l’identifiant de traversée et le nœud ; la taille et le choix des résidents n’utilisent pas de palier de risque. Si le vivier contient moins de profils que d’adversaires tirés, des instances distinctes peuvent partager un même profil. En l’absence de résidents, seuls des ennemis sans attache sont admissibles au repli. Les boss et l’entraînement ont leurs propres règles. Dans le Hall, les profils du Catalogue comprennent notamment le Veilleur du Tapis, le Porteur de Plateau et la Sentinelle du Seuil.
   Dans le Hall et le Palier, la carte s’assombrit au nœud choisi. Une déchirure d’encre et d’or ferme l’image sur 600 ms. La requête démarre immédiatement. Le décor de combat s’ouvre sous le même motif, sans rotation de caméra.
2. La formation et la présentation partagent une seule séquence, basée sur les unités vivantes avant les actions d’ouverture. Durées cibles avec raccord, hors chargement et dialogues, pour une rencontre normale.
   - Commun 1,8 s, non commun 1,96 s, rare 2,2 s. Les combattants se placent dans l’arène sous le titre de la rencontre.
   - Épique 2,8 s avec apparition illustrée de l’adversaire. Légendaire 3,5 s et chromatique 3,7 s en face-à-face avec un allié vivant.
   - Les boss ont la priorité sur la rareté et occupent le premier plan pendant leur présentation (4,5 s avec raccord). Le Tome Ouvert a sa propre animation de feuillets (3 s avec raccord). Les cinématiques scénarisées restent distinctes.
   - **Passer l’intro** ou **Échap** saute le face-à-face et l’alerte, mais ne saute aucune action et ne change pas l’ordre des tours. Le premier tour est annoncé ensuite, avant sa première action. Sans animations, les écrans d’entrée sont fixes et raccourcis ; le carton de tour n’est pas imposé. Une reprise ou un rechargement du combat ne rejoue pas l’ouverture.
   Après la présentation, le client rejoue la première action si l’ennemi a l’initiative : intention, geste, puis dégâts. Avant l’impact il affiche l’état reconstitué d’avant l’action. L’initiative ne change pas. Quand le menu allié s’ouvre, les techniques, objets et choix de cible remplacent le panneau précédent dans le même dock. Échap remonte d’un cran. Tout choix est validé par le moteur : acteur vivant et actif, action disponible, cible, portée et ressources.
3. Une unité K.O. ne joue aucune action. Une sauvegarde qui pointe encore sur une ancienne activation invalide d’un allié n’offre que le passage au combattant suivant. Les figurines K.O. disparaissent. Une capacité de résurrection peut toujours sélectionner le portrait d’un allié K.O. lorsque le moteur l’autorise.
4. En choisissant une action ciblée, les zones interactives légales s’affichent directement dans l’arène ; aucune liste de cibles ne double le plateau. L’ennemi survolé se teinte de rouge, l’allié de vert. Les cibles inaccessibles sont grisées ; les cibles légales affichent au survol ou au focus, si calculé, l’aperçu des dégâts/soins et de l’efficacité (immunité, résistance, faiblesse, garde). Le clavier peut parcourir les zones de l’arène. L’aperçu n’exécute pas la commande et ne lance pas de jet aléatoire.
5. Hors ciblage, cliquer sur un ennemi analysé (ou déjà connu grâce au talent de Thomas) ouvre sa fiche dans l’arène, sans déclencher d’action. La fiche décrit les données d’instance disponibles, pas un niveau inventé. La rareté colore le nom de l’ennemi ; ce n’est pas un classement du nœud. Les cadres ne portent aucun badge de rang ni de niveau. Le niveau fourni par le moteur reste dans les dossiers détaillés : un héros sans talents supplémentaires est niveau 1 ; on n’invente pas de niveau pour un ennemi sans progression déclarée.
6. Si la **Loi du Tapis Propre** est active, la première activation de chaque combattant ne peut pas être une attaque. **Attendre** suffit. Ne pas obliger le joueur à changer de rang pour contourner cette restriction et ne pas la présenter comme une erreur de portée.


### Présentations et retour de combat

Le face-à-face, l’alerte de rareté, les portraits de tour et les trois verdicts utilisent une bande horizontale pleine largeur à bords atténués. La frise latérale d’initiative ne change pas d’axe.

Au retour dans le Hall ou le Palier après victoire ou fuite, le voile se ferme en 440 ms. Il reste opaque jusqu’à confirmation de la salle et présentation du premier rendu avec ses repères. La révélation dure 960 ms. Le mode de secours prend le relais en cas de perte WebGL ou si le diorama reste en chargement pendant huit secondes. Si le serveur propose un butin, sa fenêtre garde la priorité sur la carte, puis l’exploration reprend. L’éclairage reflète toujours l’état de salle : la fin du verdict ne rallume pas les bougies du Veilleur. En cas de changement de pièce, la destination confirmée l’emporte sur le raccord. Les raccords visuels n’ajoutent aucun délai lorsque les mouvements sont réduits ou désactivés.

### Annonce de début de tour

Le cadre **Modificateurs**, en haut à droite, affiche la même contribution de progression que la carte. La commande manuelle des bougies n’est plus affichée ; les effets qui éteignent les bougies du Hall restent actifs.

Après l’introduction du combat, chaque début de tour effectif ouvre un carton « Tour de … » de deux secondes. Le décor s’assombrit ; les héros utilisent leur illustration en pied et les ennemis leur silhouette entière. Les commandes alliées restent fermées pendant l’annonce ; le choix et l’action de l’ennemi sont rejoués après celle-ci. Un renfort reçoit le carton au début de son premier vrai tour, pas à son arrivée. À la reprise, seul le tour en cours est annoncé, sans rejouer le face-à-face. Les réactions automatiques (ripostes, effets sur la durée, renforts) ne sont pas de nouveaux tours. Échap ou « Passer l’annonce » termine le carton en cours ; avec les animations désactivées, aucun carton ne retarde les actions. Hors présentation, Échap remonte d’un cran dans les menus ou annule le ciblage ; à la racine, la touche ne ferme pas le combat, même maintenue.

## Rang et portée

Les deux camps ont chacun les rangs Avant, Milieu et Arrière. Le rang est un état de jeu distinct de l’emplacement visuel réservé pour éviter les superpositions.

| Origine | Cibles adverses d’une action physique |
| --- | --- |
| Avant | Avant · Milieu · Arrière |
| Milieu | Avant · Milieu |
| Arrière | Avant |

L’Attaque native de Mina et Mané conserve cette portée de mêlée malgré ses dégâts magiques. Pour les autres techniques, les soins entre alliés et les actions adverses non physiques ne sont pas filtrés par cette matrice ; leur cible reste définie par les règles du sort. Une zone physique n’autorise pas des cibles hors de portée. Les zones centrées peuvent viser un seul combattant, le même rang, ou le rang et ses voisins selon le sort ; certaines actions de type carte ont un périmètre spécial. Les armes de départ du Hall modifient les caractéristiques, sans changer la portée de l’action universelle. Affinité et catégorie/portée sont distinctes.

Un joueur peut changer le rang de son unité active : le déplacement consomme son action. Une fuite est proposée seulement si la rencontre l’autorise et que le personnage allié vivant et actif est à l’arrière et n’a pas agi.

## Lecture du combat et verdict

- L’IA choisit sur le serveur. Le client surligne les options réellement disponibles, puis verrouille l’action avant son impact ; ce n’est pas un second calcul d’IA. Pour les ennemis dont l’arbre est renseigné, le menu montre aussi les techniques connues mais indisponibles pour ce tour, sans jamais les surligner. Dans le menu ennemi, un sort en recharge reste visible avec le même anneau que chez le joueur ; la valeur est celle du moment du choix, fournie avec l’événement, pas celle après le lancement. Une action de garde n’est pas retenue si toutes ses cibles effectives ont déjà des points de garde. Les techniques peuvent définir une préférence de ciblage (couverture de rang ou cibles non encore affectées) qui départage les options légales.
- Le Sceau du Seuil et la Dernière Porte marquent les rangs transmis par le moteur au moment du lancement. Le sol est le seul repère visuel de l’attente (pas de badge ni de bandeau). Un léger tremblement signale le sol marqué ; une fissure apparaît au moment de la libération sur les rangs concernés, même si le rang est vide. En mode sans animations, marque et fissure restent visibles sans mouvement. La disparition d’un Sceau par K.-O. de son lanceur ne crée aucune fissure.
- Même lorsqu’une réponse contient plusieurs tours ennemis, afficher **une action et ses propres effets à la fois**, dans l’ordre reçu. Les repères en cours sont 600 ms de menu, 650 ms de parcours, 900 ms de verrouillage et 1 400 ms de lecture d’impact. Avant l’impact, compter environ 346 ms pour un geste générique de base (ou sans animation), 449 ms pour un sort générique animé ; les effets dédiés gardent leur point de contact propre. Une technique à plusieurs cibles présente chaque cible à son tour, dans l’ordre reçu : les PV, la garde, les effets appliqués et les libellés de cette cible sont révélés ensemble. Les étapes intermédiaires laissent environ 900 ms pour lire l’impact (620 ms sans animations) ; la dernière garde son temps de lecture normal. Le journal conserve une seule entrée pour l’action et l’acteur suivant attend la fin de la séquence. Le client ne recalcule aucun résultat.
- Le menu ennemi reste visible pendant le choix et la désignation des cibles. Les cadres d’unité et la sélection d’action s’effacent en 150 ms, puis le geste démarre 90 ms plus tard. Après la fin de lecture du dernier résultat, la scène reste dégagée 130 ms avant le fondu de retour de l’interface là où elle est disponible. L’option sans animations et le mouvement réduit n’ajoutent ni fondu ni délai. Ils ne réapparaissent ni entre les cibles d’une même technique ni entre les coups enchaînés d’une rafale ou d’une riposte. Les chiffres, le journal et l’ordre des tours restent visibles ; la règle vaut aussi sans mouvement.
- Du verrouillage jusqu’au contact, un viseur et un contour signalent chaque unité visée par une attaque ennemie. La liste vient du moteur avant résolution : elle couvre les zones, les coups ratés et les esquives, sans marquer les personnages seulement touchés par une garde, une riposte ou un effet sur la durée. Pour une attaque automatique, le repère apparaît pendant le geste d’attaque. Le repère reste fixe sans animations ; aucun délai supplémentaire n’est ajouté.
- À l’impact, les PV s’affichent légèrement au premier plan sur leur propre ligne au fond gris fumé translucide et aux coins arrondis, près du destinataire : une valeur signée pour les dégâts ou le soin, deux valeurs séparées s’ils surviennent sur le même temps. La garde et chaque effet reçu suivent chacun sur leur propre ligne discrète ; si aucun PV ne change, l’information principale peut être la garde, un statut, un raté, une esquive ou une immunité. Le nom de la technique (ou « Sur la durée ») reste en légende et dans le journal.
- La qualité confirmée, **Super efficace**, **Peu efficace** et **Coup critique**, est écrite ligne par ligne sous la valeur, sans bloc d’arrière-plan commun. Une étoile dorée distingue le critique et peut coexister avec l’affinité. Sans animations, tout est lisible immédiatement ; le journal garde tous les détails. Les indicateurs persistants dans le cadre du combattant restent consultables et affichent leur durée.
- Les cadres des deux camps reprennent la couleur et le nom du registre d’attaque réel défini par le Catalogue. Lorsqu’un sort est ciblé ou que l’ennemi a verrouillé son action, le registre du sort prend le relais s’il est renseigné. Le rang, la cible indisponible et le tour actif gardent leurs propres repères visuels.
- L’attaque de base, la garde de base, le déplacement et l’attente restent des actions générales. Les compétences existantes figurent dans **Talents**, les facultés propres aux personnages du monde du Pèlerin dans **Arts** (registre individuel renseigné, effets de combat non raccordés), les consommables de combat dans **Objets**. Chaque sort affiche le nom et la couleur de son registre sur sa propre commande. Un sort en recharge reste visible avec un anneau et le nombre de tours restants donné par le moteur, sans être sélectionnable.
- Les renforcements et affaiblissements des deux camps détaillent chaque caractéristique touchée et la valeur signée de l’effet en %, en points de pourcentage ou en points bruts. Le détail vient de l’état du moteur, y compris à chaque étape de relecture : par exemple, Déchaîné indique la vitesse et les dégâts, Frénésie distingue les dégâts infligés des dégâts subis. L’effet est décrit séparément de la somme des statistiques de l’unité. L’origine, le lanceur et la durée sont indiqués lorsqu’ils sont connus ; un compteur de tours n’est jamais présenté comme une valeur de bonus. Un seul panneau de statut est ouvert à la fois.
- Par unité, les dégâts et soins sur la durée sont chacun regroupés sous un indicateur. Ouvrir le détail au survol, au focus ou au clic donne l’effet, ses PV par application, sa cadence, sa source et sa durée. Dans l’arène, les véritables applications périodiques de la Lanterne du Veilleur, de Compassion et du Sillage d’or ont un accent bref au pied du destinataire, déclenché par la clé du tick moteur. Un soin sans PV rendus ne déclenche pas d’effet. Les chiffres indiqués sont avant absorption par la garde ou plafond du soin. Ne pas additionner des cadences différentes, ni compenser les soins et dégâts : les montants réellement appliqués et leurs sources restent distincts dans le journal.
- Le **Bouclier réflecteur** montre un éclat bleuté sur l’allié qui porte le miroir. Le **Sillage d’or** de Mina marque l’annulation par un écran doré, même sans renvoi. Le trajet de retour n’apparaît que si le moteur confirme une perte de PV ou de garde chez l’attaquant. Il suit les impacts de l’action, sans rejouer la pose du sort.

- Le journal de combat est indépendant du Journal de traversée : il peut être déplié, donne acteur, action, cible et résultat dans l’ordre, et affiche la description au survol ou au focus. Il indique les PV effectivement perdus ou restaurés (un K.-O. peut ne coûter que le dernier PV), la cible initiale d’un coup détourné, le Partage des dégâts et l’expiration de Contre-garde. Il est construit pour la rencontre courante côté client ; ne pas promettre un historique restauré à l’identique après rechargement.
- Après résolution, le voile et le bandeau dégradé présentent **Victoire**, **Défaite** ou **Fuite réussie**. Le joueur continue vers la récompense éventuelle, le bilan de fin ou, après une fuite, vers la traversée sans récompense de combat. Les ressources et récompenses sont réglées côté serveur.
- Chaque silhouette a une hauteur de référence fixe, indépendante du niveau et de la rareté. Les profils plus grands gardent leurs proportions propres. Les deux rendus et les zones de clic utilisent la même échelle ; la perspective reste liée à la position. Le face-à-face d’ouverture reprend ces proportions. Si un groupe dépasse son cadre, seul ce groupe s’ajuste.
- Les six zones suivent la perspective du sol et s’ordonnent en miroir. Le numéro du tour apparaît sous l’initiative horizontale. L’annonce de tour utilise le portrait plein pied des héros et des ennemis. Le journal s’ouvre à droite. La jauge de garde jaune entoure une fraction de la barre de vie égale à la garde divisée par les PV max, plafonnée visuellement à 100 % ; le mana est écrit à côté de sa barre. Les fiches ennemies restent soumises à l’analyse. Ces composants ne dépendent pas du décor du Hall.
- Les pieds sont répartis selon les effectifs vivants de chaque rang, dans l’ordre des slots de formation (jamais celui de l’initiative). Un changement confirmé, une mise K.O. ou un renfort peut déplacer les autres occupants. Les déplacements partagent une interpolation de 420 ms, y compris les ancrages de ciblage et d’effets ; le mode réduit applique directement les positions finales.
- Le serveur fournit les destinations légales de l’unité active dans `legalMoveRanks`. Le survol et le focus calculent un aperçu sans requête. Seule la confirmation dépense l’action. Les repères se masquent en 180 ms au début de la résolution et reviennent en 260 ms après celle-ci. Hors animation, les repères restent visibles sans bouton dédié. Les fissures, cibles et impacts restent sur leurs propres calques.
- Le boss identifié est visuellement centré dans la profondeur de son groupe, avec les deux accompagnateurs de part et d’autre dans une formation complète. Son rang tactique reste celui du moteur. Les écarts visuels s’ajustent séparément vers le premier et l’arrière-plan. Le niveau d’un grand boss central peut éloigner l’escorte qui se trouve derrière lui, sans repousser le petit ennemi du premier plan vers le bas ni changer l’échelle des figurines. La présence d’un K.O. ou le remplacement dans la même place ne recentre pas toute la troupe.
- Le décor WebGL est dessiné avant les combattants : un objet du décor ne masque pas une figurine ; les silhouettes gardent entre elles leur profondeur et les participants à l’action peuvent toujours passer au premier plan. Le décor SVG reste derrière les silhouettes.


### Talents et rareté : bonus de départ

L’inné est gratuit : un personnage n’ayant que l’inné est niveau 1, sans bonus. Chaque talent effectivement déverrouillé ajoute **+10 % aux caractéristiques de base**, y compris le final et chaque rang héroïque. Cinq talents puis le final donnent six points, le niveau 7 et +60 %. Un arbre de trois talents peut s’arrêter à niveau 4, ou niveau 5 avec son final. C’est la même règle pour les héros, les ennemis et les boss ; un ennemi sans progression déclarée n’a pas de niveau affiché. Le premier point [héroïque du Porteur](060-porteur-et-talents.md#héroïque--dernier-serment-et-sa-progression) donne le niveau 8, Dernier serment et un bonus total de +70 %. Les rangs suivants renforcent les techniques existantes et portent ce bonus à +160 % au niveau 17.

La rareté de l’ennemi est indépendante de son niveau. Les **talents et la rareté s’additionnent dans un même facteur** ; la progression des pièces multiplie ensuite le résultat. Les pourcentages sont exprimés ci-dessous en décimales (60 % = 0,60).

- **Héros** : `stat de départ = arrondi(stat équipée × (1 + talents))`. La stat équipée comprend la base et les bonus de l’équipement ; l’esquive fixe de l’équipement n’est pas amplifiée par les talents. Les passifs propres à une technique et les modificateurs de combat s’appliquent séparément selon ce qu’ils modifient.
- **Ennemis** : `stat de départ = arrondi(stat de base × (1 + talents + rareté) × (1 + 0,02 × pièces franchies))`. Aucun arrondi ne sépare les deux facteurs. Le facteur de pièce vaut 1 en salle 1 et 1,18 en salle 10. Les ennemis du Hall n’ont pas le Vestiaire des héros : leur base vient de leur profil. L’atelier n’augmente pas la difficulté par pièce.

Ces facteurs ne modifient ni les coûts ni les recharges. Les bonus de dégâts ne deviennent pas des bonus de caractéristiques. Une rencontre déjà créée conserve ses valeurs à la reprise.

### Groupes de campagne du Hall

Lors de la création d’un combat ordinaire du Hall, compter les ennemis initiaux. Pour les profils de campagne uniquement, ajuster les bases du Catalogue avant d’appliquer la rareté, les talents et la progression des pièces. Arrondir à l’entier le plus proche, avec les demi-unités à l’entier supérieur, minimum 1.

| Ennemis initiaux | PV max | Attaques physique et magique |
| --- | ---: | ---: |
| 1 | 100 % | 100 % |
| 2 | 75 % | 92 % |
| 3 | 60 % | 85 % |

Cet ajustement conserve les défenses, la vitesse, le mana, la garde et les chances de rareté. Il concerne aussi le trio du Majordome. Les renforts invoqués en cours de combat, les combats enregistrés, les profils historiques déjà ajustés par le générateur, le Palier, les boss et les ennemis d’entraînement conservent leurs propres règles. La règle est commune aux neuf ambiances. Le [compte rendu des traversées](../reference/equilibrage-palais-vivant.md) précise les conditions d’essai.

### Rareté et composition

En traversée normale, il n’y a qu’un nœud **Combat** hors boss. La rareté est
affichée sur chaque ennemi et indépendante du danger de la rencontre. Chaque
adversaire ordinaire a son propre tirage, stable pour la graine, la traversée,
le nœud et sa place dans la composition. Reprendre le nœud ou consulter son
aperçu ne relance aucun tirage. Le Majordome reste Rare avec ses deux
accompagnateurs Communs ; boss et atelier gardent leur fonctionnement dédié.
Les anciens libellés de rencontre Rare/Élite sont ramenés à Combat : aucun profil, groupe, bonus ni prime distincte. L’ancien niveau de danger d’un nœud ne pilote plus le combat ni le raccourci de l’Île des développeurs. Le profil de boss et la rareté individuelle restent indépendants.

| Rareté de l’ennemi | Chance par adversaire ordinaire | Bonus de statistiques |
| --- | ---: | ---: |
| Commun | 64,7 % | +0 % |
| Non commun | 22 % | +25 % |
| Rare | 9 % | +75 % |
| Épique | 3 % | +125 % |
| Légendaire | 1,2 % | +175 % |
| Chromatique | 0,1 % | +225 % |

Le bonus de rareté Chromatique est **+225 % au total** : il ne s’ajoute pas au bonus Légendaire. En victoire normale, chaque Chromatique vaincu
donne ses 30 Éclats du Palais et un **Éclat chromatique** garanti. Ce dernier
apparaît dans le **Butin bonus**, dans la Besace si possible ou au sol en cas de
manque de place. Fuite, défaite et entraînement ne donnent pas cette récompense.

Exemple : un boss épique avec six points de talent commence à 285 % de sa base en salle 1. Un ennemi légendaire au même niveau commence à 335 % de sa base. Le niveau et la rareté ne modifient pas les règles de portée et les bonus ne sont pas un effet temporaire.
## Compteur de dégâts

Dans le client natif, le compteur est réservé au mode développeur, activé explicitement par `-- --developer` au lancement. Le joueur ne voit ni le bouton en combat ni le bilan au verdict ; le journal de combat et la commande Continuer restent disponibles. La mesure interne du Game Engine reste inchangée. Les détails et l’export JSON ci-dessous décrivent la référence historique du client web.

**Compteur de dégâts**, à côté du journal, ouvre une fenêtre dédiée. Au verdict (victoire, défaite, fuite), elle est accessible via **Voir les dégâts**. Elle ne dépense aucune action et n’est pas soumise au Carnet de bord. Alliés et ennemis sont séparés ; les dégâts non attribuables sont consultables à part. Pour chaque combattant et technique, le total correspond aux **PV réellement retirés**, sans excédent sur un K.-O., dégâts simulés, soins ni variation de capacité. La garde absorbée est comptée séparément. Le détail distingue impacts directs ordinaires et critiques, dégâts sur la durée, ratés, esquives et immunités. Une zone ou une rafale peut donner plusieurs impacts. La vitalité perdue par redirection ou partage est comptée sur les vrais destinataires sans ajouter de dégâts à la cible épargnée.

Le Game Engine agrège les impacts résolus par combat, avant l’enregistrement de la commande. Les réactions à source explicite sont attribuées à leur auteur ; un effet périodique issu d’une seule source lui est attribué, même si ce n’est pas son tour. En cas de sources multiples indissociables, réaction sans origine certaine ou dégâts de même camp, le montant reste dans **Sans attribution** plutôt que dans les dégâts infligés par un héros. Le relevé du combat en cours est récupéré après rechargement et ne dépend pas du journal de la scène. Les combats anciens sans relevé et ceux modifiés manuellement par DevTools sont signalés comme partiels.

- **PV/manche** : PV retirés / nombre de manches entamées. Cette mesure ne dépend pas de la vitesse des animations ; c’est le repère à privilégier pour les tests d’équilibrage.
- **Export JSON** : relève les valeurs brutes et les conditions du combat pour un essai à l’identique, sans envoyer les résultats à un service externe. Il n’y a pas d’historique de tous les anciens combats dans cette interface.

Source : [agrégation](../../services/game-engine/src/Leds.GameEngine.Application/Runs/TacticalCombat/CombatDamageRecorder.cs), [fenêtre](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/DamageMeterDialog.vue), [comparaison de deux essais](../reference/verification-et-livraison.md#comparer-deux-configurations-de-talents).

## Courbe des dégâts directs

- Une compétence offensive utilise la puissance de la technique et les **statistiques effectives** : Attaque contre Défense pour une frappe physique, Attaque magique contre Défense magique pour un sort. Les bonus de rareté, de talents et d’équipement jouent à travers ces statistiques, sans être appliqués une deuxième fois au sort.
- À force et défense égales, y compris à 0/0, le jet moyen vaut la puissance de la technique. Quand l’attaque domine, l’avantage monte progressivement vers ×5 ; si la défense domine, on applique l’inverse. Pour deux valeurs non négatives, l’avantage avant inversion vaut `1 + 4 × |Attaque − Défense| ÷ (max(Attaque, Défense) + 20)`. Une Défense à zéro ne court-circuite pas l’Attaque et n’impose plus le jet maximal.
- Aucune variation aléatoire du montant : à statistiques et effets identiques, deux coups non critiques qui touchent donnent le même montant avant garde et plafonnement aux PV restants. Affinités, critiques, précision, esquive et protections gardent leur rôle. La prévision utilise la même courbe sans présumer un critique, un raté ni une esquive. L’attaque de base suit sa propre courbe d’atténuation. Chaque tick de DoT ou HoT et chaque pile attribuée à un lanceur peut critiquer indépendamment, selon son Focus au moment du tick, à ×1,6. Les soins directs de talents peuvent aussi critiquer ; les objets et le vol de vie proportionnel ne reçoivent pas de nouveau jet de soin. Les effets sans lanceur ne critiquent pas. Un effet défini en pourcentage de PV ne passe pas par la courbe des coups directs.
- Repère : **Frappe de bois massive** (puissance 20), Attaque 50 contre Défense 19 : **55** de base en dégâts fixes, puis **57** avec Terreur hors garde, critique et autres effets. Contre Défense 30 : **43** de base. Pour une puissance 20 contre Défense magique 0, passer de 35 à 70 en Attaque magique fait passer le jet moyen de **71 à 82** de base.

## Vérification fonctionnelle

- En traversée normale, comparer plusieurs salles et plusieurs rencontres : résidents propres à la salle, entre un et trois adversaires ordinaires, boss non confondus avec un tirage ordinaire.
- Tester la matrice sur les trois rangs, une attaque physique de zone, un sort non physique, un déplacement qui termine l’action et l’option Fuir depuis une position éligible. Avec Tapis Propre, comparer refus initial et attaque après Attendre, sans mouvement.
- Tester deux ennemis successifs, dont un provoquant une immunité et l’autre des dégâts. L’immunité doit apparaître au premier impact, les dégâts au deuxième. Vérifier aussi un soin, le journal, la description d’un sort puis la victoire ou la défaite.

## Sources de vérité

- [Génération d’une rencontre](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Combats/EncounterDrafts/CombatEncounterDraftGenerator.cs), [composition du groupe](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Combats/EncounterComposition/EncounterCompositionPolicy.cs).
- [Domaine de combat](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/TacticalCombat.cs), [rangs](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/SideBattleRank.cs), [ciblage et zones](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/SideBattleTargeting.cs), [commandes HTTP](../../services/game-engine/src/Leds.GameEngine.Api/Controllers/RunsController.cs).
- [Orchestration du rendu](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/liveBattle.ts), [journal](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/BattleJournal.vue), [verdict](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/BattleVerdict.vue).
- [Tests serveur de combat de côté](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Combats/Tactical/SideBattleTests.cs), [tests d’API](../../services/game-engine/tests/Leds.GameEngine.IntegrationTests/Runs/SideBattleEndpointTests.cs), [tests de lecture client](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/liveBattle.test.ts).

## Mise en scène des frappes

Le moteur identifie le mouvement de combat par métadonnée de présentation
(`visual`), sans changer la portée, la catégorie ou les dégâts. Il utilise
l’arme principale effectivement équipée pour l’attaque de base du héros et
les indications du sort / de l’ennemi pour les autres attaques, pas leurs noms
affichés. Le client garde une animation générique quand aucune variante n’est connue. Les techniques signatures ont des formes distinctes : onde verte issue de Mané et retombées par cible pour Jugement ; sa crête et son reflet sont projetés sur le sol par la même caméra que les combattants, cadran et distorsion pour Temps dérobé, feu et braises pour les bombes, fragments qui se resserrent pour Recomposition, fragments d’écriture qui quittent le sujet et convergent vers le livre de Thomas pour Analyste. La lecture se joue même si les dégâts sont évités ou immunisés ; le chiffre et son résultat restent indépendants. Érudition et Synthèse tactique reprennent l’écriture d’Analyste sous forme de feuillets, uniquement sur les cibles effectivement étudiées. Altération referme un prisme brisé ; Lien mutuel trace la liaison entre les deux partenaires réels. Chez Mané, Vengeance distingue la préparation du retour confirmé, Pitié marque la cible du coup et Amour fraternel combine soin et protection. Chez Mina, la miniature reste un signe de pose distinct de la détonation ; Sillage d’or distingue ses trois effets (soins continus, dégâts continus et protection de Mina). Bond dessine une trajectoire ambrée jusqu’au point d’arrivée ; Bond de rang sépare cette trajectoire des entailles sur les cibles effectivement touchées, jouées une à une. Rafale distingue ses coups par trois entailles, Dernier rempart forme un bouclier doré et Frénésie une aura de braises. La Révérence du Majordome sépare l’élan doré donné à ses alliés de l’impact violacé d’Effroi sur ses adversaires. Un peu de thé ? montre une vapeur verte pour le soin et une éclaboussure ambrée pour les dégâts. Le Veilleur lance sa lanterne bleue en arc jusqu’à sa cible. Une braise à côté de cette cible indique une brûlure réellement enregistrée ; elle s’éteint à son expiration ou au K.-O. et un tic ne relance pas le projectile. Toutes les techniques de héros et d’ennemis utilisent le même plan de sol : un motif au départ annonce la famille du sort, puis une empreinte sur le destinataire confirme l’impact. Les soins ont des courbes ouvertes, la garde un hexagone, les balayages de zone un réticule et les frappes des traits brisés. Les détonations, sceaux, apparitions et autres signatures gardent leur silhouette propre. L’Attaque et la Garde universelles gardent leurs propres gestes ; le marquage n’allonge ni Rafale ni les ripostes. Les particules sont procédurales et bornées par impact. Les effets locaux rétrécissent au fond et grandissent au premier plan selon la profondeur réelle de la cible, pas selon sa taille ou son rang tactique. Les chiffres gardent leur taille et les impacts restent séquencés. Sans animations, les motifs et l’onde projetée sont fixes. Un raté ou une immunité ne joue pas l’effet d’un coup confirmé.

Poing, griffe, épée et garde se lisent séparément. Dague, lance, espadon,
arc, arbalète, marteau, bâton et livre d’arme ont des mouvements distincts.
Dans le Hall, les techniques de la Sentinelle détachent des pierres autour de sa garde (Assise), resserrent des arcs violets sur sa cible (Onde d’arrêt) ou soulèvent des éclats à l’impact (Linteau). Avant le déclenchement du Sceau ou de la Porte, une fine fissure lumineuse pulse sur le rang menacé. Elle est projetée sur le sol et rendue derrière les figurines et les effets d’action, sans secousse ni changement de position. La fissure d’impact reste inchangée. Sans animations, la ligne au sol est fixe. Le Porteur de Plateau conserve son revers et son Pas glissé défensif. Service rapide et Grand service partagent le même lancer en arc. Seul Grand service rebondit vers la seconde cible déclarée, au rythme de son propre résultat. Les marques du Veilleur différencient Regard protecteur et son reflet, Inquisition et sa sentence, le Regard clairvoyant et Veille éternelle. Le reflet, la sentence et l’Héritage se dessinent seulement quand le moteur les applique. Si le Veilleur éteint les bougies du Hall, leur état change à l’impact confirmé sur lui, y compris si le coup lui est transmis par Regard protecteur. Une reprise conserve l’éclairage enregistré sans rejouer l’extinction.

Appel du Hall dessine un seuil doré aux pieds de chaque renfort au moment où le moteur l’installe : pas de seuil pour une place indisponible, ni de figurine ajoutée côté client. Alerte tactique distingue les alliés qui gagnent réellement de la garde des ennemis analysés qui reçoivent l’affaiblissement. Attaque mutuelle trace le geste de l’allié qui intervient jusqu’à la cible réellement touchée, sans refaire l’attaque d’origine.

Le Grand mannequin distingue sa frappe massive, avec un arc de bois et des échardes au vrai contact, de son balayage près du sol. Rotation mortelle suit la figurine qui tourne et marque chaque impact confirmé séparément. Le ralentissement laisse un cercle bas uniquement sur les cibles que le moteur a réellement ralenties. L’arrivée, les secousses et le rythme des impacts sont inchangés.

Le Mannequin d’essai, distinct du Grand mannequin, sépare la résonance de Grincement, le renfort de bois d’Arc-bouté, l’impact de Frappe de bois et le mouvement bas de Balayage. Sursaut mécanique montre un motif différent selon son registre et suit les cibles effectivement touchées, sans modifier la cadence de lecture.

L’Écho important suspend la présentation du combat, mais ne change jamais la résolution serveur. Le cartel central et son voile bloquent les commandes jusqu’à **Continuer**, même sans animations. Les autres messages de combat restent informatifs. Voir [L’Écho](050-interface.md#lécho--dialogues-du-palais).

Utilisé comme objet en combat, le **Reste de thé** montre une tasse fumante auprès du héros qui l’utilise, même sans PV manquants. Les ondulations et feuilles accompagnent uniquement les soins de PV confirmés, une cible après l’autre. Ce geste est distinct d’**Un peu de thé ?**, la technique du Majordome, et ne modifie ni la récupération, ni les cibles, ni les résultats du journal.

En mode animé, l’attaque de base de Mina invoque son ours devant la cible. Thomas ouvre son grimoire et projette un cristal turquoise. Le changement d’arme conserve ces deux signatures et les règles de l’arme équipée.

Les autres attaques natives distinguent la lame, le corps à corps sans arme et la griffe, ainsi que l’énergie du bâton, l’éclat du sceptre et le feuillet du grimoire. L’arc arme sa corde avant de tirer sa flèche ; l’arbalète recule au départ du carreau. Le projectile suit la cible annoncée, mais aucun impact n’est dessiné sur un tir raté, esquivé ou immunisé. L’arme portée sélectionne la silhouette ; aucune arme ne change de règle. Une action de Garde dresse son bouclier au gain confirmé, tandis qu’un coup absorbé fait réagir uniquement la garde du destinataire réel. La Contre-garde se prépare avec un chevron distinct ; lors d’une interception le motif suit le Porteur, et une annulation complète se lit comme une fermeture nette sans éclats. Ces marques n’ajoutent aucun délai entre les frappes.

La caméra reste fixe pendant les techniques. Le geste générique animé dure 736 ms en attaque de base et 960 ms pour un sort. Le tracé et le contact restent synchronisés en WebGL et SVG. Les invocations de Mina surgissent près de la cible, puis s’effacent. Le déplacement, la navigation et la lecture sans animation conservent leur cadence. Lors d’un coup fatal, les PV suivent le résultat du moteur. La figurine ennemie reste à sa place jusqu’à la fin des impacts de l’action, puis disparaît en 340 ms avant que son rang se resserre. Voir les [règles de présentation](../reference/atlas-effets-combat.md). La silhouette active, sa cible et l’éventuel
intercepteur passent devant le décor et les combattants inactifs pendant le
geste, sans changer de rang. Les tracés et chiffres d’impact restent au premier
plan dans la scène. Les menus et verdicts restent utilisables.
Les silhouettes de combat sont illustrées selon la direction peinte du Palier, dans toutes les salles et en entraînement. Le Tome Ouvert conserve ses pièces animées. Les effets et déplacements de présentation restent indépendants des illustrations ; les éléments d’exploration et les rangs réels ne se déplacent pas avec les silhouettes. Voir le [contrat des figures illustrées](../reference/combat-illustre.md).

Une Contre-garde présente d’abord la cible choisie par l’ennemi, puis déplace
visuellement le Porteur sur la trajectoire avant l’impact. Le Porteur encaisse
l’impact à la place de l’allié initial, sauf si Frénésie annule ce coup physique.
Si le moteur émet une riposte, elle enchaîne depuis la position d’interception
avant le retour du Porteur à sa place. La riposte de Seconde ouverture, elle,
ne détourne pas le nouveau coup : le journal montre d’abord l’allié touché,
puis la réaction du Porteur. Sans animations, les déplacements sont supprimés
mais les impacts et le texte du journal restent distincts.
Pour Dernier serment, un sceau doré confirme la préparation. Si le moteur
confirme l’annulation du coup, le sceau se referme sur le Porteur à sa position
d’interception. Si une riposte suit, son entaille se reflète au sol sur le rang
de l’attaquant. Chaque gerbe accompagne uniquement l’impact confirmé sur sa
cible, dans l’ordre du moteur, sans ajouter de pause.
Voir la [règle précise de Contre-garde](060-porteur-et-talents.md#contre-garde).

### Règles des Arts personnels

Un personnage peut détenir plusieurs Arts propres. Après déblocage de cette catégorie par le scénario, une invocation valide en combat consomme du mana et compte dans la limite initiale d’une utilisation par personnage et par combat, tous Arts confondus ; un Art donné ne peut jamais être invoqué deux fois dans le même combat selon la règle initiale. Un ciblage abandonné n’est pas une utilisation. Hors combat les utilisations sont illimitées. Les quatre Arts personnels figurent dans le registre ; leur raccordement aux commandes de combat attend la validation des effets individuels.


### Affinités élémentaires des états (lots Feu et Foudre Satyr)

Le catalogue `CampaignStatusElements` associe une identité élémentaire à chaque état, indépendante d'un éventuel modificateur d'affinité. Embrasement = Feu ; Friction, Paralysie et Marque Éclair = Foudre ; Poison et armure/griffe de pierre, colle pâteuse et tunnel = Terre ; Malédiction, Aveuglement, Illusion infinie et Disparition = Ténèbres ; Ébloui, Compassion (soins et blessure persistante), Confiance et protection de Compassion = Lumière ; bombes, traces, Contrecoup, Sillage d'or et états génériques = Neutre. L'aura brûlante de la Salamandre est déjà Feu.

Les dégâts périodiques utilisent le même profil défensif que les attaques (faiblesse ×1,5, résistance ×0,75), au déclenchement et avant l'arrondi cumulatif des piles. Pas de modification de la durée, du malus de caractéristiques, du soin ni de la cadence. Chaque pile conserve son origine et son jet critique ; les dégâts et soins cumulés partagent l'échéance initiale. La fiche de l'état indique son élément.

Les états de la branche Glace de Satyr (Stalactite suspendue, Armure de givre, Colosse de glace et provocation du Colosse) portent l'élément Glace. Terrain de glace réemploie le Ralentissement commun (−30 % de vitesse pendant 5 tours), sans redéfinir ni dupliquer cet état. La rupture du Colosse restitue une quantité fixe de dégâts encaissés, et non une seconde formule de puissance : le calcul global de réduction des dégâts reste à la frontière de réception des impacts.


### Règle transverse des animations d’état

Chaque clé d’état possède une seule animation persistante commune au jeu, indépendante du sort, du lanceur, de l’ennemi et de la scène. Les stacks ne créent pas de nouvelles animations. Sur chaque combattant vivant, le rendu sélectionne une seule clé d’état décorative pendant deux secondes, puis passe à la suivante dans un ordre stable, en boucle. Les icônes et les durées des états restent toutes visibles indépendamment du relais. Les états expirés disparaissent immédiatement ; le relais ne modifie ni les effets ni leur durée de combat. Les avertissements d’attaque différée, effets de terrain et changements de posture imposés par la mécanique (intouchable, immobilisé, etc.) restent lisibles : ce ne sont pas des animations décoratives concurrentes.

Embrasement est toujours représenté par trois petites flammes peintes aux pieds du combattant, avec le même atlas et le même ancrage quelle que soit sa source. Un autre dégât périodique générique ne doit pas prendre l’apparence d’Embrasement par défaut. Les nouveaux états doivent entrer dans ce catalogue partagé, sans reproduire une animation persistante dans le code spécifique d’une compétence.

Les sorts de carte déclarent leur camp cible (tous les ennemis ou tous les alliés), partagé entre sélection, résolution et prévision. Les anciennes techniques de carte explicitement scénarisées gardent leur contrat. Le bonus de dégâts de Feu utilise l’élément résolu dans la matrice élémentaire actuelle, pas un mot contenu dans la clé du sort. Les contributions multi-statistiques des états composés proviennent du catalogue commun, et les effets ordinaires utilisent la résolution partagée : Galvanisé (+10 % aux deux attaques), Embrasement (malus de l’attaque physique par cumul), Malédiction (vitesse) et Armure de givre (défenses). La prévision et la résolution de la garde utilisent le même partage, incluant la portion de garde ignorée.
