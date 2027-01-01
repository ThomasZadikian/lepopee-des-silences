# Référentiel des sprites — Pixel expressif A

**Le tome des silences - Infinite way.** Thomas a validé le 29 décembre 2026 la déclinaison du modèle A d’ASTRA en exploration et au combat, puis ses animations. Ce document fixe un seul référentiel réutilisable de dessin et de mouvement pour les personnages du client natif. Il complète la [charte du Gothique des Veilles](gothique-des-veilles.md), sans changer les décors aquarellés, les portraits, les règles de progression ou les effets des sorts. Il ne prescrit pas de squelette maillé 3D : l'animation repose sur des dessins 2D complets et des repères communs.

## Références visuelles

- [Gabarit exploration et cycle de marche](pixel-expressif/exploration.svg), [planches de recherche validées](pixel-expressif/modeles-exploration-valides.jpg).
- [Gabarit combat et chronologie du contact](pixel-expressif/combat.svg), [planches de recherche validées](pixel-expressif/modeles-combat-valides.jpg).
- [Loup, appuis et poses de la clairière](pixel-expressif/loup-ouverture.jpg).
- [Les cinq habitants du Camp](pixel-expressif/camp-residents.jpg) et [les dix-neuf habitants de No’Ooluth](pixel-expressif/noooluth-residents.jpg), portraits d’origine et nouvelles poses exportées.
### Squelette commun de création

| Usage | Fichier de travail | Repères |
|---|---|---|
| Héros et habitants mobiles | [Exploration](pixel-expressif/gabarit-exploration.svg) | 5 directions, repos et 8 appuis doublés |
| Personnage de profil | [Combat](pixel-expressif/gabarit-combat.svg) | 16 cellules, enracinement, extension, impact et retour |
| Héros en état spécial | [Expressions](pixel-expressif/gabarit-expressif.svg) | 8 cellules, ordre de `ExpressiveBattlePoses` |
| Créature à quatre pattes | [Quadrupède](pixel-expressif/gabarit-quadrupede.svg) | 16 cellules, colonne, appuis avant et arrière, museau |

Dupliquer le fichier adapté. Le groupe `guides` contient la grille et le sous-groupe `squelette`. L'or indique le pivot et les repères utiles, le bleu le premier plan, le violet le côté éloigné. Adapter ces repères au personnage, dessiner dans `sprites` puis masquer `guides` et `labels` avant export RGBA. Chaque dessin doit contenir l'accessoire, les extrémités et les vêtements. Laisser de l'air autour du contour. Un point lumineux ou une particule détachée de la silhouette doit être rendu séparément pour conserver une mesure fiable de la portée.

Le quadrupède est un guide de profil pour une nouvelle créature. Le loup garde ses deux planches spécifiques de douze cellules. Une entité flottante conserve son axe, sa hauteur de vol et ses états propres. Un PNJ fixe reprend uniquement les poses utiles à son activité. Conserver les sources de création séparées des ressources chargées en jeu.

Ces choix ne changent pas les images des dialogues, les portraits illustrés ou les figures d'ennemis hors du périmètre validé. Pour un nouveau personnage, conserver ses propres traits, âge apparent, tenue, accessoire et silhouette ; les héros ne servent pas de silhouettes recolorées aux habitants. Le vocabulaire visuel A est un pixel expressif nettement dessiné : contours sombres chauds, groupes de pixels lisibles, ombres opaques, touches lumineuses limitées. Les proportions humaines autour de trois têtes sont un repère de dessin, pas un même corps imposé à chaque âge ou morphologie. Mina reste plus petite, Satyr a son manteau et sa mèche, Hizumi sa robe et son ruban, le Porteur sa capuche et sa lanterne. La taille relative des acteurs existants est conservée. Loup : silhouette quadrupède complète, poids lisible aux pattes, fourrure et cicatrice conservées.

## Atlas d'exploration commun

Le contrat d'exécution est implémenté par [`ExplorationCharsets`](../../apps/game-desktop/ExplorationCharsets.cs). Il est la source des dimensions et contrôles ; appliquer la même convention aux héros et aux habitants qui se déplacent.

