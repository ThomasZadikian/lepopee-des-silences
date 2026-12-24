# Clairière et ambiance des cartes Godot

## Revoir l’introduction

Depuis `apps/game-desktop`, après import des ressources et compilation avec Godot .NET 4.8, utiliser les arguments suivants. Remplacer `godot` par le chemin du binaire .NET si nécessaire.

| Commande | Usage |
| --- | --- |
| `godot -- --clearing-intro-preview` | Dialogues manuels, Échap pour revenir au titre |
| `godot -- --clearing-intro-preview --reduced-motion` | Même scène, éclairage fixe, sans poussières, parallaxe ni mouvement de fougère |
| `godot -- --clearing-intro-preview --clearing-wide` | Recherche en vue intégrale 1×, puis zoom scénarisé |
| `godot -- --clearing-duel` | Lancer directement le duel manuel |
| `godot -- --clearing-intro-autoplay` | Déroulé automatique pour la capture |
| `godot -- --camp-arrival-preview` | Charge le Camp à l’entrée ouest avec la présentation et le dialogue réels, sans sauvegarde |
| `godot --headless -- --clearing-intro-smoke` | Contrôle du scénario, des huit poses et du chargement réel du duel jusqu’à sa résolution |

## Principe : mise en scène dans le moteur, sans vidéo embarquée

Le prologue actif est entièrement joué dans Godot : l’écran titre présente une peinture et une piste musicale, le fondu ouvre la vraie Clairière, `ClearingIntro` chorégraphie les personnages sur `ClairiereDecor.tscn`, puis le même décor accueille le retour après le duel SideBattle. Le plan d’arrivée et le dialogue d’Anselme utilisent le Camp jouable. Le Porteur utilise le même atlas d’exploration dans ces scènes, via `ExplorationCharsets.WalkPath`. Les caméras, déplacements, dialogues et effets s’exécutent à partir des ressources du jeu, et non de séquences vidéo figées.

Les captures destinées à la validation artistique ne sont pas des assets du client. Les anciennes vidéos du Palais conservées sous `packages/palace-content/art-source` sont des références de production hors du projet Godot et de son export ; elles ne sont pas raccordées au prologue. Ne pas les déplacer dans les ressources du client.

Les tests `title-smoke`, `clearing-intro-smoke` et `desktop-flow-smoke` contrôlent l’absence de vidéo dans les assets actifs et de lecteur vidéo dans les scènes instanciées, ainsi que l’utilisation de l’atlas commun du Porteur et du décor partagé de la Clairière. Les nouveaux plans narratifs doivent privilégier la même méthode, sans refaire de film lorsque les éléments du jeu évoluent.

## Combat de la clairière

La nouvelle traversée du Scénario ouvre cette carte après la saisie du prénom. Le fondu suivant le bond passe par `BattleScreen.OpenClearingTutorial` et charge l’unique scène `SideBattle.tscn` avec l’herbe réellement récoltée. Le raccourci direct passe par la même scène. Le duel tutoriel est une rencontre temporaire scénarisée, sans récompense de campagne. Les reprises Camp/Temple existantes ne repassent pas par ce duel.

- Les six exercices guident l’attaque classique, la garde, Perce-nuit, le soin par objet, l’analyse détaillée et l’Atlas, puis le changement de rang et la portée. L’état réel du loup est 60/100 PV et 20 garde au départ ; Morsure est son talent inné. La victoire réelle intervient au cinquième tour.
- Au bouton Continuer de la victoire, `ClearingIntro.OpenAfterBattle` réinstancie la même scène peinte à l’emplacement du duel. Le loup n’est plus présent et la plante reste cueillie. Deux dialogues et quatre orientations précèdent une aide aux commandes : ZQSD, flèches, clic sur le sol ou directement sur les éléments interactifs. La reprise du contrôle attend la dernière validation manuelle. Le nouveau parcours ne redéclenche jamais le combat.
- `ClearingReturn.cs` définit le masque de navigation de la peinture (sol praticable, racines et obstacles), le trajet au clic via `CampGrid`, les mêmes commandes clavier et V que le Camp, et la zone de sortie Est autour de (1632, 288). Le joueur atteint réellement le passage avant le fondu.
- La destination est l’entrée ouest existante du Camp, (208, 864), près d’Anselme. Le Camp est d’abord présenté dans le moteur : fondu, recul de la caméra en vue d’ensemble, retour au Porteur, marche guidée du Porteur sur le chemin existant jusqu’à (296, 800). Anselme quitte son poste et marche jusqu’à (240, 824), puis l’interpelle : un point d’exclamation discret précède le retournement du Porteur et le dialogue. Son nouveau point d’interaction reste raccordé à sa position, y compris à la reprise du Camp. L’interface et les commandes restent suspendues pendant ce court plan ; les objets visibles uniquement en suivi ne sont pas dévoilés. En mouvement réduit, seul le fondu, la vue entière et la marche sont conservés. Anselme interpelle ensuite le Porteur : dialogue personnalisé, rappel du suivi principal en bas à droite, puis notification et nouvel objectif « Allez voir le maître d’œuvre Basile ». Chaque fenêtre se valide à la main ; le recrutement reste inchangé. Le premier checkpoint durable est enregistré au Camp ; le duel tutoriel reste hors de la persistance de campagne des futurs combats. Rien n’est raccordé au Hall ni au Palier.
- Les marqueurs `CLEARING_FREE_RETURN_OK`, `CAMP_WEST_ARRIVAL_OK` et `CAMP_ARRIVAL_CAMERA_OK` exigent le parcours réel après la victoire, et `desktop-flow-smoke` passe maintenant par la clairière depuis le titre avant le Camp et le Temple.

