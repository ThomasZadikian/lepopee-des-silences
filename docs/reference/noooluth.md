# No’Ooluth · exploration régionale native

La direction retenue le 26 décembre est un territoire continu peint en aquarelle clair-obscur, avec des reliefs et des chemins qui se rencontrent, une seule scène de jeu et une carte fixe progressivement révélée. Les noms de biomes sont provisoires : seules leurs clés stables servent aux données de progression.

> **Plan directeur** : [Les douze traversées](noooluth-douze-traversees.md), validé le 26 décembre, est désormais la référence de conception de la forêt future. Le présent document décrit la construction native déjà effectuée, et non les 34 secteurs cibles.

## Géographie et production artistique
- Six biomes de trois à quatre lieux (20), neuf espaces de transition véritables et une grande capitale : 31 lieux nommés avec le Bassin suspendu. La capitale a deux plaques techniques raccordées sans changement de région (32 plaques jouables et 17 reliefs décoratifs). La cité est au pied du massif entre la canopée et la mer des racines. Le Palais reste inaccessible ; aucune marche vers le sommet. Les secteurs ne sont pas des cartes séparées à franchir par une porte.
- Le référentiel `apps/game-desktop/assets/noooluth/world.json` contient les coordonnées globales, les origines/rectangles des peintures, les polygones praticables, les liaisons, les voies hautes, les rampes, les objets, les découpes, les eaux et les repères de l’atlas.
- Les peintures de base sont des planches propres (ni héros, ni HUD) de 1 672 × 941, converties en WebP, composées à 2 800 × 1 575 unités de monde. Le territoire logique fait 18 400 × 10 455 unités. Le Porteur reste petit et conserve sa planche canonique. Les 36 passages actuellement intégrés ont des routes peintes centrées avant la composition, des zones d’appui au sol de part et d’autre et un recouvrement progressif ; l’architecture permet d’étendre le territoire sans changer de scène. Les reliefs décoratifs infranchissables comblent les interstices visuels sans ouvrir de chemin. Les jointures locales restent un point de contrôle artistique, distinct de la continuité de la collision.
- Le sol, les troncs et les appuis restent fixes. Les 16 groupes du rendu régional : **Lointains, CanopéeLointaine, SolPeint, Liaisons, Eau, DétailsSol, SousBois, RochesRacines, Ombres, FloreBasse, OcclusionTroncs, Porteur, FloreHaute, PremierPlan, Lumières, Particules**. Les objets transparentés (flore, organismes rouges, roches, racines, éléments urbains) et les découpes sont ancrés à leur pied. Certains plans n’existent que là où leur contenu est pertinent, par exemple l’eau.
- Les 25 objets indépendants de la forêt et de la cité (232 placements, 202 découpes et 28 masques d’eau à ce jalon) sont stockés dans `props/`. Les placer avec un diamètre d’empreinte au sol, sans déduire une collision de la hauteur entière de leur silhouette. Les éléments rigides ne se déforment pas au vent.
- Le plan `noooluth-layout.json` fixe les raccords et repères du territoire. `python scripts/validate-noooluth-world.py` contrôle les ressources, raccords et appuis du manifeste. En cas de modification, corriger la peinture et les polygones correspondants, pas déplacer le pied du Porteur pour masquer une incohérence. Les marques de navigation suivent les tracés globaux.

## Profondeur de la jungle · lot 3

La caméra déplace les textures des découpes de canopée lointaine dans la limite de 17 unités. Le décalage revient à zéro au bord du polygone. Les frondes souples du premier plan suivent le mouvement inverse autour de leur point d’attache. Une liane reste suspendue par le haut. Les objets bloquants et les arbres conservent leurs positions. La brume et les percées lumineuses se déplacent à deux vitesses. La couleur dépend du climat local et de l’heure. Les rayons disparaissent en pleine nuit, pendant l’orage et dans l’obscurité.

Quand la profondeur du décor le place devant le Porteur, un masque doux centré 46 unités au-dessus du pied préserve la lecture du visage et du buste. Seule la partie du décor qui recouvre cette zone perd en opacité. Les appuis, les hauteurs, les sauvegardes et la planche de marche restent inchangés.

Le lancement avec `--no-parallax` conserve le vent et les effets locaux. `--reduced-motion` coupe aussi la parallaxe et applique le masque immédiatement. Ces deux options passent après le séparateur `--` de Godot.

Pour comparer les plans sur le même trajet, associer `--noooluth-preview` à `--noooluth-depth-view=sol`, `=troncs`, `=premier-plan` ou `=brume`. Chaque vue garde la peinture de base, les raccords et le groupe du Porteur. La vue brume inclut la canopée lointaine et les lumières. Sans filtre, les seize groupes sont disponibles.

Le scénario `--noooluth-regional-smoke` vérifie le passage devant et derrière une fronde de la canopée, ses attaches, la stabilité des troncs et du sol, l’extinction nocturne et le retour de caméra. Le marqueur `NOOOLUTH_DEPTH_OK` indique le mode testé. Le test sans affichage contrôle les transformations et les paramètres des shaders. L’appréciation du contraste et de la fluidité demande une passe graphique en jeu.

## Comportements
- Une seule scène Godot, caméra de suivi douce et échelle normale, exploration au clavier ZQSD/flèches ou clic. L’orientation de la caméra ne modifie pas les coordonnées de sauvegarde.
- Les régions voisines sont instanciées/préchauffées autour du cadrage et les autres libérées. Le tri d’occlusion se fait par le point d’appui et la hauteur logique ; les rampes autorisent les changements de niveau. Les passages restent bidirectionnels ; l’itinéraire automatique conserve une petite marge sur les bordures. Les 36 raccords ont des appuis réciproques vérifiés dans le moteur, et le massif central inaccessible est une peinture continue unique répartie sur les plaques décoratives.
- Belvédères facultatifs : contemplation d’une vue peinte puis retour à la même position. Pas de zoom manuel.
- Carte du Carnet et mini-carte orientée nord : même fond fixe, découverte progressive sauvegardée, tracés/noms/marqueurs indépendants. Les accès pourront être ouverts, temporaires, fermés ou inconnus. Le décor n’est pas régénéré lorsque le climat change.
- L’Acte II conserve la nouvelle illustration de chapitre autorisée (colosse distinct de l’Œil et du Palais). Le dernier checkpoint du corridor reste récupérable et les sauvegardes antérieures sont conservées. Le sous-état v1 du prototype forestier (9 plaques) est accepté et repositionné lors d’une reprise explicite sur un appui légal du même biome, avec inventaire, connaissance de l’atlas et événements conservés. Le sous-état courant est v4 (climat, connaissances, ouverture narrative achevée et absence d’Hizumi).

## Périmètre du jalon
La ville n’a encore aucun PNJ définitif. L’ouverture narrative et l’enlèvement sont raccordés ; aucun combat forestier, campement, événement régional scripté ni système astronomique n’est imposé par ce lot. Les événements du monde constituent une catégorie distincte des Découvertes et de la quête principale ; leur progression sera persistante. La représentation prévue des états de chemins ne prétend pas simuler leur cause. Les six états météo font désormais partie du territoire canonique. Les 20 sous-zones remaniées et leurs 30 variantes structurelles modifient les surfaces, les collisions, les hauteurs, l’eau et l’accès cartographique, avec des repères de découverte distincts. La campagne entre directement dans ce terrain, en accalmie, et sauvegarde l’état climatique, les découvertes et les routes connues. Le contrôle F8 est réservé au mode de développement ; le calendrier astronomique, la prévision et les campements restent à définir. Aucun autre terrain bêta jouable n’est conservé. Voir [exploration climatique](noooluth-exploration-climatique-lab.md).