| Élément | Convention |
|---|---|
| Texture | PNG transparent, 2176 × 640, 5 lignes × 17 cellules de 128 × 128 px. Échantillonnage nearest, `FilterClip`, aucun lissage de texture de sprite. |
| Ancre | Point d'appui (64,114) dans chaque cellule ; marge transparente ≥ 1 px horizontalement, ≥ 2 px en haut. Le tri de profondeur et les collisions utilisent la position du pied dans le monde, indépendamment de la silhouette. |
| Lignes | S, SE, E, N, NE, puis miroir contrôlé des directions opposées. Vérifier la latéralité de tout accessoire ou cicatrice ; ne pas inverser à l'aveugle un modèle asymétrique. |
| Créneaux | Cellule 0 arrêt ; 16 créneaux de marche, huit dessins réellement distincts × deux créneaux, ordre séquentiel. À 4,6875 unités par créneau, 75 unités de sol par cycle (cadence visuelle réduite de 20 %). Les PNJ du Camp utilisent 45 unités dans leur échelle locale. La vitesse réelle, la distance de déclenchement des rencontres (30 unités par pas de jeu) et les sauvegardes restent inchangées. |
| Dessin | Contact, amortissement, passage, sortie, contact opposé, amortissement opposé, passage opposé, sortie opposée. Dessiner le mouvement des membres et les accessoires dans la pose entière ; conserver forme du torse, tête et appuis. Pas de rebond de caméra imposé, pas de variation artificielle de zoom par pose, pas de rotation de maillage. |
| Contrôles | Chaque cellule a ≥100 pixels opaques, appui à ±2 px. Huit dessins de marche différents par ligne ; écart de hauteur ≤3 px au sein d'une ligne, ≤5 px entre les arrêts des orientations. Les nouveaux héros ont été dessinés sur les quatre phases validées, plus quatre poses intermédiaires ; le hash seul ne justifie pas un dessin. |
| Lanterne | `PorteurLantern` utilise le centre du verre mesuré sur chaque dessin, indexé par orientation/pose et miroir. Le scintillement et la lumière existants demeurent indépendants. |

**Habitants.** `NoOoluthResidentArt.ResidentKeys()` rassemble les identités chambre/hôtel, cité, marchands et laboratoire issues de la narration et des stations. `VerifyAll` vérifie les atlas et portraits importés pour les 20 habitants actuels (dont l’Inconnue) et refuse la réutilisation exacte du même atlas entre deux identités. Le Camp conserve cinq identités : Anselme et Silas se déplacent ; Basile conserve ses positions scénarisées, Iria et Nora leurs poses de travail. Les figures fixes ne doivent pas se mettre à marcher pour satisfaire une règle de sprite ; leurs poses statiques de même famille sont vérifiées séparément. L’Inconnue en ville emploie, outre le charset 5 × 17, une planche d’écriture 5 × 4 (512 × 640), même pivot et même silhouette. Ses poses de carnet n’altèrent ni sa collision ni sa position. Voir [sa patrouille](noooluth-inconnue.md). Préserver les obstacles, interactions, positions, lumière, priorités de clic et scénarios. Ne modifier ni les silhouettes de la faune écologique ni les scénarios d'une carte pour meubler cette migration.

Le loup de la cinématique d'ouverture possède un parcours à orientation définie. Son atlas natif spécifique de 8 dessins (4 × 2 cases 320 × 160, appui 160,140) est conservé comme format d'export, avec le même style A et les poses de menace, accroupissement et bond séparées. Il garde ses points de passage et la chronologie de la scène. Les atlas de faune ont leurs propres contrats, notamment pour le déplacement écologique et les animaux marins ; appliquer le vocabulaire graphique sans imposer une anatomie humaine.

## Combat : présentation et chronologie

[`BattleCharsets`](../../apps/game-desktop/BattleCharsets.cs) conserve le contrat historique d'un atlas 4 × 4 (768 × 576, cellules 192 × 144, ancre 96,132, hauteur de repos déclarée). Les dessins des héros restent lisibles à l'échelle de la projection et la formation maximale doit rester visible. La sélection, le masque de hit-test, les positions de rang et le placement de l'interface ne changent pas. Les états dédiés du modèle A sont résolus par [`ExpressiveBattlePoses`](../../apps/game-desktop/ExpressiveBattlePoses.cs) : garde, invocation, PV critiques, victoire, préparation, action, récupération, impact. Les quatre héros possèdent un atlas supplémentaire de huit cellules (768 × 288), sans supprimer la cadence historique des seize cellules.

