# Chambre des lentilles voilées — première proposition jouable

**Statut :** concept C approuvé par Thomas ; aperçu Godot isolé à valider avant raccordement au scénario. Cette salle souterraine précède la chambre de la folie et sera le lieu d'introduction des Arts. Le récit, les interactions et le futur accès à la chambre suivante ne sont pas définis par ce prototype.

## Décor et profondeur

- Aquarelle Gothique des Veilles, même échelle logique que la galerie : 2 400 × 1 350, vue intégrale en perspective fixe, seize groupes de décor de `TempleAtriumScenery`.
- Une planche d'architecture en pénombre neutre **sans source lumineuse peinte**, pavés et seuils ; synthèse des piliers et rambardes en masques UV issus de cette même planche. Les accessoires, dont les cinq projecteurs, sont des sprites séparés ancrés à leur pied. Empreintes de mur et d'objets indépendantes du rendu.
- Les escaliers à gauche et le seuil haut droit sont traversables dans cette carte ; ils ne changent pas encore de scène. Le Porteur emploie son atlas d'exploration commun. Le menu Arts reste inaccessible, même dans le Carnet de l'aperçu.

## Éclairage réutilisable

`TempleLensLights` lit les entrées `projectors` de `assets/temple/lentilles.json` : chaque entrée associe l'identifiant d'un objet dans le groupe luminaires, un point visé normalisé et une couleur. L'orientation détermine le côté de la lentille sur le sprite. Le fond n'est pas éclairé sur toute la surface ; cinq **PointLight2D** locaux partagent une texture de faisceau calculée une seule fois, chacun avec portée, rotation et ombres indépendantes. L'ambiance sombre et la lumière du Porteur sont distinctes ; l'UI appartient à son propre CanvasLayer. Les parois masquantes, accessoires opaques et silhouette du Porteur portent des LightOccluder2D. Le masque du Porteur reste attaché à son pied et suit sa taille projetée, sans modifier les collisions. Le mouvement réduit conserve la lumière et les ombres, sans pulsation ni poussière mobile.

Vérification graphique à 1 280 × 720, mouvement réduit : le déplacement du Porteur dans le rayon nacre du fond fait passer la luminance moyenne de sa zone cible de 123,23 à 30,46 sur 255 (−75,3 %). Les échantillons des deux autres projecteurs contrôlés restent identiques. Ce constat est issu de deux captures du moteur, pas d'une image retouchée. Ce n'est pas une mesure de FPS sur le PC de Thomas.

## Démonstration

- `-- --lentilles` : depuis le titre, carte exploratoire isolée, commandes du jeu et Carnet, retour au titre sans sauvegarde.
- `-- --lentilles-preview` : marche réelle à travers le rayon puis retour hors du rayon.
- `-- --lentilles-smoke` : entrée et seuil accessibles, 16 groupes et 5 lumières, position bloquante, parcours hors du rayon, Arts verrouillés. Contrôle en mouvement réduit également.
- La publication et le raccordement à la galerie doivent suivre la validation du rendu. Conserver la progression de scénario existante et son retour possible.

## Correction de profondeur du 24 décembre
La lumière d'un projecteur ne considère le Porteur comme obstacle qu'en fonction de son appui dans le cône au sol, en plus de la silhouette projetée. Chaque source a son bit d'ombre mobile distinct ; les ombres statiques sont conservées. La lanterne mobile est un sixième petit PointLight2D, indépendant des projecteurs et du Voile. Comparaison réelle à l'appui (1904, 528), derrière le quatrième projecteur : la luminance de son îlot éclairé reste à 135,43/255 avant et pendant le passage. Le rayon nacre traversé à l'avant reste interrompu (123,27→30,46).

## Mise en scène d'arrivée (préparation, non raccordée)
- L'arrivée se fait par l'escalier **nord-est**. L'escalier sud-ouest est le futur seuil suivant. Les deux appuis restent praticables, sans liaison au scénario pour le moment.
- Les cinq socles reçoivent le sceau stellaire peint déjà validé pour le combat, projeté au sol et en retrait des obstacles, respiration et apparition déphasées, sans effet fonctionnel. En mouvement réduit, sceau fixe.
- L'aperçu `-- --lentilles-arrival-preview` utilise le moteur en direct : fondu, panoramique du nord-est vers l'ouest, retour à la vue entière, déplacements décalés des quatre héros sur le véritable masque, placement en cercle autour du projecteur le plus proche de l'entrée ; caméra resserrée et attente. Commandes bloquées durant la mise en scène. Les compagnons projettent eux aussi des ombres locales selon leur profondeur. Aucun dialogue ou déblocage inventé ; Entrée termine l'aperçu après l'arrivée en restituant le Porteur seul, sans sauvegarde.
- Contrôle LENTILLES_ARRIVAL_SEALS_OK : quatre appuis distincts, trajets réels, profondeur, présentation et contrôles, sceaux, aucun changement de progression.
