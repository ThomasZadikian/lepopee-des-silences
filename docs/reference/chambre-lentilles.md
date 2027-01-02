# Chambre des lentilles voilées — introduction des Arts

**Statut :** concept C approuvé par Thomas ; raccordement et leçon des Arts implémentés. Cette salle souterraine précède la chambre de la folie. Le passage suivant, les autres énigmes et les effets des Arts en combat restent à définir.

## Décor et profondeur

- Aquarelle Gothique des Veilles, même échelle logique que la galerie : 2 400 × 1 350, vue intégrale en perspective fixe, seize groupes de décor de `TempleAtriumScenery`.
- Une planche d'architecture en pénombre neutre **sans source lumineuse peinte**, pavés et seuils ; synthèse des piliers et rambardes en masques UV issus de cette même planche. Les accessoires, dont les cinq projecteurs, sont des sprites séparés ancrés à leur pied. Empreintes de mur et d'objets indépendantes du rendu.
- Le seuil haut droit raccorde la galerie dans les deux sens. Le seuil sud-ouest reste en attente de la chambre de la folie. Le Porteur emploie son atlas d'exploration commun. Les Arts sont verrouillés avant la fin de la leçon réelle.

## Éclairage réutilisable

`TempleLensLights` lit les entrées `projectors` de `assets/temple/lentilles.json` : chaque entrée associe l'identifiant d'un objet dans le groupe luminaires, un point visé normalisé et une couleur. L'orientation détermine le côté de la lentille sur le sprite. Le fond n'est pas éclairé sur toute la surface ; cinq **PointLight2D** locaux partagent une texture de faisceau calculée une seule fois, chacun avec portée, rotation et ombres indépendantes. L'ambiance sombre et la lumière du Porteur sont distinctes ; l'UI appartient à son propre CanvasLayer. Les parois masquantes, accessoires opaques et silhouette du Porteur portent des LightOccluder2D. Le masque du Porteur reste attaché à son pied et suit sa taille projetée, sans modifier les collisions. Le mouvement réduit conserve la lumière et les ombres, sans pulsation ni poussière mobile.

Vérification graphique à 1 280 × 720, mouvement réduit : le déplacement du Porteur dans le rayon nacre du fond fait passer la luminance moyenne de sa zone cible de 123,23 à 30,46 sur 255 (−75,3 %). Les échantillons des deux autres projecteurs contrôlés restent identiques. Ce constat est issu de deux captures du moteur, pas d'une image retouchée. Ce n'est pas une mesure de FPS sur le PC de Thomas.

## Démonstration

- `-- --lentilles` : depuis le titre, carte exploratoire isolée, commandes du jeu et Carnet, retour au titre sans sauvegarde.
- `-- --lentilles-preview` : marche réelle à travers le rayon puis retour hors du rayon.
- `-- --lentilles-smoke` : entrée et seuil accessibles, 16 groupes et 5 lumières, position bloquante, parcours hors du rayon, Arts verrouillés. Contrôle en mouvement réduit également.
- Le raccordement à la galerie est implémenté et couvert par le parcours réel du prologue ; le rendu attend la publication.

## Correction de profondeur du 24 décembre
La lumière d'un projecteur ne considère le Porteur comme obstacle qu'en fonction de son appui dans le cône au sol, en plus de la silhouette projetée. Chaque source a son bit d'ombre mobile distinct ; les ombres statiques sont conservées. La lanterne mobile est un sixième petit PointLight2D, indépendant des projecteurs et du Voile. Comparaison réelle à l'appui (1904, 528), derrière le quatrième projecteur : la luminance de son îlot éclairé reste à 135,43/255 avant et pendant le passage. Le rayon nacre traversé à l'avant reste interrompu (123,27→30,46).