| État | Direction artistique |
|---|---|
| Repos | Attitude personnelle stable, pas de glissement ; regard orienté vers l'adversaire. |
| Action | Le Porteur se sert de sa lanterne ; Mina commande Ourson ; Satyr mobilise son livre ; Hizumi son sceptre. Ne pas remplacer un effet, un sceau, une trajectoire magique ou les sons préexistants. |
| Défense / impact | Préparation discrète, contact lisible, réaction, récupération. La pose ne tranche pas si l'action réussit, si un effet est résisté, ou s'il y a critique. |
| Faiblesse / victoire | Posture spécifique à la personnalité, état visuel conditionné par les PV ou le verdict réel, sans nouvelle mécanique. |
| Loup | Dessins dédiés du loup, pose d'affût, deux bonds avant réception au contact, mouvement de retour à orientation opposée, ombre ancrée au sol. Le bond est un décalage d'image visuel distinct de la position de rang. |

### Mouvement partagé en combat

Le code de [SideBattleMotion](../../apps/game-desktop/SideBattleMotion.cs) prépare une trajectoire par événement de mêlée. Il mesure les bords opaques à hauteur comparable, dans le sens de l'attaque et à l'échelle projetée. La réduction des mouvements neutralise cette approche. Les déplacements de rang, effets de sort, scripts et résultats restent sous le contrôle du rejeu.

| Cas | Mise en scène |
|---|---|
| Mêlée standard | Appui, approche, cellule 9 au contact, récupération au rang. Une frappe manquée s'arrête 24 unités plus tôt. |
| Porteur | Élan et rebond. Le verre de la lanterne est repéré sur les atlas de marche, d'action et d'expression. |
| Mina | Le geste de commande est maintenu pendant la course d'Ourson. |
| Satyr et Hizumi | Ouverture anticipée du livre et levée du sceptre pour les incantations. Les attaques physiques suivent l'arme effectivement annoncée. |
| Bestiaire | Appuis lourds pour la Salamandre, dérive pour les esprits, détente tardive du Guette-vase. Les poses d'affût et de vulnérabilité lisent le statut réel. |
| Capacités spéciales | Chuchotement, Gerbe de flamme, Disparition et Regard infini disposent d'une séquence de poses propre. L'Œil garde son mouvement scénarisé. |

### Regard et travail des PNJ

`ExplorationCharsets.Attention` oriente un habitant disponible vers le joueur à portée. Le retour à l'orientation initiale se fait après 18 unités supplémentaires pour éviter les aller-retours au seuil. Le dessin pivote d'une direction à la suivante sans déplacer le pied. Les échanges entre habitants, la marche, les briefings et les scènes de l'hôtel gardent la priorité. Le mouvement réduit désactive le regard d'ambiance. Au Camp, Iria et Nora reprennent leur pose de travail après leur dialogue. Basile conserve sa mise en scène.

### Référence de la clairière

Le loup est agrandi de 20 % à partir de ses appuis dans la scène d'approche et le duel. L'envergure de l'ombre et la longueur de foulée suivent cette échelle. Les positions tactiques et les fichiers d'origine restent inchangés.

Le Porteur prend appui, s'élance et revient de face. Le loup se ramasse, bondit deux fois, mord, puis repart en deux foulées. La portée est calculée dans les repères des dessins, depuis le museau ou la lanterne jusqu'à la silhouette adverse. La lumière suit le verre selon la pose. Perce-nuit part de la lanterne levée et conserve son origine pendant le retour du bras.

Pour vérifier la clairière, lancer `--clearing-intro-smoke` puis le même scénario avec `--reduced-motion`. En mouvement normal, les deux traces `CLEARING_DUEL_CONTACT_OK` contrôlent le contact sur les pixels opaques avant la résolution des dégâts. En mouvement réduit, les déplacements sont supprimés et la lanterne reste en position de repos pendant le tir. Le scénario `--training-smoke` contrôle aussi les atlas, les points lumineux, les cinq trajectoires et les gestes de l’équipe avec la formation de contrôle du Hall. Vérifier `SIDE_BATTLE_TEAM_MOTION_OK` et, dans la clairière, `RESIDENT_ATTENTION_OK`.

**Invariant essentiel.** L'autorité du replay, les timings de `BattleMotionTiming`, le contact `BattleCharsets.Progress` (0,54) et les règles du moteur restent identiques. Les animations dessinées s'inscrivent entre préparation, contact et récupération sans créer un impact, un effet, un déplacement de rang ou une action supplémentaire. `BattlePaint` et ses atlas servent toujours les effets des compétences. Les poses de garde, d'impact, d'invocation et de victoire ne changent ni les PM ni les dégâts. Lors de l'activation du mouvement réduit, préserver la lecture de l'action et le verdict, réduire le mouvement visuel et conserver le moment du contact. Le loup dispose de 12 poses supplémentaires et d'un atlas de retour ; ne pas refléter son image deux fois. Les portraits et la présentation des dialogues d'avant-combat restent disponibles.

