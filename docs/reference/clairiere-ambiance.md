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
| `godot --headless -- --clearing-intro-smoke` | Contrôle du scénario, des huit poses et du chargement réel du duel jusqu’à sa résolution |

## Combat de la clairière

Le fondu suivant le bond passe par `BattleScreen.OpenPreview` et charge directement l’unique scène `SideBattle.tscn`, configurée pour la clairière. Le raccourci direct passe par le même point d’entrée. L’ancienne scène intermédiaire `ClearingEncounter.tscn` a été retirée. La scène conserve les rangs, les commandes, les cibles, le journal et les ancrages communs. Les sélecteurs de scénarios de test restent dans l’entraînement.

- A ouvre le ciblage. Cliquer sur le loup ou appuyer sur 1 pour confirmer. Échap annule le ciblage ou ouvre le menu. G active la garde, P passe le tour. Les boutons de rang suivent les déplacements légaux du moteur.
- `ClearingEncounter.Start` associe la fiche de départ de Player au loup provisoire (46 PV, affinités neutres). `TacticalCombatFactory.CreateFromRoster` déploie les combattants. Le modèle commun utilise le combat actif de la traversée. Les événements du moteur alimentent la présentation.
- Le mode de démonstration utilise une traversée temporaire sans récompense ni sauvegarde durable. Le Porteur commence sans objet ajouté. Voir le [guide du combat](../../apps/game-desktop/COMBAT-TRAINING.md).
- Le contrôle automatique vérifie le passage de la cinématique à la scène commune, la sérialisation en mémoire, le déplacement, le passage de tour, le redémarrage, la garde, le ciblage, la fin et le retour au titre. Marqueurs attendus `CLEARING_INTRO_SMOKE_OK`, `CLEARING_DUEL_OK scene=SideBattle` et `CLEARING_RETURN_OK`.

## Modifier le décor

La scène `ClairiereDecor.tscn` est la source chargée par le jeu. Le fichier `assets/clairiere/map.json` décrit les mêmes placements pour les outils. Reporter les changements de la scène dans ce relevé. Les coordonnées logiques du tableau sont 1 672 × 941.

- La peinture `sous-bois.webp` porte le sol et le lointain derrière les deux arbres. Les sprites `arbre-ouest.webp` et `arbre-est.webp` du groupe `grands-arbres` ont un déplacement horizontal limité à −56 et +38 unités pour ne pas exposer les coupes. Leurs coefficients sont respectivement de 0,089 et 0,054. Garder les branches de premier plan séparées. Les buissons, le bois mort, les plantes et les éléments proches ajoutés par-dessus ont leurs propres sprites.
- Pour régler une occlusion, conserver la position visuelle et modifier le `z_index` de la pièce à partir de son appui réel au sol. Dans le relevé, `key` vaut dix fois cet indice. Plus l’indice est élevé, plus la pièce est proche du spectateur. Les appuis du Porteur et du loup commandent leur tri même pendant un saut.
- Garder `metadata/parallax` à zéro pour les appuis fixes. Réserver les faibles valeurs négatives aux lointains et positives au premier plan. Le cadre large dispose de 7,5 % de marge de zoom pour suivre le Porteur sans découvrir de bord vide. Les deux branches proches de la caméra sont des découpes indépendantes. Les buissons du lointain glissent en sens inverse par rapport au sol. Le rapprochement conserve ce décalage. La caméra anticipe le bruit à gauche, puis se centre entre le Porteur et le loup. Le mode réduit conserve le zoom narratif et neutralise le suivi et la parallaxe.
- Dans `FrameShot`, `track` amortit la cible du regard. `drift` est appliqué au déplacement optique, plafonné à 110 unités sur X et 46 sur Y. Prévoir une marge hors cadre pour toute découpe dont un bord est franc. Le test compare les positions aux deux extrémités de la recherche et vérifie aussi le plan d’écoute.
- La fougère qui réagit au bruit et la médicinale violette ont des rôles dans `ClearingIntro.cs`. Conserver ces références et leurs pivots en déplaçant les pièces.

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