## Vérification
Compiler `apps/game-desktop/InfiniteWay.csproj`, importer les ressources Godot, lancer les vérifications natives du monde et de la cartographie, puis le parcours de fin du prologue et la reprise d’une archive antérieure. Regarder les captures de chaque secteur, contrôler les raccords et les chemins hauts/bas ; les contrôles de collision n’établissent pas à eux seuls la qualité d’une jointure peinte. Vérifier également l’accès aux modes réduits, le cache et le rendu sur le PC cible avant de publier.

### Plans de travail
Le mode développeur `--noooluth-world-capture=<chemin>` rend toutes les plaques ensemble, sans HUD ni personnages, jusqu’à 6 000 pixels de large pour 18 400 × 10 455 unités. Il journalise les 155 ancrages projetés (centre et quatre coins) dans l’atlas fixe. Ne pas utiliser ce mode de chargement intégral pendant une session joueur. Les tracés du plan de repérage sont des aides de conception et ne deviennent jamais une grille en jeu.

Fiche de reprise et état consolidé : [No’Ooluth pour Astra](noooluth-reprise-astra.md).

Voir [la passe sur les appuis et les propositions de traversée](noooluth-audit-passages.md).

## Bassin suspendu — extension de la forêt

Le bassin d’Astra est intégré au territoire continu plutôt qu'en scène autonome. Il occupe l'emplacement décoratif `scenic-1-4` (devenu `basin`, marais de verre) entre T1 et T4. Les deux peintures des seuils ont été retouchées pour que les chemins rejoignent réellement la rive et les racines hautes. Le territoire reste de 18 400 × 10 455 : **31 lieux, 32 plaques jouables, 17 reliefs décoratifs, 36 raccords bidirectionnels**. Le porteur conserve son charset, sa vitesse de 132 unités/s et l'éclairage natif ; la campagne, Hizumi et le calendrier ne changent pas.

| Climat | Appuis du bassin et observation |
| --- | --- |
| Accalmie | Berges autour du lac ; lèvre de tuf |
| Gel | Traversée directe sur la glace ; étoile de givre |
| Sécheresse | Cuvette et rampes ; cage fossile |
| Orage/crue | Berges immergées, racines hautes ; observation des racines |
| Obscurité | Frondes réactives, deux passages et feuilles flottantes ; fleur de l'îlot, pouponnière, halte des noctuelles |
| Transition | Reflux, banc de sable ; ammonite |

Les six peintures de la démonstration et trois planches alpha sont conservées dans `assets/noooluth-bassin/`. Les variantes de terrain dérivent de `relief.gd` et `chenaux.gd` de l'archive « NoOoluth-Nuit-Godot.zip », transposées aux coordonnées de la campagne. Les deux bits nocturnes (0 à 3) déterminent simultanément le registre de collision, les routes temporaires et les observations. Les frondes s'ouvrent à l'approche des deux extrémités, en 2,3 secondes, immédiatement en mouvement réduit. Le clic sur un chemin fermé fait d'abord marcher vers son seuil ; le clavier reprend la main. Le script GDScript `habitat.gd` ne possède aucune règle de déplacement ni sauvegarde : il anime seulement les planches d'Astra dans les groupes eau, flore, premier plan et lumière. Les autres cartes gardent leurs effets natifs.

Un changement de climat sur un appui incompatible attend un appui commun avec l'accalmie. La carte ne promet pas d'appui avant son ouverture. Le repli à pied est indiqué, et E permet d'emprunter ce chemin (R reste réservé aux Arts) (la demande F8 de développement peut être annulée avec Échap). Une reprise restaure le climat courant, le pied, les appuis nocturnes ouverts et les observations, sans restaurer une demande de bascule non appliquée. Une nouvelle nuit réinitialise les frondes, pas les découvertes. Les observations sont consultées avec E ; aucun butin ou événement narratif additionnel n'est créé. On n'a pas ajouté de cycle des astres ni d'ennemis.

Contrôles : `--noooluth-basin-smoke` vérifie les quatre variantes nocturnes, six climats, passages aller-retour, observation, crue différée, archive manuelle et reprise réelle du chapitre, repli sans téléportation et reprise sur une feuille temporaire. `--noooluth-regional-smoke` étend les vérifications régionales à 21 zones adaptées, 50 observations et 36 raccords. Le test d'export Windows est dans la CI ; le rendu doit aussi être contrôlé sur machine graphique.

Les planches de feuilles, frondes et animaux WebP sont sans perte (les pixels visibles et leur alpha ont été comparés aux PNG du ZIP). Les paramètres d'import avec mipmaps sont versionnés pour garantir la même filtration dans le build Windows. L'ordre des plaques place le bassin après T1 et T4 : le chevauchement nord et ouest est progressif, sans couture droite. La preuve de parcours a détecté un point isolé refusé par le calcul de rayon de Godot à plus de vingt unités du bord réel ; le test de parité semi-ouvert en double précision corrige cette anomalie sans agrandir artificiellement le masque.

## Assemblage complet des douze traversées (lot local)

Deux plaques jusqu'alors décoratives sont devenues des lieux jouables : le Lit des ammonites et la Voûte vivante. Chacun possède six peintures et variantes structurelles ; les raccords voisins ont été peints et réécrits dans leurs appuis respectifs. Le monde conserve sa taille de 18 400 × 10 455 unités, 34 plaques nommées (dont l'extension technique de la capitale), 38 raccords permanents et 12 passages climatiques. Les petites plaques techniques alpha et le relais nocturne ne sont pas des lieux supplémentaires de l'atlas.

Le catalogue `assets/noooluth-traversals/passages.json` contrôle les tracés, l'état cartographique et les surfaces physiques simultanément. Le rendu alpha masque les anciens avant-plans et reflets à l'endroit exact où une traversée peinte apparaît ; les hauteurs sont réglées par le sol et les rampes, pas par l'image. Le test `--noooluth-traversals-smoke` balaie les vrais tracés dans les deux sens, sans détour artificiel ni téléportation.

La transition climatique se produit désormais sur les secteurs non occupés, en conservant localement un appui incompatible le temps de son évacuation. Les secteurs porteurs et les extrémités d'une traversée technique occupée restent protégés. L'état demandé, les secteurs retenus, les frondes ouvertes, le pied et la connaissance sont persistés dans la version 5 de la progression (versions 1–4 reconnues). Ce contrat remplace la deferral globale décrite dans le lot initial du bassin.

Les trois astres disposent d'une horloge et d'un modèle de prévision jouable : intégration numérique d'une configuration particulière à trois masses égales proche d'une figure en huit, perturbée légèrement, puis irradiation et inertie thermique classées dans les six états. Ce n'est pas une solution générale du problème à trois corps ; les seuils météorologiques sont un calibrage de fiction. Une heure vaut initialement 90 secondes de véritable exploration, avec trois heures initiales d'accalmie et des états d'au moins deux heures. Le temps ne progresse pas pendant un dialogue ou un repli obligatoire. Les estimations sont limitées à sept jours, disponibles après découverte de la cité ; aucune présentation de prévision avant cette étape. Six abris sur des sols communs à tous les climats autorisent l'attente de 2, 6 ou 12 heures, sans téléportation ni règle de régénération inventée. L'économie de survie et le scénario des habitants restent à écrire. Aucun changement de mécanique du colosse.