## Mise en scène d'arrivée et aperçu isolé
- L'arrivée se fait par l'escalier **nord-est**. L'escalier sud-ouest est le futur seuil suivant. Les deux appuis restent praticables ; seul le nord est raccordé au scénario.
- Les cinq socles reçoivent le sceau stellaire peint déjà validé pour le combat, projeté au sol et en retrait des obstacles, respiration et apparition déphasées, sans effet fonctionnel. En mouvement réduit, sceau fixe.
- L'aperçu `-- --lentilles-arrival-preview` utilise le moteur en direct : fondu, panoramique du nord-est vers l'ouest, retour à la vue entière, déplacements décalés des quatre héros sur le véritable masque, placement en cercle autour du projecteur le plus proche de l'entrée ; caméra resserrée et attente. Commandes bloquées durant la mise en scène. Les compagnons projettent eux aussi des ombres locales selon leur profondeur. Aucun dialogue ou déblocage inventé ; Entrée termine l'aperçu après l'arrivée en restituant le Porteur seul, sans sauvegarde.
- Contrôle LENTILLES_ARRIVAL_SEALS_OK : quatre appuis distincts, trajets réels, profondeur, présentation et contrôles, sceaux, aucun changement de progression.

## Leçon des Arts
La séquence normale commence une seule fois après la descente depuis la galerie. Le dialogue paginé est lu dans le cadre commun, en utilisant les portraits et les charsets existants ; le joueur garde le contrôle de son rythme de lecture, mais pas de la marche pendant les démonstrations. Les Arts restent verrouillés jusqu’à la fin. Les quatre démonstrations sont scénarisées et gratuites (aucune consommation imposée), la pierre rouge est une vraie instance unique et le déplacement du bloc est restauré après reprise. Le coût des usages volontaires est de aucun PM pour le Voile (actif 10 s, recharge 10 s après extinction ou annulation, cadence partagée entre les cartes), 10 PM pour Érudition et Télékinésie, 7 PM pour Apaisement (10 PV ciblés). Les ressources individuelles sont sauvegardées dans le même inventaire du prologue. Aucun Art de combat ni récupération de Mana n’est ajouté.
- `-- --lentilles-story-preview` : aperçu de la leçon en direct, sans écriture de sauvegarde.
- `-- --lentilles-story-capture <chemin> dialogue|veil|move|heal` : captures de la scène réelle.
- `LENTILLES_ARTS_LESSON_OK`, `EXPLORATION_ART_MANA_OK` et `LENTILLES_BACKTRACK_OK` vérifient le dialogue, le déblocage, le coût, le soin, l’objet unique et le passage réel.

## Première énigme : passage scellé
Les coordonnées sont dans `sealedPassage` (JSON de la carte). La fiche de l’atelier est observable avant traduction ; le texte complet est rendu avec la police du Carnet sur le parchemin peint, sans texte incrusté dans l'image. Le dialogue de réaction a lieu une seule fois après la lecture. Le rocher sud-ouest a une véritable empreinte mobile : aucune route vers le seuil tant qu’il est fermé ; déplacement par Télékinésie, chemin libre après résolution. La traduction et le déplacement sont des usages volontaires de 10 PM du héros concerné ; relecture et passage dégagé sont persistants. Les trois caches ont des identifiants stables, distincts de la pierre rouge de démonstration. Le journal porte un sceau de résolution après déplacement. Le niveau de la folie reste non raccordé.

## Palette rapide partagée
`ExplorationArtPalette` est une palette de vrais boutons Godot, appelée par R ou bouton Arts ; carnet conservé. Elle interdit le déplacement pendant le choix et la guérison, puis laisse marcher pendant le ciblage. `ExplorationVeil.GroundRadius` et `Contains` sont la source unique de portée (228 × 122), rendue au sol via le shader commun et avec la bonne profondeur. Le compagnon sélectionné utilise son charset et l’éclairage natifs ; une cible n’est applicable qu’à portée et avec des PM suffisants. Aucune régénération ajoutée. Modes isolés `--lentilles-puzzle-capture <path> note|palette|target|rock|moving|cleared|discussion|find`, `--lentilles-quick-input-smoke` (entrées physiques X11) ; preuves natives `LENTILLES_PUZZLE_OK`, `EXPLORATION_QUICK_ARTS_OK`, `GREEN_STONE_OK`.
