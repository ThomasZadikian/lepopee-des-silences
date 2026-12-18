# Atlas peints des effets de combat

**Infinite Way, branche de travail `feature/room-2`.** Source d’art : archivage livré
`Sorts-01-Edene` (SHA-256 `8d0ac585b1181268e9ac8058fbabb42a392e502f25fdf6b2af12a6690d39e823`).
Le brief [Animations des techniques](animations-techniques-palais.md) reste l’inventaire métier.
Les 158 PNG transparents et le manifeste (100 entrées, 254 variantes) sont repris tels quels.
Les GIF, le catalogue de visualisation et le lecteur externe ne sont pas livrés dans le client.

## Contrat de présentation

- Le client projette les pieds, le buste et les autres ancrages à partir des positions habituelles de
  la scène Three.js / SVG. Les effets peints sont composés sur cette même scène, sans capture vidéo
  et sans modifier la taille physique des combattants. Le couloir reste ouvert. Le cadrage recule
  sur Jugement et se rapproche pour la frappe invoquée de Mina. Les autres actions gardent le cadrage
  tactique ; les mouvements réduits désactivent ces changements de cadrage.
- Les tracés de lancement accompagnent les poses existantes. Seul le résultat révélé par le replay
  peut produire un contact, un soin, un renvoi, un rebond ou une détonation. L’impact ne calcule aucun
  dégât, ne retarde pas le replay, et ne modifie ni les effets des sorts ni leurs destinataires.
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
- Si un atlas ne charge pas, n’est pas reconnu ou ne correspond pas au résultat, le tracé existant
  reste disponible. On peut comparer l’ancien rendu avec `?painted-fx=off` (ou ajouter
  `&painted-fx=off`). Le même atlas peut être dessiné avec le décor SVG sans WebGL. Les
  signaux utiles au jeu, les nombres, le journal et les dialogues continuent indépendamment.

## Ajouter une recette

Associer un identifiant exact du moteur à une variante dans `paintedHeroFx.ts` ou
`paintedEnemyFx.ts`. Publier uniquement des calques correspondant à un événement que le
replay connaît déjà. Ne pas décider à partir d’un texte traduit, des PV seuls ou d’une
prévision de cible. Tester le chemin par `/run` en utilisant les réponses réelles du moteur,
ou en signalant explicitement que les réponses sont des fixtures. Comparer les cibles,
le journal et les valeurs au repli. Une référence dans le manifeste n’est pas, seule,
la preuve d’une rencontre ou d’une technique publiée.