## Exploration libre après Moteno — lots 0 et 1

La sortie du laboratoire est sous l’arche sud du rez-de-chaussée. Marcher vers le sud, cliquer sur l’arche ou appuyer sur E à proximité ramène dans la cité. Le briefing déverrouille les sorties de la cité, pas les contraintes naturelles liées au climat. À l’hôtel, la zone de descente à l’étage se limite aux premières marches, au nord du tapis. Le tapis reste traversable.

Le décor et les prévisions partagent les mêmes demandes de textures. Le décor active les secteurs à 160 unités de la vue, les conserve jusqu’à 320 et anticipe les textures jusqu’à 850. La légende de région se stabilise sur un quart de seconde. La collision, la position sauvegardée et les découvertes utilisent immédiatement l’appui réel. La marche teste les deux sens de glissement. Si le jeu ne peut départager deux déviations, il laisse le joueur choisir plutôt que de le pousser de côté.

### Commandes du client natif

GameControls enregistre les raccourcis communs dans InputMap avant la première saisie. Les lettres utilisent la disposition logique du clavier. Les raccourcis contextuels du combat restent gérés par SideBattle.

| Contexte | Touches | Usage |
|---|---|---|
| Exploration | ZQSD, WASD, flèches | Marcher. Le clic reste disponible. |
| Interaction | E | Parler, examiner, franchir un seuil ou suivre le repli signalé au bassin |
| Conversation | E, Entrée, Espace ou clic | Lire la suite. Échap ne valide pas une réplique. |
| Cité | Tab | Changer d’interlocuteur si plusieurs sont à portée |
| Exploration | C, R, M, F5 | Carnet, Arts, carte de No’Ooluth et sauvegarde selon disponibilité |
| Atlas | Survol, Tab, Maj + Tab | Examiner un seul repère connu à la fois |
| Menus | Échap | Revenir ou fermer. En exploration libre, ouvrir le menu. |

Le chapitre Commandes rassemble aussi les raccourcis de combat. Les pistes narratives futures doivent suivre la progression connue. Pour la carte, préférer un pictogramme dans la légende et ne révéler les précisions qu’à la demande. Aucune localisation d’Hizumi n’est ajoutée.

### Contrôles de régression

Lancer les scénarios Godot avec des données de test isolées. Contrôler aussi les journaux, car le code de sortie seul peut masquer une exception native.

- `--title-smoke` et `--desktop-flow-smoke` pour les touches, les onglets, les retours entre cartes et la conservation de l’inventaire.
- `--noooluth-preview` avec l’un des scénarios `--noooluth-lab-smoke`, `--noooluth-hotel-smoke`, `--noooluth-cartography-smoke`, `--noooluth-traversals-smoke` ou `--noooluth-regional-smoke`. Vérifier les interactions, le filtre des repères, les parcours aller-retour et les 30 changements de climat.
- Sur Windows, mesurer séparément les temps d’image à froid et à chaud sur plusieurs franchissements. Les tests hors écran ne valident ni la fluidité ni la perception des seuils.

## Pistes après Moteno · lot 4

Le chapitre **Pistes** du carnet apparaît à la fin du tutoriel de carte. L’objectif garde la recherche d’Hizumi en tête et affiche la piste choisie ou la dernière observation. La consigne de Moteno reste accessible. Une observation de terrain ne donne aucune indication nouvelle sur la position d’Hizumi.

| Rubrique | Condition et contenu |
|---|---|
| Dernier indice | Le carnet présente en premier la dernière découverte enregistrée. Les notes précédentes et le conseil de Moteno restent consultables. Au Bassin, l’action Observer reste nécessaire. |
| Passages à revisiter | Le carnet reprend les traversées saisonnières déjà repérées et leur état réel sur la carte. Seul un point de la portion observée peut porter l’épingle. |
| Abris découverts | Un abri apparaît quand le joueur connaît sa région et la case de carte correspondante. Le carnet rappelle les durées de repos. |

Dans **C → Pistes**, choisir une rubrique puis utiliser Précédent ou Suivant si plusieurs fiches sont disponibles. Tab et Maj + Tab parcourent les commandes, Entrée valide. Épingler, déplacer ou retirer le repère ne modifie ni le trajet ni le brouillard. Une seule épingle apparaît sur l’atlas et la mini-carte, avec une entrée dans la légende de l’atlas. Le survol ou Tab donne le détail.

Les champs facultatifs `LatestObservation` et `Pin` de la progression conservent l’identifiant de la dernière observation, celui de la piste choisie et la saison lors du choix. La reprise recalcule la visibilité et l’accès depuis le terrain. Si la saison diffère, la fiche indique les deux saisons. Une découverte ultérieure conserve le choix du joueur. Les anciennes archives gardent leurs observations sans qu’un ordre chronologique soit déduit de leurs identifiants.

Le scénario `--noooluth-preview --noooluth-lab-smoke` vérifie le verrou du chapitre, les boutons, la sortie à pied, la carte, le déplacement de l’épingle et la reprise d’une archive manuelle. Des positions de test servent à comparer un abri caché, une observation et une traversée avant et après fermeture. Les marqueurs attendus sont `NOOOLUTH_TRAILS_OK` et `NOOOLUTH_TRAIL_ARCHIVE_OK`.

### Rencontres en exploration

Les scénarios d’écologie et du Passage couvrent les réactions de la faune, l’observation et la reprise du déplacement. Le combat du rêve de Mina a son propre déclencheur scénaristique. Aucun parcours complet de combat libre contre la faune avec récompense et retour sur la carte n’est raccordé à ces observations. Le lot 4 conserve ces comportements.

## Paramètres et accessibilité · lot 5

Ouvrir **Paramètres** depuis l’écran titre ou le menu de pause de No’Ooluth. Le panneau se parcourt au clavier avec les flèches ou Tab et Maj + Tab, et à la souris. Entrée ou Espace active la commande choisie. **Appliquer** valide les modifications. **Par défaut** prépare une réinitialisation qui reste annulable. Échap interrompt d’abord une affectation en cours, puis ferme le panneau sans enregistrer.

| Réglage | Valeur initiale | Effet |
|---|---|---|
| Volume général | 100 % | Variation par pas de 10 points. À zéro, le jeu devient muet. |
| Mouvements réduits | Non | Atténuation des animations et des mouvements de caméra. La parallaxe reste suspendue tant que ce mode est actif. |
| Parallaxe de la jungle | Oui | Décalage des plans pendant la marche, indépendant des appuis et collisions. |
| Contraste renforcé | Non | Textes et cadres communs plus clairs, tracés de carte plus épais et opaques. |
| Dialogues instantanés | Non | La page s’affiche en entier. Le joueur garde la main sur le passage à la suite. |
| Carnet, Carte, Arts | C, M, R | Choisir trois lettres distinctes. Les lettres de déplacement et E restent réservées. |

Les quatre états de passage utilisent des traits distincts sur la carte et dans la légende, quel que soit le contraste. Le carnet et les aides d’exploration reprennent les touches choisies.

Les préférences sont locales à l’installation Godot et communes aux parties. Le jeu remplace `user://preferences.json` après écriture d’un fichier temporaire. Si le fichier est absent ou invalide, les réglages initiaux s’appliquent. Les options de lancement `--reduced-motion` et `--no-parallax` ont priorité pour la session sans écraser les choix mémorisés.

