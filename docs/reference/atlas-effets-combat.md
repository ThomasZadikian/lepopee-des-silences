# Atlas peints des effets de combat

**Infinite Way, branche de travail `feature/room-2`.** Source d’art : archivage livré
`Sorts-01-Edene` (SHA-256 `8d0ac585b1181268e9ac8058fbabb42a392e502f25fdf6b2af12a6690d39e823`).
Le brief [Animations des techniques](animations-techniques-palais.md) reste l’inventaire métier.
Les 158 PNG transparents et le manifeste (100 entrées, 254 variantes) sont repris tels quels.
Les GIF, le catalogue de visualisation et le lecteur externe ne sont pas livrés dans le client.

## Contrat de présentation

- Le client projette les pieds, le buste et les autres ancrages à partir des positions habituelles de
  la scène Three.js / SVG. Les effets peints sont composés sur cette même scène, sans capture vidéo
  et sans modifier la taille physique des combattants. La caméra garde le cadrage
  tactique pour tous les sorts, y compris Jugement et Rémanence. L’annonce de cible précède
  le lancer et le guide de visée s’efface quand la trajectoire peinte prend le relais.
- Les tracés de lancement accompagnent les poses existantes. Seul le résultat révélé par le replay
  peut produire un contact, un soin, un renvoi, un rebond ou une détonation. L’impact ne calcule aucun
  dégât et ne modifie ni les effets des sorts ni leurs destinataires.
- Les figures de Mina sont des couches indépendantes. La figurine ne se déplace pas à leur place.
  Le signal de mise en place fait apparaître un repère pendant que l’état existe. Les détonations
  principales, propagées et de miniature reçoivent leurs propres calques. Les variants du Sillage
  se fondent sur la confirmation de l’état correspondant, pas sur les PV affichés.
- Les traces de lecture de Thomas traversent l’espace en partant du sujet. Jugement garde une onde
  par lancer et une réponse par unité à la séquence réelle. Les fissures, retombées, rebonds et
  renforts ne sélectionnent que les rangs, cibles et apparitions confirmés. Un rang sûr ne reçoit
  pas de calque de sol. Les accessoires d’équipement expérimentaux ne sont pas activés.
- Cadence et pivot proviennent du manifeste ; l’image de contact est alignée sur le signal du
  replay, pas sur le temps d’un GIF. Un état retiré, un KO ou la fermeture du combat interrompt
  ses boucles. Le cache d’images décodées n’appartient qu’au combat courant.
- Le catalogue peint est l’unique rendu des effets raccordés. Aucun ancien
  lancer, projectile, impact ou fissure ne remplace un atlas absent. Les
  ancrages, le ciblage, les nombres, le journal et les dialogues continuent
  indépendamment. Le même effet peint fonctionne sans WebGL et utilise
  une image fixe en mouvement réduit. Le cadran de Mina, les glyphes de
  Him’Lit et les autres éléments de chorégraphie propres au sort ne sont
  pas des rendus de secours.

## Rythme et finitions du Palais

- Le geste générique animé dure 736 ms en attaque de base et 960 ms pour un sort. Les poses
  et les planches partagent le même point de contact. La fenêtre de lecture entre deux
  destinataires reste indépendante de cette durée.
- Le Porteur prend appui puis envoie un arc de lumière. Son bouclier de Contre-garde s’ouvre
  même sans nombre à afficher. Amour fraternel sépare le soin de la protection. Alerte tactique
  ouvre un compas chez Thomas, puis distingue la garde dorée de la marque bleue sur un adversaire.
- Rémanence, Recomposition et le Sillage d’or apparaissent à portée de leur cible. La couture
  d’Écho sentinelle est conservée. Service rapide et Grand service ont le même premier vol.
  Seul le second peut rebondir vers le destinataire confirmé par le moteur.
- Les tracés de `PalaceInk.vue` et leurs règles dans `palaceInk.ts` utilisent l’horloge des atlas.
  Une finition est attachée au couple cible et instant de contact. Lien mutuel scelle les
  deux extrémités, Inquisition se ferme sur une éclipse. Les motifs de sol de l’entrée 99
  remplacent l’empreinte standard quand le motif est disponible. Les tracés animés sont
  désactivés avec les mouvements réduits.
- Les PV et le journal utilisent `battle`. Pour un ennemi vaincu, `stageBattle` garde sa
  place jusqu’au dernier impact lu. Ensuite le fondu de 340 ms et l’éclat de l’entrée 100
  se jouent sur place avant le regroupement. La fin de combat attend cette phase. Le mode
  sans animations et l’annulation de la lecture libèrent directement les places.

## Illustrations du Palais

Les sept WebP de `src/assets/combat-fx/signatures` complètent les planches. Le client les précharge selon les figures du combat.

- `action.basic.attack` et `skill.basic.strike` utilisent la figure alliée. Le grimoire de Thomas lance un prisme le long de la courbe. L’ours de Mina apparaît près de sa cible. Une blessure confirmée déclenche respectivement `bluehit` ou `pink`. Sur absorption totale, seule la garde réagit. Aucun dégât n’est déduit du trajet.
- Temps dérobé superpose le cadran peint de la planche de Mina et ses deux aiguilles indépendantes. La course des aiguilles s’arrête au contact de la technique. Le voile bleu se dissipe séparément des effets individuels, qui dépendent de l’état de paralysie transmis par le moteur.
- Dernière Porte projette deux battants sur chaque rang de `sentinelSeal.ranks`. La largeur s’adapte à la perspective et le rang sûr reste libre. Au déclenchement, seuls les rangs de `groundRanks` se fendent, même vides. Les impacts individuels suivent les résultats successifs. Le Sceau du Seuil réutilise la même animation de battants, de la pose à la fracture, mais sur son unique rang ciblé.

## Stabilité entre les traversées

Le préchargement et la lecture utilisent la même clé de présentation (`combatAnimationKey.ts`). Conserver la clé du sort lors des améliorations de puissance, de portée ou de nombre de cibles. Déclarer explicitement les variantes visuelles et les alias. Les phases distinctes comme `.release` gardent leur identité. Le journal conserve les données du serveur.

Le client précharge un petit socle partagé, les signatures des combattants
présents et les planches des techniques annoncées par la rencontre, y compris
pour les renforts. Les dépendances propres au résultat (critique, absorption,
réaction, etc.) sont préparées avant la lecture. Le client réessaie les
ressources en erreur ; en mode animé, il attend jusqu’à 650 ms. Les calques de lancement et d’impact disponibles sont figés pour l’action. Une illustration en retard devient utilisable au lancer suivant. Les effets persistants gardent leur propre cycle.

## Ajouter une recette

Associer un identifiant exact du moteur à une variante dans `paintedHeroFx.ts` ou
`paintedEnemyFx.ts`. Publier uniquement des calques correspondant à un événement que le
replay connaît déjà. Ne pas décider à partir d’un texte traduit, des PV seuls ou d’une
prévision de cible. Tester le chemin par `/run` en utilisant les réponses réelles du moteur,
ou en signalant explicitement que les réponses sont des fixtures. Comparer les cibles,
le journal et les valeurs au repli. Une référence dans le manifeste n’est pas, seule,
la preuve d’une rencontre ou d’une technique publiée.
