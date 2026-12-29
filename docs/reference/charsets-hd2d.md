# Figurines HD-2D — référence du Porteur A affiné

> **Création de sprites Godot.** Utiliser le [squelette commun et les gabarits Pixel expressif A](sprites-pixel-expressif.md#squelette-commun-de-création) pour les héros, les PNJ et les créatures. Les portraits et les illustrations gardent leurs propres formats.

La référence est le **pixel art compact sur décors aquarellés en clair-obscur**.
Les propositions harmonisées de Mina et Hizumi (24 décembre, aplats plus lisibles,
plis simplifiés, contours de même finesse et palette cohérente avec le Porteur
et Satyr) sont la référence visuelle pour les futurs PNJ et héros. Une seule
grammaire graphique pour tous : les silhouettes, accessoires, vêtements et tailles
propres aux individus demeurent distincts ; pas de mélange entre un sprite
très détaillé, un dessin haute résolution et un pixel art compact.
Les sprites ne sont pas des portraits miniatures. Les portraits, illustrations
en pied des fiches, peintures des pièces et éléments de décor demeurent des
ressources distinctes. Les nouveaux sprites s'adaptent à l'éclairage des
tableaux, pas l'inverse.

## Exploration

- Atlas des protagonistes : PNG transparent 2176 × 640, cellules 128 × 128.
  Cinq rangées (face, diagonale avant, profil, dos, diagonale arrière) ;
  l'orientation opposée se fait par miroir. L'index 0 est l'attente, les
  indices 1–16 présentent huit dessins distincts, chacun tenu deux indices.
- Ancre physique du pied : (64, 114). Aucun appui flottant, aucune variation
  de hauteur supérieure à 5 pixels entre les cinq poses d'attente.
- Tous les axes utilisent une même échelle ; pas de déformation, de
  respiration par étirement ou de poses obtenues par interpolation.
  Les pas suivent la distance parcourue, pas le nombre d'images affichées.
  Nearest et découpe d'atlas fermée.
- Le Porteur, Mina Omoncul, Satyr Omoncul et Hizumi Mastore conservent leurs
  silhouettes, coiffures, vêtements et accessoires respectifs.
- Les cinq résidents du Camp disposent chacun d'une feuille distincte,
  quatre poses sur cellules 160 × 148. Les poses assises et la découpe
  du maître d'œuvre devant son poste utilisent leurs ancres propres.
- Le loup dispose de huit dessins de marche et de poses spécifiques
  d'attente blessée, grondement, accroupissement et bond.

## Combat de profil

Atlas WebP transparents sans perte, 768 × 576, cellules 192 × 144,
pivot (96,132). L'index 0 est la pose de référence ; 0–3 animent l'attente,
4–11 l'action, 12–15 la réaction. Selon la figurine, cinq à seize dessins
distincts et leurs maintiens occupent les seize cellules. L'apogée de
l'action reste synchronisée sur le contact de l'événement ; les poses de
révérence, la garde et la lecture suivent les événements existants.
Le loup utilise son propre jeu de poses et le Tome Ouvert ses trois états
de pages dédiés au combat, sans remplacement de son asset de décor.
Les proportions projetées des figures restent propres à chaque combattant ;
l'agrandissement C de l'arène libère de l'espace sans règle de portée nouvelle.

Ajouter tout nouveau combattant à la projection, puis à `BattleCharsets`
avec sa hauteur réelle d'attente et son atlas dédié. Aucun substitut
illustré n'est dessiné à la place d'un charset manquant. Les tests de
planche vérifient chaque cellule (transparence, cadrage, hauteur, appui et
dessins distincts) et les tests de combat valident événements, rangs et impacts.

## Lumière

La variante C adapte la teinte des personnages à un champ de lumière
échantillonné dans la peinture : saturation dorée dans les zones chaudes,
ombres bleu-violet, liseré lumineux discret. Les données de lumière sont
calculées à l'initialisation, sans lecture des textures par image. Les
halos de ciblage conservent leur code couleur et les impacts gardent
leurs teintes propres. Les couches, placements, textures et effets des
décors existants restent inchangés.

## Appuis de combat selon la salle

La formation tactique et les dimensions des charsets ne dépendent pas du décor.
Pour un nouveau fond, établir une bande de sol praticable, en excluant les murs,
piliers, marches hors arène et premier plan. La même projection doit s'appliquer
au placement initial, déplacements, renforts et coordonnées des effets.
L'arène temporaire de la Folie est sombre, avec des lueurs bleues indépendantes et la
lanterne du Porteur ; elle n'est pas encore reliée à l'exploration.