Les tests natifs ignorent le fichier utilisateur. Le scénario `--title-smoke` vérifie les conflits de touches, la validation, l’annulation, la persistance dans un fichier isolé et le retour aux valeurs initiales (`PREFERENCES_OK`). Le scénario `--noooluth-lab-smoke` vérifie que changer les paramètres en pause conserve la position, les découvertes de la carte, l’écologie et la progression (`PREFERENCES_FOREST_OK`). Le scénario `--noooluth-cartography-smoke` compare les quatre motifs de la légende.

## Expérience de l’expédition · lot 6

Le moteur de progression de la campagne narrative se trouve dans `services/game-engine/src/Leds.GameEngine.Application/Progression`. Les points gagnés restent en réserve jusqu’à la validation du joueur dans le carnet. Le mode d’entraînement, les prévisualisations, le rêve de Mina et les traversées historiques du Palais ne versent rien dans cette réserve.

### Présentation des gains

À la victoire dans la Clairière, la Folie ou la Grotte, un lavis indigo découvre les portraits et le fil doré de chaque participant éligible. Le réglage de réduction des mouvements affiche directement le résultat. Le moteur calcule un aperçu sans inscrire de reçu. **Tab** ou le bouton de détail affiche la base commune, le bonus individuel, le total et le nombre de points disponibles. **Entrée** ou **Continuer** termine le combat et laisse la transaction de victoire enregistrer les gains une seule fois.

Une découverte affiche son nom et la part de la jauge ou le montant fixe accordé. La notification attend le retour des commandes d’exploration et se place sous la mini-carte à No’Ooluth. Tant qu’un nouveau point est annoncé, le raccourci configuré du carnet et le bouton Carnet ouvrent la fiche du premier bénéficiaire ayant franchi un palier. Une étoile signale les autres personnages disposant de points. La notification est temporaire et ne fait pas partie de la sauvegarde.

La page Statistiques résume le niveau de combat et la jauge. Dans Talents, le joueur consulte le talent inné, les points et les choix accessibles. Il peut préparer plusieurs choix ou redistribuer ses points. **Valider** applique la sélection au personnage et déclenche la sauvegarde de la scène. **Retour**, **Échap**, le changement de fiche ou la fermeture du carnet abandonnent le brouillon.

### Seuils et talents

Chaque héros conserve son propre solde. Les seuils de la première courbe sont 1 000, 2 000, 3 500, 5 500, 8 000, 11 000, 15 000 et 20 000 XP. Une attribution peut franchir plusieurs seuils. Chaque seuil donne un point. Au dernier seuil configuré, le surplus reste en réserve et les pourcentages utilisent le dernier coût connu.

Le nombre de seuils franchis ne participe ni au calcul des caractéristiques ni au niveau des ennemis. La sélection passe par `HeroTalentTrees.ValidateSelection`. Les anneaux investis et les talents héroïques coûtent un point chacun. Le talent final automatique ne coûte aucun point supplémentaire. Les effets et le niveau de combat restent ceux de l’arbre existant. La sélection peut être révisée gratuitement hors combat. Les combats de groupe du prologue transmettent les choix à la fabrique de combat existante.

### Attribution

Le loup du tutoriel vaut 30 XP de base, le Veilleur 35, la Particule 25 et la Salamandre géante 200. Le niveau applique un facteur de 1 + 0,15 × (niveau − 1). Les coefficients de rareté, du commun au chromatique, valent 1, 1,25, 1,75, 2,25, 2,75 et 3,25. Le moteur arrondit chaque ennemi puis la somme bonifiée de chaque héros, les demis vers le haut. Les créatures invoquées après le début du combat sont exclues.

Le groupe ne partage pas un pot commun. Un héros vivant au départ ou réanimé garde son gain même s’il tombe ensuite. Le moteur utilise les impacts effectifs et les sources des effets périodiques. Une part égale des PV et de la garde adverses initiaux ou un quart de la vitalité maximale moyenne des alliés permet d’atteindre le plafond de 30 %. Les actions de soutien complètent ce score selon les événements observables. Une analyse est créditée une fois par espèce et les protections attendent une absorption ou un impact. Les objets suivent leurs effets. L’ouverture de l’inventaire et les soins sans effet ne rapportent rien. Seules les victoires confirmées par le parcours narratif inscrivent un reçu.

Les objets sous le Voile valent 1 % du coût du palier en cours. Les inscriptions majeures et les observations volontaires ordinaires du Bassin valent 2 %. La bénédiction, le déplacement du rocher et l’ouverture du coffre de la Faille valent 3 %. La fleur de l’îlot, la pouponnière et la halte des noctuelles valent 4 %. Le retour du crayon à Basile vaut 100 XP fixes. Les observations régionales automatiques ne donnent rien. Le camp suit le recrutement, le Bassin exclut les absents et le cristal de l’hôtel concerne le Porteur seul.

### Sauvegardes et vérification

Le bloc facultatif `Bag.Experience` du point de reprise conserve les soldes, les talents et les reçus de victoire et de découverte. Le total et les seuils déterminent les points acquis. La sélection détermine les points dépensés. Le chargement contrôle leur cohérence. Les anciennes archives démarrent sans XP rétroactive et gardent leurs découvertes et objets déjà consommés. Une évolution de la courbe affectant les soldes sauvegardés exigera une migration versionnée.

Le scénario `--experience-smoke` couvre les coefficients, les soldes, les investissements et des événements de contribution simulés. Il exerce aussi la notification et les boutons du carnet sur une partie de test qui place Hizumi à 990 XP. Les parcours de la Folie et de la Grotte demandent le tracé du bilan à trois instants, ouvrent le détail avec Tab, le referment au clic et poursuivent avec Entrée. Les scénarios `--desktop-flow-smoke`, `--folie-encounter-flow-smoke` et `--grotte-flow-smoke` vérifient les gains dans les combats joués par le moteur. Les scénarios de l’hôtel et du Bassin vérifient les bénéficiaires et la reprise nocturne.

## Lot 7.1 · Le rivage absent

Après le briefing de Moteno, la piste facultative commence au premier relevé. Elle laisse intactes la piste d’Hizumi et son épingle. Les trois empreintes se superposent automatiquement, quel que soit leur ordre.

- Au Bassin suspendu, suivre la ligne de mousse jusqu’au pilier nord. En sécheresse, depuis la cage fossile, rejoindre la côte suivante vers l’est. La Télékinésie de Mina soulève la règle pour son coût normal de 10 PM. Le pilier fournit gratuitement le même relevé sous les six climats.
- Comparer les écorces au nord des Berges ou à l’est du Marécage. Une seule des deux marques suffit. La seconde reste consultable.
- À l’entrée ouest du Lit des ammonites, relever le raccord entre la gravure et la coquille. Les traits racontent les gestes des gardiens des eaux. L’existence d’une mer reste une hypothèse.

Utiliser E ou cliquer à portée. Le chapitre Pistes du carnet conserve les empreintes. Le dernier relevé donne une Broche isolante du catalogue et débloque le bouton du rivage dans le grand atlas (E ou clic). Les pointillés se limitent aux cellules déjà observées. La mini-carte, les passages et les gains d’expérience des observations climatiques restent inchangés.

