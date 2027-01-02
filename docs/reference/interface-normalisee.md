# Conventions d’interface et retours de combat — Horizon

Les interfaces partagent les mêmes règles visuelles. Les informations visibles, les calculs moteur et les conditions d'interaction restent indépendants de leur rendu.

## Jauges et typographie

- `HealthGauge` fournit la palette des PV : 75–100 % vert, 50–<75 % jaune, 25–<50 % orange, 0–<25 % rouge. Les valeurs sont bornées et les seuils inclusifs sont testés. Toutes les jauges PV de combat, d'invocation et du carnet passent par cette palette. Ne pas révéler les données verrouillées par le bestiaire.
- Les jauges de PM gardent leur palette bleue. La garde courante est une couche jaune superposée à la jauge de PV, proportionnelle à la garde réelle rapportée aux PV maximum et bornée à la largeur de la barre. La valeur de garde réelle n’est jamais tronquée dans les données. Les fiches de combat emploient des jauges PV/PM et une charge à cinq paliers. Le futur système d'endurance reste à concevoir sur No'Ooluth ; il n'est pas ajouté dans ce lot.
- `NativeTypography` définit les niveaux sur le canevas logique : badge 10, raccourci 12, secondaire 15, corps 17, section 20, titre 24. Les panneaux et aides se règlent avec ces niveaux, puis tronquent si l'espace est insuffisant. Les glyphes miniatures, éléments décoratifs et chiffres d'impacts restent adaptés à leur géométrie.
- `BattleTargetHalo.Actor` désigne l'acteur du tour (allié ou ennemi) avec un halo doré palpitant sur la silhouette, distinct du halo de ciblage. Le mode mouvements réduits garde une indication statique. Aucun effet sur les zones cliquables.

## Fiche de combat et Analyse

Une seule fiche Horizon, avec un onglet États accessible directement par les icônes et indépendamment de la connaissance des statistiques/talents. Les cartes d’état et de talent sont uniformes, sans premier élément mis en surbrillance. Les états périodiques affichent les valeurs réellement calculées pour l’unité et les cumuls. La Malédiction inflige désormais 7 % des PV maximum par cumul et par tour (Ténèbres, cinq tours), avec le ralentissement non cumulable de 10 % conservé. Une attaque ou un Art ne doit pas ouvrir une fiche à la place du joueur. Analyse révèle tous les adversaires présents et mémorise leur définition dans le bestiaire ; le joueur peut ensuite ouvrir les fiches à son initiative. Le tutoriel guide explicitement ce clic.

## Retours de combat et victoire

Les contacts réels du moteur et les deltas journaux ne sont pas modifiés. Les chiffres de dégâts s’affichent au contact de l’animation et le son d’impact est déclenché à ce même instant. Les mentions d’affinité restent lisibles, sans séparer le chiffre et son impact sonore. Chaque frappe multiple possède son retour de contact. Les gains effectifs de PM au début du tour sont visibles pour les deux camps. Les effets visuels transitoires utilisent une taille de référence commune, indépendamment de la taille de l’unité. La silhouette d'un ennemi battu reste visible jusqu'au dernier chiffre la concernant, puis disparaît. Pas de mention K.O. flottante ; le journal garde les faits.

La victoire de campagne donne à chaque héros vivant 10 % de ses PV et PM maximums, arrondis à l'entier inférieur et plafonnés. Le même reçu de victoire que l'expérience empêche la réapplication. Le bilan montre les montants réellement accordés, avec les étoiles génériques de restauration. Défaite, retrait et rêve scénarisé ne reçoivent pas cette récompense.

## Exploration

Le groupe carte, titre, horloge, saisons et quêtes choisit le côté opposé lorsqu'il masque le Porteur, avec une marge de stabilité. Les boutons suivent la position réelle de leur affichage et les raccourcis restent disponibles. Les repères interactifs texte et symboles utilisent une indication commune de la touche d'interaction, liée à la portée réelle de l'événement ; pas d'invite au loin. Les entrées et sorties automatiques conservent leurs flèches et se déclenchent au passage sans invite E. Les autres interactions gardent leur invite E. Les conditions d’Arts et les règles de collisions sont conservées.

Les panneaux de lecture s’ajustent au contenu et aux boutons, sans élargir inutilement une confirmation d’une phrase. L’animation de marche ralentit de 10 % de plus (cadence visuelle seulement, pas la vitesse de déplacement).

Le Voile d'exploration du Porteur utilise le cycle partagé `ExplorationVeilCycle` : 5 secondes actives, puis 10 secondes de recharge, sans consommation de PM. L'Art de combat demeure distinct.

### Retours de combat — passe 4

- La taille de référence des effets transitoires passe de 120 à 90 unités logiques (−25 %), avec un seuil discret ; les placements, impacts, états persistants et zones de couverture restent indépendants de la taille des cibles.
- La récupération naturelle de PM est regroupée dans le bandeau de tour (chiffres et étoiles bleues), sans étape de lecture supplémentaire. Les ticks de dégâts/soins, instantanés et les résultats du moteur restent distincts.
- Les fiches héritent des dimensions de leur panneau précédent jusqu’au calcul de taille définitive du nouvel onglet. Le descriptif d’état conserve la valeur périodique calculée et la cadence, sans répéter la prochaine échéance ni la puissance par cumul.

### Caméra d'exploration mutualisée

Trois profils de référence pour une hauteur logique de 941 px : proche (1,08, grotte de la Salamandre), intermédiaire (1,00, camp/ville/clairière) et large (0,78, jungle). La taille du sprite, les collisions et la distance de déplacement ne changent pas : seul le monde rendu est transformé. Une carte entièrement visible est centrée ; une carte plus grande défile en suivant doucement le Porteur, avec bornes sur chaque axe. F7 fait défiler les trois profils sans bouton, uniquement pendant l'exploration ; la sélection manuelle reste dans la scène et ne modifie pas les réglages de sauvegarde. F8 reste réservé au diagnostic climatique. Les scènes scriptées, aperçus et cinématiques conservent leurs cadrages dédiés ; le mode mouvement réduit applique les déplacements de caméra sans interpolation. L'épreuve `EXPLORATION_CAMERA_PROFILES_OK` vérifie les valeurs de référence, le cycle et les bornes.
