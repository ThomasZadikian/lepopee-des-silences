# Conventions d’interface et retours de combat — Horizon

Les interfaces partagent les mêmes règles visuelles. Les informations visibles, les calculs moteur et les conditions d'interaction restent indépendants de leur rendu.

## Jauges et typographie

- `HealthGauge` fournit la palette des PV : 75–100 % vert, 50–<75 % jaune, 25–<50 % orange, 0–<25 % rouge. Les valeurs sont bornées et les seuils inclusifs sont testés. Toutes les jauges PV de combat, d'invocation et du carnet passent par cette palette. Ne pas révéler les données verrouillées par le bestiaire.
- Les jauges de PM et de garde gardent leur propre sémantique. Le futur système d'endurance reste à concevoir sur No'Ooluth ; il n'est pas ajouté dans ce lot.
- `NativeTypography` définit les niveaux sur le canevas logique : badge 10, raccourci 12, secondaire 15, corps 17, section 20, titre 24. Les panneaux et aides se règlent avec ces niveaux, puis tronquent si l'espace est insuffisant. Les glyphes miniatures, éléments décoratifs et chiffres d'impacts restent adaptés à leur géométrie.
- `BattleTargetHalo.Actor` désigne l'acteur du tour (allié ou ennemi) avec un halo doré palpitant sur la silhouette, distinct du halo de ciblage. Le mode mouvements réduits garde une indication statique. Aucun effet sur les zones cliquables.

## Fiche de combat et Analyse

Une seule fiche Horizon, avec un onglet États accessible directement par les icônes et indépendamment de la connaissance des statistiques/talents. Les cartes d'état sont uniformes, sans état mis en surbrillance. Une attaque ou un Art ne doit pas ouvrir une fiche à la place du joueur. Analyse révèle tous les adversaires présents et mémorise leur définition dans le bestiaire ; le joueur peut ensuite ouvrir les fiches à son initiative. Le tutoriel guide explicitement ce clic.

## Retours de combat et victoire

Les contacts réels du moteur et les deltas journaux ne sont pas modifiés. Les chiffres et mentions apparaissent après la fin des animations, dans leur ordre (Faible/Résisté avant le chiffre), avec un chevauchement temporel limité à deux éléments pour réduire le délai sans raccourcir leur durée. Les attaques multiples rejouent les contacts sans afficher les chiffres avant la fin de la séquence. La silhouette d'un ennemi battu reste visible jusqu'au dernier chiffre la concernant, puis disparaît. Pas de mention K.O. flottante ; le journal garde les faits.

La victoire de campagne donne à chaque héros vivant 10 % de ses PV et PM maximums, arrondis à l'entier inférieur et plafonnés. Le même reçu de victoire que l'expérience empêche la réapplication. Le bilan montre les montants réellement accordés, avec les étoiles génériques de restauration. Défaite, retrait et rêve scénarisé ne reçoivent pas cette récompense.

## Exploration

Le groupe carte, titre, horloge, saisons et quêtes choisit le côté opposé lorsqu'il masque le Porteur, avec une marge de stabilité. Les boutons suivent la position réelle de leur affichage et les raccourcis restent disponibles. Les repères interactifs texte et symboles utilisent une indication commune de la touche d'interaction, liée à la portée réelle de l'événement ; pas d'invite au loin. Les conditions d'Arts et les règles de collisions sont conservées.

Le Voile d'exploration du Porteur utilise le cycle partagé `ExplorationVeilCycle` : 5 secondes actives, puis 10 secondes de recharge, sans consommation de PM. L'Art de combat demeure distinct.