La sauvegarde utilise l’événement régional `old-shore`. Son champ `Step` conserve les bits 1 (échelle), 2 (Berges), 4 (spirale) et 8 (Marécage). Le passage à l’état résolu accorde l’objet une seule fois. La visibilité choisie pour le calque reste locale à la scène. La connaissance du tracé persiste. Les Nacrelles apparaissent sous la glace de la vasque sans ouvrir de chemin. Le sillage des Léviathins respecte la réduction des animations.

Le scénario `noooluth-lab-smoke` utilise des positions de test après la sortie réelle du laboratoire. Il vérifie les lectures dans les deux sens, le coût de l’Art, le retour au carnet, le calque, la restauration des données et la récompense unique. `noooluth-basin-smoke` contrôle les appuis saisonniers et parcourt les côtes fossiles avec le moteur de déplacement. `noooluth-ecology-smoke` contrôle le circuit sous la glace par rapport à la vasque en eau. En recette graphique, vérifier le contraste des gravures, les sillages, le texte du carnet et le calque aux limites du brouillard.

## Lot 7.2 · Le Guette-vase

Après le briefing de Moteno, en accalmie et en transition, suivre la rive nord du Marécage (D2) depuis le pont de racines vers les pierres de l’ouest. Deux Longues-Aigrettes suspendent leurs plongeons à proximité du chasseur. Les narines et le remous signalent sa position. E ou un clic à portée ouvre le choix de Mina. S’écarter est le choix initial. La marche seule ne déclenche aucun combat.

Le nid parmi les roseaux à l’ouest se rejoint librement. Satyr y interprète la fente d’une mue. Ce savoir est accessible avant de combattre et reste consultable après la victoire. Aucun marqueur permanent ni gain d’XP supplémentaire ne s’ajoute à la visite. La disparition du chasseur et la lecture du nid sont deux événements locaux indépendants, `marsh-hunter` et `marsh-nest`.

### Rencontre facultative

Le combat scénarisé utilise le groupe du laboratoire, son équipement et ses ressources. Le Guette-vase commun a 164 PV et une base de 65 XP pour cette première calibration. Au premier temps, il annonce le rang qui contient le plus de héros vivants. À égalité, la priorité va au rang le plus proche de l’avant. Au tour suivant, il frappe les occupants actuels du rang annoncé, sans changer de cible si celui-ci est vide. Sa défense physique passe de 6 à 1 jusqu’au prochain affût. Analyse révèle ce rythme. Les dégâts utilisent la protection et la garde existantes.

La sauvegarde d’avant-combat fournit une copie de travail. Une défaite ramène le joueur au point de départ avec ses anciennes ressources. Une victoire conserve les dépenses, l’Analyse effectuée et l’XP individuelle du lot 6. Elle accorde une seule Plaque souple, équipement de poignet hors boutique (+1 en défense et +2 en garde) qui utilise le pictogramme des brassards. Aucun changement de la Salamandre ni des autres rencontres.

### Recette

Le scénario `noooluth-lab-smoke` place le groupe sur la rive après le briefing, puis utilise le déplacement réel jusqu’au nid et au retour. Il vérifie la renonciation, l’Analyse, le changement de rang, la défaite et le combat natif jusqu’à la victoire. Il contrôle la restauration du résultat et le refus d’une deuxième rencontre. La suite écologique vérifie les appuis des deux oiseaux. En recette Windows, vérifier la lisibilité des remous, les poses de l’oiseau, l’ancrage de la figurine et l’annonce du rang sur le décor du Marécage.

## Lot 7.3 · Le sentier des petits

Après le briefing de Moteno, la lanterne penchée à proximité du Premier toit (G4) signale la réserve des éclaireurs. Le premier examen donne une herbe médicinale et un dessin plié. Utiliser E ou cliquer à portée. Le chapitre Pistes du carnet conserve les indices et permet de consulter séparément le rivage du Bassin et le sentier de la Canopée.

- À la Lisière, les grands pas reviennent vers le sud devant les ronces. Cette lecture facultative permet de se réorienter. Le gué reste fermé dans les six climats.
- Dans la clairière (G3), à l'ancien emplacement du dormeur, regarder les tiges depuis un bord latéral de la flaque ou utiliser le Voile à portée. Le premier itinéraire est gratuit. Le second conserve le coût normal de l’Art.
- À la fourche (T1), les petites empreintes vont au nord vers les Berges (D1). Les grandes contournent l’eau par l’est. La piste peut se lire dans les deux sens.
- Revoir le dessin sous la lanterne après avoir relevé la flaque, la fourche et les Berges. Si la lanterne est le dernier indice, Mina déplie le dessin dès le premier examen. Le carnet applique ensuite la lecture des empreintes à la coulée des grands cous (T7) quand ce passage est déjà connu. Cette déduction ne révèle aucune case.

Pendant l’accalmie, les jeunes Oréanes du gué empruntent le trajet des adultes. Une approche rapide resserre la famille le long de ce trajet. Si l’observateur s’arrête, les adultes reprennent leur espacement. Les traces restent accessibles sans attendre le troupeau. La rencontre est pacifique et n’ajoute ni marqueur permanent ni XP spécifique.

L’événement régional `oreane-tracks` encode dans `Step` la lanterne (1), la flaque (2), la fourche (4), les Berges (8) et les ronces (16). Seule la lecture du dessin au Premier toit avec les quatre premiers indices valide `Resolved`. La réserve `noooluth-first-roof` suit les règles d’inventaire des consommables à ramassage unique.

### Recette

Le test `noooluth-lab-smoke` place le groupe à la lanterne après le briefing. Il marche jusqu’aux ronces puis à la flaque, change de saison et rejoint les Berges par la fourche avant de revenir au Premier toit. Le trajet inverse au Voile utilise des positions de test. Vérifier le pli du dessin, le brouillard, la note de T7, la sauvegarde et l’unicité de la réserve. Les scénarios `noooluth-story-gates-smoke` et `noooluth-ecology-smoke` vérifient les appuis par climat et la réaction à l’approche puis à l’arrêt. En recette graphique Windows, contrôler le contraste de la mousse sous la pluie, le raccord du dessin plié, la lisibilité des deux boutons du carnet et le mouvement des adultes dans les virages.

## Lot 7.4 · La ligne qui marchait

L’enquête des Crêtes de craie commence après le briefing de Moteno. Les relevés peuvent être faits dans n’importe quel ordre. Le panorama animé des Vigies montre les tours et le relief. Le Bosquet ne s’y distingue pas assez pour constituer un repère fiable. La comparaison passe donc par une planche dessinée par les arpenteurs. Le carnet donne aussi la direction des Vigies depuis le plateau ou le Bosquet après leur examen.

### Depuis les Vigies

Au belvédère A2, E ou un clic à portée ouvre la contemplation. Tab ou le bouton de la table affiche les repères sur la vue peinte. Les flèches changent la cible. Viser successivement l’éperon et les tours avec E ou Entrée, ou cliquer sur un repère fixe pour tracer directement la visée entre les deux. La cime isolée donne un indice et laisse réessayer. Les deux positions de la lisière apparaissent sur la même vue. Échap permet de quitter la table puis la contemplation sans changer de position.

### Enquête de terrain

- Au Dos blanc (A3), examiner le piquet à l’ouest de l’abri. Les Vélocères forment une ligne trop basse pour expliquer le relevé. Une sentinelle se tourne avant le groupe. Une menace réelle garde la priorité sur cette halte.
- Dans la clairière écarlate (F4), un bois tombé permet de reconnaître les Ramures rouges. On peut aussi examiner la gravure sous la table après la visée. Aucun animal ni climat précis n’est requis.
- Aux Fossiles (A1), les Fouisseurs soulèvent un peu de poussière en fin de fouille. La veine de craie entre la coquille et l’empreinte rappelle le rivage du Bassin. Cette observation est indépendante et ne permet pas d’identifier l’auteur de l’empreinte.