## Nouvelle figure : checklist de livraison

1. Identifier son portrait, sa taille relative et son identité, et choisir la référence A validée. Créer le test de silhouette dans le décor avant de produire toutes les orientations.
2. Dessiner la planche d'exploration, les poses utiles en combat et les accessoires ; garder le master source. Vérifier chaque cellule et les phases en mouvement, y compris arrêt, reprise, diagonales, changement de rang, garde et KO/victoire le cas échéant.
3. Exporter à l'ancre prévue et enregistrer toutes les associations dans le registre réel (`WalkPath`, `NoOoluthResidentArt`, `BattleCharsets`, `ExpressiveBattlePoses`) plutôt que créer un second index indépendant. Les sprites fixes, animaux et figures hors anatomie humaine peuvent garder leur format d'export existant ; documenter leur ancre et leur contrôle.
4. Ne jamais modifier les timings, les animations de sorts ou le déplacement physique d'une entité pour compenser une image mal préparée. Contrôler le pied, le tri, la portée, la lumière et le mode de mouvement réduit.
5. Lancer [`verify-native.ps1`](../../apps/game-desktop/scripts/verify-native.ps1) : `EXPLORATION_CHARSETS_OK`, `CAMP_RESIDENT_CHARSETS_OK`, `NOOOLUTH_RESIDENT_CHARSETS_OK`, `WOLF_EXPRESSIVE_INTRO_OK`, `SIDE_BATTLE_PIXEL_EXPRESSIF_OK`, `WOLF_PIXEL_EXPRESSIF_LIVE_OK`, `SIDE_BATTLE_TIMING_OK`, `PERCE_NUIT_PAINT_OK`, `MINA_BEAR_PAINT_OK`, `SALAMANDER_BREATH_PAINT_OK` et autres preuves historiques. Ne pas baisser un test pour faire passer une planche. Contrôler la véritable capture en jeu sur Windows à taille réelle si l'environnement le permet, et signaler séparément une maquette, un test headless et une recette graphique.

## Bestiaire actuel — prologue, introduction et No’Ooluth

Le référentiel s'étend aux créatures réellement combattues : loup, Veilleur, Particule, Salamandre géante, Guette-vase et Œil du rêve. Ne pas imposer l'anatomie humaine ni une taille uniforme aux monstres. Leurs portraits et illustrations restent les références d'identité.

- Veilleur : étoffe spectrale, préparation et réactions distinctes ; la transparence de Disparition reste calculée par le statut réel.
- Particule : membrane et noyau bioluminescents dessinés, pulsation puis Chuchotement ; l'onde et ses dégâts conservent leur trace existante.
- Salamandre géante : quadrupède rouge, anticipation et ouverture de la gueule pour Gerbe de flamme ; la peinture de flammes et l'Aura brûlante restent indépendantes de la figurine. Les poses de charge en exploration sont distinctes des poses de préparation de l'attaque pour éviter un glissement.
- Guette-vase : plaques dorsales végétales, gorge ocre, pattes palmées ; seize dessins dans le charset. Le statut d'affût sélectionne la cellule 4 et la vulnérabilité de la gorge la cellule 6. Ces poses lisent le statut du moteur sans en modifier la durée. L'encre demeure invisible dans le marais avant découverte (yeux et rides de l'eau uniquement).
- Œil : silhouette dorée/améthyste et iris violet, douze dessins originaux dans seize cellules. Le même atlas sert aux apparitions du Temple, à l'arrivée de No'Ooluth et à la plateforme du rêve ; le portrait illustré et l'ancienne figurine du Palais sont conservés séparément. La lévitation et le déplacement de Regard infini restent ceux du scénario.

Les personnages et leurs adversaires partagent les mêmes repères, pas les mêmes poses ni les mêmes proportions. La scène de combat choisit les cellules selon les événements existants et conserve les hauteurs projetées, les rangs, l'accès clavier/souris, les effets de sorts, les jauges et les dialogues. Le contrôle `SIDE_BATTLE_MONSTERS_PIXEL_EXPRESSIF_OK` impose au moins huit dessins distincts par nouvelle figurine. `MONSTER_PIXEL_EXPRESSIF_LIVE_OK` prouve l'utilisation de la planche dans les combats réels de la Folie, Grotte, Marais et du rêve de Mina.
