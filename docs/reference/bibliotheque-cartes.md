# Cartes peintes · Bibliothèque et correction des profondeurs

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

Le Camp V2 est la référence de fabrication validée le 22 décembre 2026. Le Camp et le nouvel atrium du Temple disposent d’un rendu natif en 16 groupes. Le Hall et le Palier conservent leurs rendus à part. Pour le Palais, le moteur de jeu conserve l’autorité sur les déplacements, les portes et les interactions.

## Trouver une pièce

Depuis `apps/game-client`, lancer `npm run dev` et ouvrir **/map-library.html** sur le serveur Vite. La [galerie](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/map-library.html) sert au développement. Elle montre les textures sans animation, les assemblages reconstitués, les identifiants utilisés dans le Camp et un exemple de placement copiable. Changer le suffixe de l’identifiant à chaque copie. La recherche accepte notamment `west/tent`, `shovel` ou `Foyer`.

| Source | Usage |
| --- | --- |
| [Découpes](https://github.com/ThomasZadikian/lepopee-des-silences/tree/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/painted-map/art) et [clés](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/painted-map/textures.ts) | 90 images WebP avec transparence. Garder les marges qui servent aux raccords. |
| [Assemblages](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/painted-map/assemblies.ts) | 11 ensembles réutilisables. Les 19 pièces du foyer comprennent les cendres, 14 pierres et quatre bûches. Le feu est animé séparément. |
| [Placement du Camp](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/camp/campScenery.ts) | 205 instances, dont le balisage et les accessoires de fouille dans `campFieldKit.ts`. Chaque adresse est unique sur la carte. |
| [Modèle](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/painted-map/scenery.ts) et [projection](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/painted-map/projection.ts) | Ancre, profondeur, mise à l’échelle et empreinte. |
| [Rendu Vue](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/painted-map/PaintedScenery.vue) | Les objets partagent le contexte d’empilement des personnages. Les plans peints laissent passer les clics. |

## Corriger un passage en jeu

1. Lancer le client en développement. Dans le Camp en vue entière, appuyer sur **F8**. Le point cyan indique les pieds du Porteur. Les zones rouges indiquent les obstacles portés par le décor. Elles ne représentent pas les limites des chemins.
2. Choisir la pièce dans la liste. La ligne jaune est son seuil de superposition. Vérifier le sens de marche dans les deux directions. L’affichage « devant » ou « derrière » compare les profondeurs, même lorsque les deux silhouettes sont éloignées horizontalement.
3. Si le personnage apparaît devant trop tôt, augmenter **Décalage**. S’il reste caché trop longtemps, diminuer cette valeur. Le champ modifie uniquement le rendu local. **Rétablir** revient à la définition de cette pièce. Fermer F8 suspend les essais, recharger les efface.
4. Reporter la valeur retenue dans le fichier de placement. Pour la tente basse, les pieds du décor sont à 741 et le décalage vaut −60. Le seuil est donc 681. Essayer −32 déplace le seuil à 709. Les coordonnées restent inchangées. Corriger la partie en cause, par exemple `west/flap` pour le pan droit. Pour avancer toute la structure, préférer `depthShift` afin de conserver les écarts internes.
5. Si le Porteur **traverse** le pied d’un meuble, modifier son empreinte. Si la toile ou un accessoire glisse au mouvement, vérifier qu’aucun `drift` n’a été appliqué à une pièce ancrée et vérifier les marges des découpes solidaires. Une erreur de perspective ne se corrige pas avec le seuil.

### Exemple pour une autre salle

Depuis un dossier frère de `painted-map`, déclarer les pièces en unités du tableau. Les valeurs ci-dessous illustrent trois opérations distinctes.

```ts
import {assemble, piece, type Piece} from '../painted-map/scenery';
import * as kit from '../painted-map/assemblies';

export const pieces: Piece[] = [
  ...assemble('archives', 820, 560, kit.fieldDesk, {
    scale: .85, depthShift: 8, edits: {journal: {x: 40}},
  }),
  ...assemble('abri', 345, 741, kit.trailTent, {
    edits: {tent: {depth: -32}},
  }),
  piece('tabouret', 'seat', 'luggage', 570, 580, 70, 64, {
    depth: -12, shadow: .93, footprint: {ellipse: [0,-15,30,15]},
  }),
];
```

- `x,y` indiquent le milieu du bord inférieur du cadre transparent. L’axe Y augmente vers le joueur. Le tri se fait au dixième d’unité. À égalité, l’acteur est devant. Réserver `front` et `back` aux plans inconditionnels.
- `pivot` décale verticalement l’ancre des ombres et d’une éventuelle projection. Les éléments au sol sont rigides par défaut. Réserver `drift` aux plans flottants (branches, feuillages proches) et ne pas utiliser `relief` sur les structures ancrées du Camp. `fabric` révèle localement le Porteur uniquement derrière une toile proche.
- `ellipse` contient le centre local et les deux rayons. `polygon` contient les paires de coordonnées locales. Le miroir horizontal s’applique aussi à l’empreinte. Une pièce sans empreinte est purement visuelle.
- `edits` modifie une copie avant mise à l’échelle. `depthShift` s’ajoute après la mise à l’échelle. Modifier la définition dans `assemblies.ts` seulement pour une correction voulue sur toutes ses utilisations.

## Créer une carte

1. Choisir la lumière du lieu selon le [Gothique des Veilles](gothique-des-veilles.md). Composer en vue entière, à angle oblique fixe. Préserver le grain du papier dans les demi-teintes, les ombres indigo et les reflets chauds localisés. Garder le pixel art des personnages net.
2. Peindre le sol dégagé et le fond avec une marge de mouvement. Compléter les surfaces cachées derrière les objets mobiles. Détacher par exemple les jambages avant et arrière, les vantaux, les ferrures mobiles et le halo. Garder la même origine sur les pièces jointives. Enregistrer chaque nouvelle découpe en WebP transparent dans `art/`, puis sa clé dans `textures.ts`.
3. Reprendre les 16 groupes du Camp comme guide de découpage. Forêt et sol forment les fonds. Ruines, rochers, sous-bois, intérieurs, mâts, toiles, haubans, bagages, fouilles, foyer, lanternes et premier plan contiennent les objets. Ombres et lumières viennent du rendu. Adapter les motifs au lieu. Le nombre de groupes ne fixe pas le nombre de profondeurs.
4. Pour une carte Vue, suivre [CampScene](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/camp/CampScene.vue). Le cadre de référence utilise `container-type:inline-size`. Le décor et les acteurs restent frères. `viewVariables` reste local aux plans qui bougent. Passer les fonds propres à la salle et utiliser `actorOrder` pour chaque personnage. Le sol, la visée du clic et le masque restent dans le même repère. La projection CSS est une approximation affine du prototype 3D. Pour une scène Three.js, réutiliser les données de placement et adapter le tri aux unités de la scène.
5. Pour une marche locale, exclure les empreintes avec `blocks` lors de la construction du masque, comme dans [camp.ts](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/camp/camp.ts). Recalculer ce masque si le placement change pendant le jeu. Pour une carte serveur, vérifier les obstacles auprès de la définition autoritaire.
6. Tester la vue entière, le suivi, le mouvement réduit, le retour arrière, les passages devant et derrière, les extrémités du cadrage et les points d’approche des PNJ. Une porte animée doit conserver son seuil. Contrôler le coût en mouvement sur le matériel cible.

## Teintes fixes

Le jeu utilise des variantes prêtes à afficher pour les couleurs fixes. Les originaux restent dans `art/` pour la galerie et la création de nouvelles cartes. Pour ajouter une variante, renseigner `painted-tones.json` puis exécuter `python scripts/dev/bake-painted-map-tones.py` depuis la racine (Pillow requis). Les variantes conservent les dimensions et le canal alpha. Les sources lumineuses animées restent séparées. Le client regroupe les ombres fixes dans une seule image d’arrière-plan ; leur placement se déduit des objets. En vue suivie, il ne dessine pas les objets fixes qui se trouvent au-delà du cadre et de sa marge. Les plans dérivants et les objets qui émettent de la lumière restent affichés pour ne pas couper leurs effets au bord.

## Recette du Camp

Depuis `apps/game-client`, exécuter `npm test -- src/features/camp/ src/features/painted-map/` puis `npm run test:e2e -- camp-scenery camp-close-details camp.spec`. Playwright utilise le client réel avec des réponses HTTP simulées. Vérifier manuellement F8 avec le client de développement. Cet outil et la galerie sont absents du parcours de production.


## Atrium du Temple (Godot, 24 décembre)

La composition 02 (Atrium des arcades) a été retenue avec passage ouvert. Le fond peint est dégagé et sans figure ; la porte en ruine laisse voir un corridor au fond. Le format logique est de 2 400 × 1 350, contre 1 600 × 900 pour le prototype. Le Porteur conserve une taille fixe en unités du monde, indépendamment de la taille du tableau. La stèle est facultative ; franchir le passage sans l’examiner termine seulement le prototype du vestibule. Aucun raccord vers le Hall ou une nouvelle salle n’est inventé.

- `apps/game-desktop/assets/temple/atrium.json` : ancrages normalisés, polygone marchable et empreintes des objets. Les 16 découpes WebP individuelles réutilisables sont dans `temple/atrium/`, en plus du fond. Les ressources d’objets possèdent des mipmaps préchargés et mutualisés par texture, sans conversion image pendant la marche.
- `TempleAtriumScenery.cs` : architecture, sol, seuil, colonnes, stèles, autels, débris, céramiques, fouilles, caisses, balisage, végétation, luminaires, ombres, lumière et premier plan sont 16 groupes contenant de vrais nœuds de rendu. 38 pièces placées, 30 empreintes ; 5 843 cellules praticables (16 unités), soit 1 495 808 unités carrées de surface mesurée sur le masque. Les props solides et les personnages sont triés ensemble par le pied ; aucun étirement du mobilier. Seuls quelques éléments d’encadrement non bloquants dérivent, désactivés en mouvement réduit. Lumière et poussière partagent le rendu `MapAtmosphere`, teinte locale des figures via `PicturalCharacterLight`.
- `TempleScene.cs` : clic, clavier, interaction avec la stèle, passage déjà ouvert, vue entière par défaut et suivi V. Le Carnet et le verrou des Arts restent présents ; aucun Art ni énigme n’est déclenché par cette refonte.
- `NativePrologueSave` : `TempleLayout=1` identifie les nouvelles coordonnées ; une reprise de l’ancien vestibule revient à l’entrée sûre (au seuil si déjà franchi), avec nom, inventaire et observation conservés. Une sauvegarde de l’atrium conserve son point praticable et accepte un passage ouvert sans lecture préalable.
- `--temple-layer-preview` révèle les groupes réels puis fait parcourir la salle au Porteur via le même pathfinder, sans enregistrer une partie. `--temple-smoke` vérifie les empreintes, le contournement de l’autel, le passage sans stèle, le zoom et la progression. Le contrôle `TEMPLE_LAYERS_OK` est exigé dans le parcours complet.


Les proportions des accessoires sont contrôlées par rapport à la hauteur opaque de la planche du Porteur (88 pixels sur cellule de 128, projetée sur 125 unités). Les tables restent environ à hauteur humaine pour l'ensemble établi et matériel, les jarres, caisses, cordes et instruments sont ramenés à leur échelle physique ; les colonnes demeurent monumentales. Leurs empreintes suivent la réduction autour des pieds ; le test échoue si un accessoire dépasse la borne de sa catégorie.