Le chapitre Pistes conserve le dessin comparatif et les indices. Quand les trois enquêtes coexistent, leurs boutons portent les libellés courts « Les petits », « Le rivage » et « La lisière ». À la table, la planche donne les directions depuis les Vigies des seuls lieux déjà examinés. L’enquête ne débloque ni route ni cellule de carte et ne crée aucun combat ou gain d’XP supplémentaire.

L’événement régional `crags-survey` mémorise les bits de visée (1), du plateau (2), de la gravure (4), du Bosquet (8) et de l’empreinte (16). La résolution demande la visée, le plateau et au moins un des deux indices sur les bois. Chaque relevé validé déclenche un point de reprise en campagne.

### Recette

Le test `noooluth-lab-smoke` place le groupe aux Vigies, vérifie la fausse piste et la visée clavier, rouvre une archive manuelle, change de climat et marche jusqu’au piquet. Un second parcours utilise des positions de test aux Fossiles, au Bosquet et sur le plateau puis la souris au belvédère. Il contrôle la planche, le retour au point initial, le carnet et le brouillard. Les scénarios `noooluth-story-gates-smoke` et `noooluth-ecology-smoke` couvrent les appuis des six climats, la halte décalée, la fuite et la poussière. En recette Windows, contrôler l’alignement des réticules sur la vue peinte, les ombres de la table, le contraste de la gravure et la lecture du carnet en 1280 × 720.

## Lot 7.5 · Les arbres qui respirent

Après le briefing de Moteno, quatre observations permettent de comprendre comment récolter une membrane du Bosquet écarlate. E ou un clic à portée ouvre l’interaction. Le chapitre Pistes conserve les observations dans n’importe quel ordre. Il montre la planche des voiliers quand les quatre relevés sont connus. Quand quatre enquêtes coexistent, les boutons deviennent « Petits », « Rivage », « Crêtes » et « Bosquet ».

### Écouter et imiter

- Lisière (F1). Le pollen tombe vers le sud. Une nervure garde un pli à côté de l’empreinte.
- Membranes (F2). Suivre la vague puis imiter les gestes à son rythme. Le cœur porte une entaille, la pointe deux et l’éventail trois. Les choix sont disposés dans l’ordre spatial des plantes. La forme, le nombre de marques et le nom de chaque feuille donnent la même information que les bruissements. Une erreur rejoue la vague et laisse recommencer gratuitement. La Télékinésie de Mina à portée de la branche donne une seconde solution au coût normal de 10 PM. Une fois le relevé connu, il reste possible de rejouer la séquence gratuitement.
- Sous-bois (F3). Rester en retrait ou approcher. La fuite des Vélocères peut également provoquer une vague. Les yeux d’un Noctaire reculent dans l’obscurité.
- Clairière (F4). En retrait, les Ramures rouges se détachent des feuillages quand elles sont présentes. Une approche brusque accélère leur passage. Le support et l’empreinte restent lisibles si la troupe a fui ou si la saison l’a éloignée. L’observation des bois du lot 7.4 est indépendante.

La crue ralentit la propagation. Le gel marque les plis, l’obscurité souligne les nervures et la transition inverse la réouverture. Aucun délai de saisie ni dépense de PM ne conditionne la récolte. L’événement régional `red-membranes` enregistre dans `Step` les observations F1 (1), F2 (2), F3 (4) et F4 (8). Les choix d’une imitation inachevée restent temporaires.

### L’enveloppe et l’atelier

Une fois les quatre observations acquises, examiner de nouveau le support de la clairière pour ramasser l’enveloppe. Elle reste dans le sac jusqu’à la remise volontaire à Arthur, à l’ouest de la capitale. Le choix initial conserve le matériau. Le joueur peut revenir plus tard. Le site de collecte `red-4-husk` demeure enregistré après la confection, même si le joueur rejoue la parade. Aucun combat, gain d’expérience supplémentaire ou marqueur de carte n’est ajouté.

### Recette

Le test `noooluth-lab-smoke` vérifie la Télékinésie depuis une position de test puis commence une seconde partie de test à la lisière. Il utilise le déplacement réel entre les quatre relevés, vérifie l’erreur, la reprise après changement de saison et la collecte unique. Le retour en ville utilise une position de test près d’Arthur. Le scénario vérifie le refus, la remise, la réouverture d’archives manuelles et l’équipement des bottes. `noooluth-story-gates-smoke` contrôle les quatre appuis dans les six climats. En recette Windows, vérifier la distinction des trois formes sans son, le volume des bruissements, les déplacements des animaux, le contraste des nervures et la lisibilité des quatre boutons.

## Lot 7.6 · La cloche d’en dessous

Après le briefing de Moteno, approcher du poteau à l’ouest de l’abri des Pilotis. Trois coups se font entendre sans arrêter la marche. Utiliser **E** ou cliquer à proximité pour examiner un indice. Le rythme se lit aussi dans les rides, sur le fil et grâce à trois losanges pendant l’observation. Aucune saisie en cadence n’est nécessaire.

### Deux étages pour un même fil

| Lieu | Ce que le joueur peut faire |
| --- | --- |
| Racines vers la capitale (T8) | Frapper le battant. Suivre la corde vers le nord ou l’onde vers l’est. |
| Terrasses (I3) | Observer la flaque et la direction du fil. |
| Arches des racines (I2) | Écouter l’écho sur la voie basse, puis emprunter la rampe et suivre les gouttes depuis le tablier, ou effectuer le parcours inverse. |
| Ravin (I1) | Repérer l’attache de cuivre, dégagée par la sécheresse. |
| Voûte vivante (V) | Observer le Tisseur, examiner la soie après sa fuite ou faire intervenir Mina. |

Le battant, les deux hauteurs et le Tisseur suffisent pour comprendre la réponse des anciennes cordes de chantier. Le carnet accepte les observations dans le désordre, y compris si le joueur arrive par le ravin. Les Terrasses, l’attache et les fibres révélées par le Voile enrichissent la lecture. Le gel fait tomber des cristaux au rythme du fil et la transition y dépose de la rosée. Les accès de crue et d’obscurité conservent leurs règles. Le convoi nocturne de salamandres reste une extension distincte.

### Le panier

La Télékinésie sous la Voûte immobilise le battant pour 10 PM. Une fois le battant calé, le joueur peut revenir au treuil sans répéter la dépense. La manivelle aux Pilotis fonctionne sans Art. Après avoir compris le signal, le joueur peut laisser le panier en place puis y revenir. Sa descente donne une goupille de treuil et révèle le dessin dans **Carnet → Pistes**. La corde indique l’abri à l’est. Aucun marqueur supplémentaire sur la carte, aucun bonus de statistiques.

L’événement régional `roots-bell` conserve les indices et l’état du treuil. La collecte unique `roots-maintenance` persiste dans le sac. Les sauvegardes antérieures commencent sans indice. Les contrôles `noooluth-story-gates-smoke` vérifient les appuis et les trajets aller-retour entre les deux hauteurs et entre les Pilotis et la Voûte. Le scénario `noooluth-lab-smoke` vérifie les trois temps en sourdine, les deux moyens de manœuvrer le panier, les reprises sur disque, la fuite du Tisseur, le Voile, les cinq onglets du carnet et l’unicité de la récompense (`NOOOLUTH_BELL_OK`).