## Modifier le décor

La scène `ClairiereDecor.tscn` est la source chargée par le jeu. Le fichier `assets/clairiere/map.json` décrit les mêmes placements pour les outils. Reporter les changements de la scène dans ce relevé. Les coordonnées logiques du tableau sont 1 672 × 941.

- La peinture `sous-bois.webp` porte le sol et le lointain derrière les deux arbres. Les sprites `arbre-ouest.webp` et `arbre-est.webp` du groupe `grands-arbres` ont un déplacement horizontal limité à −56 et +38 unités pour ne pas exposer les coupes. Leurs coefficients sont respectivement de 0,089 et 0,054. Garder les branches de premier plan séparées. Les buissons, le bois mort, les plantes et les éléments proches ajoutés par-dessus ont leurs propres sprites.
- Pour régler une occlusion, conserver la position visuelle et modifier le `z_index` de la pièce à partir de son appui réel au sol. Dans le relevé, `key` vaut dix fois cet indice. Plus l’indice est élevé, plus la pièce est proche du spectateur. Les appuis du Porteur et du loup commandent leur tri même pendant un saut.
- Garder `metadata/parallax` à zéro pour les appuis fixes. Réserver les faibles valeurs négatives aux lointains et positives au premier plan. Le cadre large dispose de 7,5 % de marge de zoom pour suivre le Porteur sans découvrir de bord vide. Les deux branches proches de la caméra sont des découpes indépendantes. Les buissons du lointain glissent en sens inverse par rapport au sol. Le rapprochement conserve ce décalage. La caméra anticipe le bruit à gauche, puis se centre entre le Porteur et le loup. Le mode réduit conserve le zoom narratif et neutralise le suivi et la parallaxe.
- Dans `FrameShot`, `track` amortit la cible du regard. `drift` est appliqué au déplacement optique, plafonné à 110 unités sur X et 46 sur Y. Prévoir une marge hors cadre pour toute découpe dont un bord est franc. Le test compare les positions aux deux extrémités de la recherche et vérifie aussi le plan d’écoute.
- Une seule médicinale violette est placée dans la Clairière ; elle est dévoilée pendant le zoom, sans copie flottante. Le point d’exclamation indique la découverte ; la plante devient ses tiges coupées lors du ramassage, et la notification présente l’objet obtenu. La fougère qui réagit au bruit et la médicinale violette ont des rôles dans `ClearingIntro.cs`. Conserver ces références et leurs pivots en déplaçant les pièces.

## Réemployer les effets

Construire un `MapAtmosphere` par carte après le chargement du décor. Le parent reçoit les passes de dessin. Les effets suivent donc naturellement le zoom du monde et restent sous l’interface. Les valeurs sont exprimées en coordonnées du monde. Les couleurs utilisent un alpha faible, la lumière est additive.

```csharp
var contacts = new MapAtmosphere.Body[1];
var atmosphere = new MapAtmosphere(world,
    pools: [new(new(720,440),new(245,55),-.32f,new Color(1,.72f,.38f,.085f))],
    beams: [new(new(940,195),new(370,46),-.62f,new Color(1,.74f,.46f,.07f))],
    count: 12, groundZ: -1800, backZ: 200, frontZ: 1300, reducedMotion: false);

// À chaque mise à jour, après déplacement des acteurs.
contacts[0] = new(foot, 42, lift);
atmosphere.Update(dt, contacts, dust: .65f);
```