## Lot 7.7 · Le poste sans sommet

Après le briefing, le groupe peut examiner trois tuyaux au pied des marches du massif (E2). Le ruban désigne le contrefort ouest, les traces d’envol le versant est. Choisir un flanc décale brièvement le regard pendant le dialogue. Le groupe reste libre de prendre l’autre chemin. En mode mouvements réduits la caméra reste sur le Porteur.

### Lire le souffle

- À l’ouest (E1), la poudre est aspirée au ras du sol. Le Voile montre le prolongement de la conduite. Le gel et la sécheresse modifient la lecture du dépôt.
- À l’est (E3), les griffures laissées au décollage révèlent la sortie de l’air. Observer les traces de respiration près de l’abri permet d’approcher les Cuirassés de tuf sans provoquer leur mouvement d’écart. Au repos, ils s’enfouissent partiellement en sécheresse.
- La plaque et **un seul** des deux indices suffisent. Il est possible de commencer par l’un ou l’autre versant. Les empreintes restent lisibles même en l’absence des animaux.
- Au poste (E3), remettre la lamelle dans la fente d’entrée, en bas. La mauvaise fente permet de réessayer ou de repartir. Le timbre, les arcs et le dialogue distinguent les résultats. Aucun PM, talent, objet ou changement de saison requis.
- En Obscurité, les papillons de T9 accompagnent la galerie des ailes quand la traversée est ouverte. La crue fait vibrer le cuivre et la transition marque la direction des vasques. Les passages et les appuis du massif restent inchangés.

### Une observation locale

La réparation ajoute un dessin et un relevé dans **Carnet → Pistes**. L’abri du Flanc est conserve les trois durées de repos et permet aussi de lire les traversées du massif et de T9 déjà connues du groupe. Les données proviennent des pistes visibles, avec leur état courant. La consultation ne dévoile aucune case et ne donne ni prévision ni information sur Hizumi.

Moteno reconnaît une réparation faite avec Soria. Sa première réponse dépend du premier contrefort visité depuis le briefing. Le relevé n’est remis qu’à la fin du dialogue, puis Moteno reprend sa conversation habituelle. L’événement régional `massif-station` enregistre le premier versant, les observations, la réparation et la remise. Une visite seule ne crée aucun onglet. Une ancienne sauvegarde sans cet événement retient le premier versant visité à partir de la reprise.

### Vérifications

Le contrôle `noooluth-story-gates-smoke` vérifie les cinq appuis et le trajet poste–abri dans les deux sens sous les six climats. Le scénario `noooluth-lab-smoke` couvre les deux ordres de visite, l’essai infructueux, les sauvegardes sur disque, la lecture locale, le repos, le dialogue au laboratoire, la galerie et les six onglets du carnet. Son marqueur est `NOOOLUTH_STATION_OK`.

## Lot 7.8 · La mer au-dessus des arbres

Après le briefing, le groupe peut rapprocher cinq relevés dans **Carnet → Pistes → Expéditions**. La fissure ouest du poste peut mettre sur la voie. La réparation du poste reste facultative. Chaque relevé peut être le premier.

- En sécheresse, remonter la faille respirante depuis le Flanc ouest (E1) et décalquer la veine blanche au coude du passage.
- Aux Crêtes (A1), examiner la craie qui traverse l’empreinte et la coquille.
- En sécheresse, descendre la gorge (T3) et relever la marche fendue sur l’escalier des coquilles.
- Au Lit des ammonites, décalquer la spirale de la rive ouest.
- Au Bassin suspendu, relever l’échelle sur le pilier nord ou la règle. Le pilier permet de se passer de Télékinésie.

Les deux nouveaux frottages demandent un passage ouvert et une approche au sol. E ou un clic à proximité suffit. Les trois autres observations réutilisent les lectures des lots 7.1 et 7.4, y compris celles d’une ancienne partie. Les eaux peuvent remonter entre deux relevés.

### Raccorder le dessin

Sur la page de droite, déplacer le feuillet jusqu’à faire coïncider les deux traits, puis choisir **Comparer**. Un essai manqué laisse les deux feuilles disponibles. Le dessin achevé pose l’hypothèse d’une ancienne mer. Dans l’atlas, **E · Rivage ancien** montre uniquement les portions déjà explorées. Le tracé se complète dans les deux ordres, sans nouvelle épingle. La broche reste dans la niche du Bassin, sans autre gain d’équipement ou d’XP.

Le seul nouvel événement régional, `sea-rubbing`, mémorise la faille, l’escalier et le raccord. Le chargement refuse un raccord sans les cinq observations. La position d’essai du papier reste temporaire.

### Vérifications

`noooluth-story-gates-smoke` contrôle les deux passages sous les six climats. `noooluth-lab-smoke` vérifie le parcours, le carnet, le changement de saison, la sauvegarde, les deux ordres de résolution, l’unicité de la broche et le respect du brouillard. Marqueur attendu `NOOOLUTH_SEA_OK`.

## Lot 7.9 · La ville vue d’en haut

La deuxième expédition relie les Pilotis à la capitale. Le briefing de Moteno suffit pour commencer. On peut trouver les indices dans n’importe quel ordre et sur plusieurs saisons. Le premier relevé ajoute la page dans **Carnet → Pistes → Expéditions**. Quand les deux expéditions sont connues, le bouton en haut à gauche permet de passer de la ville à la mer.

### Suivre le fil

| Lieu | Observation |
| --- | --- |
| Pilotis (T8) | À l’ouest de la cloche, examiner le fil pris dans l’amarre. |
| Voûte vivante (V) | En crue, retrouver les trois tours de fil dans les bois flottés. Le relevé exige que la traversée V–E3 soit ouverte. |
| Flanc est (E3) | Près du fanion ocre à l’ouest du poste, regarder la ville en contrebas. Comparer les lignes sur la peinture et suivre les pilotis. |
| Retour par le massif | Lire la hauteur sur la plaque de cuivre (E2) ou au revers d’une des Cent Marches (T9). Le carnet reprend une plaque déjà lue au lot 7.7. |
| Capitale (H) | Comparer le dessin sur le bureau d’études à gauche du planétaire, au rez-de-chaussée du laboratoire. |

E ou clic à proximité pour les relevés. Dans la vue plongeante, survoler les choix ou utiliser les flèches horizontales pour prévisualiser chaque ligne. Cliquer ou valider au clavier. Une erreur donne un indice. Échap rend la main sans valider le dessin. Après le reflux, les relevés restent acquis et les accès permanents au massif et à l’abri restent utilisables. Le fil n’est pas une nouvelle collision.

### La table de Moteno

La réplique dépend de la réparation du poste, indépendamment de la remise du relevé du lot 7.7. La comparaison révèle le tracé des galeries basses sur le dessin. On peut le masquer et le réafficher dans le carnet. Le dessin ne révèle aucune case de l’atlas et ne crée ni route praticable, ni épingle, ni gain d’XP.

L’événement régional `low-galleries` conserve l’amarre, les bois, la vue, la marche et la comparaison. L’état de la plaque reste dans `massif-station`. Une comparaison sans les indices requis est refusée au chargement.

### Vérifications

`noooluth-story-gates-smoke` contrôle les appuis, la traversée saisonnière et les chemins de retour sous les six climats. `noooluth-lab-smoke` couvre le trajet, les choix, le reflux, le bureau, la sauvegarde, les deux états du poste et la navigation entre expéditions. Marqueur attendu `NOOOLUTH_GALLERIES_OK`.

## Lot 7.10 · Le convoi des salamandres

Après le briefing, trois observations sont disponibles pendant l’Obscurité. Chacune peut être la première. Elles restent dans **Carnet → Pistes → Expéditions** au changement de saison. Le bouton en haut à gauche fait défiler les expéditions découvertes.

| Lieu | Indice |
| --- | --- |
| Terrasses (I3) | Au nord de la flaque, les sillages remontent la piste humide. Deux éclats brefs, puis une lueur plus longue. |
| Voûte vivante (V) | À l’arrivée de la piste, les petites salamandres disparaissent au ras du sol. Rester en retrait ou attendre après les avoir éclairées. |
| Cent Marches (T9) | À la sortie ouest de la galerie des ailes, les papillons indiquent le passage haut. |

E ou un clic à proximité permet d’observer chaque site. Aux Terrasses et sous la Voûte, deux groupes utilisent les silhouettes du Bassin avec des trajectoires locales, des sillages et une pulsation commune aux petits de la pouponnière. Aux Cent Marches, l’observation reprend la volée du lot 7.7. En mouvements réduits les animaux du convoi restent en place. Le carnet transcrit le rythme en signes et en mots.

### Un air de famille

Les trois observations dévoilent une aquarelle. La pouponnière du Bassin suspendu reste une visite indépendante, possible lors d’une autre Obscurité. Si le groupe l’a déjà observée, Mina rapproche aussitôt les deux rythmes. Cette ressemblance laisse la parenté ouverte. Aucun passage souterrain vers le Bassin n’est établi.

L’événement régional `newt-convoy` mémorise les trois observations. La comparaison relit `basin-night-nursery`, y compris dans les sauvegardes antérieures. Le secret du Bassin garde son attribution unique d’XP. La piste ne crée ni marqueur, ni collision, ni combat.

### Vérifications

`noooluth-story-gates-smoke` vérifie les appuis, les trajectoires et les traversées sous les six climats. `noooluth-lab-smoke` vérifie le parcours, la fuite et la nouvelle tentative, la reprise, les deux ordres de découverte, la navigation entre les trois expéditions et l’XP de revisite. Marqueur attendu `NOOOLUTH_CONVOY_OK`. Le scénario du Bassin contrôle également la réouverture nocturne et la sauvegarde sur les feuilles.

## Lot 7.12 · Les détours des gardiens

Le lot 7.11 était un audit. Les trois pilotes retenus deviennent accessibles après le briefing de Moteno. Ils se jouent au sol avec **E** ou un clic à portée du détail peint. Les indices restent lisibles en mouvements réduits. Les bandeaux de T2, T4, T5 et F2 indiquent désormais le lieu du relevé. Aucun ajout à l’atlas, aux collisions, aux tables d’expérience ou aux règles climatiques.

### Les Lanternes · T2

Sur la liaison du Premier toit à la capitale, examiner les coches de la dalle sèche. Il faut prendre un peu de recul sur le côté ou vers le muret. Le Voile rend les coches lisibles depuis son rayon habituel. Le refus laisse la niche intacte. L’ouverture donne une herbe médicinale, distincte de celle du Premier toit. Le site d’inventaire `noooluth-lamplighter` conserve sa collecte après usage ou recharge. La seconde lecture indique la direction de l’abri.

### Les Vannes · T4

Observer la pompe près du bassin sud-ouest. Actionner le levier puis choisir l’encoche polie du milieu. Une erreur permet de recommencer. Échap libère le levier. La Télékinésie de Mina permet de tenir le flotteur à distance pour le coût habituel de 10 PM, une seule fois. La lecture ultérieure est gratuite. Le geste manuel reste disponible sans mana.

Trois empreintes apparaissent sur la règle. À la Transition, le reflet de la marche rappelle le passage au nord vers le Lit des ammonites. Seule la flaque de la pompe change. La traversée reste soumise à son calendrier et au repli régional.

### Le Vent rouge · T5 et Les Membranes · F2

Au pied de l’ammonite, se décaler vers la gauche ou la droite pour lire la réserve blanche dans le pollen. Le Gel fige la poudre. Au sud-ouest de la branche des trois gestes, retourner la feuille isolée en F2. Chaque observation peut être la première. Le croquis de Satyr reprend la même nervure brisée que les deux dessins de terrain. Le support en F2 est indépendant de l’imitation du lot 7.5.

### Reprise et contrôles

**Carnet → Pistes → Expéditions** présente les croquis dès le premier relevé de jauge, de craie ou de feuille. Le bouton supérieur gauche fait défiler les expéditions connues. Dans `NoOoluthProgress`, l’événement régional `keepers-fieldbook` conserve la jauge (1), la craie (2) et la feuille (4). La paire de feuilles est lisible dès que les bits 2 et 4 sont réunis, même sans la jauge. Seul le cumul 7 termine l’événement. Les gestes intermédiaires du levier ne sont pas sauvegardés.

- `noooluth-story-gates-smoke` vérifie les appuis et les chemins depuis les accès permanents sous les six climats.
- `noooluth-lab-smoke` attend `NOOOLUTH_WAYSIDES_OK`. Le scénario utilise une partie de test après le briefing, repositionne le groupe entre les zones et emploie la marche native sur les approches et entre T5 et F2. Il vérifie clavier et clic, refus, erreur, annulation, changement de climat, voies gratuites et Arts, les deux ordres du dessin, le carnet et la reprise d’une archive manuelle temporaire. La consommation de l’herbe et le groupe à zéro PM sont simulés par des états d’inventaire de test.

### Revue graphique des lots 7.1 à 7.12

Les objets du rivage, du Marécage, des pistes, du Bosquet, des Pilotis, du massif, des expéditions et des trois détours utilisent des découpes WebP transparentes. Les planches de travail ont été générées pour cette passe puis séparées en 57 textures dans `apps/game-desktop/assets/noooluth/fieldwork/`. Les fleurs du sous-bois proviennent de la bibliothèque de décors existante. Les ressources et leurs paramètres d’import sont versionnés ensemble.

- `NoOoluthFieldArt.cs` conserve le rapport d’aspect de chaque pièce et définit son pivot sur le contact au sol ou le centre du détail. Utiliser les mipmaps et le filtrage linéaire des décors. Les sprites des acteurs conservent leur propre filtrage.
- Les objets physiques suivent les couches du monde, y compris les indices du rivage et du Marécage. Le pollen, les ondes, les signaux rythmiques et les guides de visée restent animés indépendamment. Les trois formes des membranes ont chacune une version ouverte et fermée. Le carnet reprend les spécimens observés.
- Le museau est visible dans l’eau et le fil des Cent Marches au-dessus de l’arche. Un clic sur le détail visible ou sur le point d’origine exige toujours d’être à portée du même appui. Les routes, les conditions de saison, les données persistantes et les récompenses restent inchangées.
- `noooluth-lab-smoke` exige aussi `NOOOLUTH_FIELD_ART_OK`. Le test charge les textures, vérifie leurs dimensions et le rattachement au monde, puis exerce les interactions. Contrôler séparément le rendu dans Godot avec les décors, la faune et les interfaces actifs. Vérifier la lisibilité à taille réelle des états de la dalle, de la pompe et de la lamelle, ainsi que l’échancrure de la feuille dans les deux lieux et le carnet.