- `Pool` décrit un centre, deux rayons, une inclinaison en radians et une teinte. Placer les nappes sur les zones déjà éclairées de la peinture. Les grains sont distribués au-dessus de ces ellipses, sur deux profondeurs. La graine rend la distribution reproductible. Éviter les faisceaux qui coupent un élément opaque, en choisissant leur position et leur indice de profondeur.
- Réutiliser le tableau des corps. Un rayon nul masque une ombre. La hauteur du saut élargit et atténue l’ombre sans changer son ancrage. `Lamp` reçoit le point lumineux, sa projection au sol, le niveau de dessin de la main et une couleur. `highlight` permet un accent ponctuel sur un objet observé.
- Appeler `KickUp(point, direction)` une fois au départ d’un saut. Les huit grains se dispersent à l’opposé du mouvement pendant 350 ms. Le mode réduit les désactive.
- Le pinceau radial, le matériau additif et les grains sont créés à l’entrée dans la salle. Aucun filtre plein écran, aucune lumière physique par grain. Mesurer le temps par image sur le matériel cible, hors capture vidéo, avant de densifier les effets.

## Atlas du loup

`loup-walk.webp` contient huit cases de 320 × 160 en quatre colonnes et deux rangées, lues de gauche à droite. Ligne d’appui des pattes à 140 px, échelle 0,5. Un cycle couvre 84 unités de déplacement. Cette marche sert à l’arrivée depuis la gauche et ne fournit pas huit directions différentes. Les poses d’arrêt, de grondement, de repli et de bond sont séparées. Contrôler le raccord du dos, les pattes porteuses et la lisibilité de l’épaule en plan rapproché.

## Contrôle visuel

Observer le plan large, la cueillette, la sortie du bois mort et le bond. Vérifier la lisibilité de la plante, l’absence de transparence parasite autour du poil, la projection de la lanterne lors des changements de direction et l’ombre au sol pendant la détente. Refaire le passage en mouvement réduit. Le test automatique ne remplace pas ces vérifications.

## Trouvailles du Camp et inventaire du prologue
Les cinq positions de `assets/camp.json` sont de vrais sites d’interaction, visibles et interactifs seulement à portée du halo au sol pendant l’activation de l’Art du Porteur « À travers le voile ». Le zoom ne constitue plus une condition. Les cristaux donnent deux Babioles du camp et les trois plantes donnent trois Herbes médicinales. Les objets communs n’ont pas de prix de vente ; seule l’herbe est utilisable (soin de 20 PV, plafonné par le domaine). Le chapitre Inventaire du Carnet affiche les quantités et autorise le soin du Porteur à partir des ressources réellement obtenues au verdict du loup. Les IDs d’acquisition, les objets consommés, PV et PM sont conservés dans le checkpoint local v1 (compatibilité des sauvegardes antérieures) et transférés au Temple. Les trouvailles ne réapparaissent pas après sauvegarde ni consommation.

## Passe picturale du prologue

La direction retenue le 23 décembre combine les silhouettes en pixels, les lavis du manuscrit et la lumière chaude des trouées. Dans le prologue, le bord doré irrégulier remplace le contour rectangulaire des panneaux de dialogue. Les petits boutons restent distincts des illustrations. Les repères du combat restent ceux de BattleProjection.

- `Veilles.cs` produit deux masques de pigment de 512 × 96 partagés par les panneaux. Le texte et la zone cliquable restent à l’intérieur du rectangle d’origine. La matière déborde de quelques pixels.
- La perspective des héros s’applique aux deux axes. La respiration au repos conserve les pieds comme origine. Les silhouettes de la carte reçoivent un liseré orienté vers le haut et la droite. La chaleur de la lumière suit des bandes obliques calculées à partir de la position au sol. Il s’agit d’un éclairage stylisé sans test d’occlusion par les arbres.
- Au Camp, les points de contact et la lampe du Porteur alimentent MapAtmosphere. Le vent module les toiles et la lumière. Pour Silas, les cases 1 et 2 de la planche existante alternent pendant la marche. La position d’interaction accompagne le panier. La clairière conserve les huit poses du loup, avec une menace puis un repli avant le bond.
- SideBattle conserve le calcul des actions et le moment des impacts. Lors d’un changement volontaire de rang, les quatre héros emploient leur planche latérale. La figure du loup blessé passe en position basse puis disparaît après le dernier impact.
- `--reduced-motion` coupe entre autres la respiration, les rafales, les poussières et le recul de préparation. Le déplacement indispensable et le changement de pose restent visibles.

### Vérification reproductible

Lancer `godot -- --clearing-intro-autoplay` dans le projet .NET compilé. La démonstration parcourt la cueillette, la rencontre, les leçons, l’Atlas, la victoire, la marche vers la sortie est et les trois pages d’Anselme. Le Porteur se dirige ensuite vers Basile, la caméra se rapproche et la démo se termine. Les écritures de sauvegarde sont désactivées par NativePrologueSave pour cet argument.

Contrôler la ligne des pieds, les bords des panneaux, le passage devant les tentes et la lisibilité des textes en vue générale et rapprochée. Les tests sans rendu vérifient les positions projetées, les poses, la navigation et la reprise. Ils ne mesurent ni la lisibilité ni les performances GPU.
