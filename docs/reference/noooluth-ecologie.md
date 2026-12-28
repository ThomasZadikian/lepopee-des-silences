# No’Ooluth · Faune et écosystèmes

Référence de conception du 26 décembre 2026 issue de [la proposition d'Astra](https://chatgpt.com/c/6b2fafa7-8b14-83eb-87ea-d70acd90e0d4?messageId=7af523eb-7a09-544c-b9ca-7c6e22b02f39), acceptée par Thomas avec une correction : les prédateurs nocturnes se nomment **Noctaires**, non Veilleurs. Le Veilleur du Temple demeure inchangé. Thomas a validé le survol du bassin. Sa nature, son rôle dans le récit et ses éventuelles mécaniques restent à définir. La trame d’arrivée est inchangée.

## Catalogue d'espèces

La donnée versionnée [catalog.json](../../apps/game-desktop/assets/noooluth-ecology/catalog.json) est consommée par le client pour ses habitats. Les espèces, compatibilités et comportements sont une base de conception ; les paramètres placés sur un habitat sont seuls actifs. Les choix détaillés de climat, nombre hors grands troupeaux, rayons et vitesse restent des réglages de production, non des règles narratives définitives.

| Espèce | Intention d'observation et d'exploration |
|---|---|
| Oréanes | 5–12 quadrupèdes herbivores, adultes de 6–12 hauteurs de personnage. Cou courbé, peau vert ardoise, excroissances de fougères, mousse sur les anciens. Les adultes protègent les jeunes ; respiration et queue indépendantes. Vers les eaux en accalmie, vers les hauteurs avant la crue ; traces dans les fougères, vibrations, rides de l'eau et oiseaux qui s'envolent. |
| Vélocères | 15–30 bipèdes à grandes jambes et membranes ambrées. Certains paissent, d'autres surveillent. Fuite collective devant un joueur trop proche ; membranes changeant de couleur avant l'orage. |
| Cuirassés de tuf | Massifs, plaques dorsales volcaniques, proches des ankylosaures. S'enfouissent sous la chaleur ; l'œil et le mouvement trahissent le faux rocher. |
| Arborins | Reptiles à quatre ailes, bonds et planés de branche en branche. |
| Longues-Aigrettes | Échassiers bleu pâle, chasse immobile puis plongeon du bec. |
| Léviathins des vasques | Amphibiens semi-aquatiques ; dos et yeux émergent et dessinent un sillage. |
| Écorchebrumes | Reptiles volants aux immenses ailes, courants ascendants du massif, ombre fugace sur le sol. |
| Ramures rouges | Herbivores du bosquet écarlate ; ramures camouflées dans les plantes. |
| Tisseurs des racines | Arthropodes, filaments argentés révélés par la rosée. |
| Fouisseurs de craie | Reptiles sous les plateaux, poussière précédant leur sortie. |
| Nacrelles | Poissons translucides en bancs, irisations sous l'eau ou la glace. |
| Papillons lunaires | Papillons du bassin, ailes lumineuses, colonies autour des floraisons et près des frondes rétractiles. Conserver le visuel du laboratoire déjà validé ; variantes locales à dessiner. |
| Salamandres luminescentes | Colonies familiales, ligne phosphorescente et traces passagères ; peuvent guider vers des lieux cachés. |
| Méduses aériennes | Poche translucide, filaments flottants, suivent les courants d'air chaud ; rares, fonds humides. |
| Noctaires | Prédateurs fins à quatre yeux réfléchissants. Silhouette hésitante derrière les feuilles, recul quand approchés. Pas une rencontre forcée ; futurs combats à définir. |

La biodiversité implique des intervalles de silence et des habitats identifiables, non une densité uniforme ou des apparitions ininterrompues.

## Six états et effets picturaux attendus

| État | Indices, végétation et faune |
|---|---|
| Accalmie | Migrations, points d'eau, pollinisation, jeunes animaux ; fougères ouvertes, traces de passage. |
| Gel | Givre progressif, souffle, cristaux, poissons sous la glace, refuges thermiques. |
| Sécheresse | Ondes de chaleur discrètes, poussière, feuilles recroquevillées, boue fissurée, dernières eaux ; cuirassés en repos. |
| Orage/crue | Rafales, éclairs diffus, montée des eaux, branches flottées, faune vers les refuges hauts. |
| Obscurité | Floraison nocturne, bioluminescence, frondes repliées, prédateurs discrets et essaims. |
| Transition | Retrait des eaux, rosée, vapeur, arcs lumineux partiels, empreintes fraîches et animaux qui reviennent. |

Autres intentions : vagues de vent dans les **calques végétaux indépendants** (pas de déformation des objets solides), plusieurs directions lumineuses cohérentes avec les trois astres, rayons irréguliers, pollen doré dans les rais, gouttes ponctuelles, brume basse, réactions au passage (végétaux, insectes), eau avec reflets fragmentés, feuilles et remous de la faune, ombres aériennes et désaturation atmosphérique des lointains. Aquarelle clair-obscur, grain et contours diffus, appuis et ordre d'occultation du jeu. Favoriser les effets peints existants plutôt que dupliquer les particules ou les lumières.

Les événements rares proposés (non activés) sont la grande migration, l'éclosion collective, la floraison en vague, la chasse aérienne, la pluie de spores, l'effondrement naturel et le silence précédant une vibration du colosse. Tout événement qui modifie un chemin doit rejoindre le contrat de terrain/passage et préserver une issue sûre ; aucune règle de colosse avant le scénario de Thomas.

## Faune dans le client Godot

Le catalogue comporte 15 espèces dans 24 habitats, répartis entre les six biomes sauvages. Treize atlas sont rangés dans `apps/game-desktop/assets/noooluth-ecology/species/`. Les papillons lunaires et les salamandres utilisent la planche du bassin. Les sept intentions d’événement du catalogue restent indépendantes du survol.

### Troupeaux

- Les Oréanes suivent le contour de leur circuit en fonction de la distance parcourue. Les adultes et les jeunes alternent marche et pâture. Le cycle inclut trois haltes. Le gué utilise un espacement plus large pour les virages serrés.
- Les Vélocères broutent en petits groupes autour de leur itinéraire. Les sentinelles restent tête haute. La proximité déclenche une fuite échelonnée, puis un regroupement. Une nouvelle alerte demande un déplacement du joueur et la fin du délai de récupération.
- `NoOoluthHerd` conserve le pied, la vitesse, le sens et l’avancement de chaque membre. La simulation vérifie le sol tous les quatre pixels au maximum. La longueur des foulées dépend du gabarit. Les poses et leurs points d’appui sont dans `sprite-atlases.json`.
- Les deux troupeaux ont huit orientations. Le cap dépend du déplacement après collision. Une marge angulaire et un bref délai stabilisent les changements de vue. À l’arrêt, le dernier cap est conservé. Les profils et les trois-quarts utilisent une symétrie gauche/droite.
- Pour les Oréanes, `NoOoluthOreane` sélectionne une silhouette peinte entière (profil historique de six poses et planche `oreanes-marche-v2.webp` de quatre vues par trois poses) dans les huit directions, sans découpe ni déformation de cou. Les deux vues diagonales sont réfléchies pour leur opposée. `NoOoluthStride` conserve les contacts logiques et la phase de marche pour choisir les images ; ils ne sont plus les sommets d’un maillage visible. Pour les Vélocères, `NoOoluthVelocere` conserve quatre poses par vue de `veloceres-vues.webp`, sans oscillation synthétique du corps. Les papillons et salamandres alternent des silhouettes entières de leurs atlas. Les pivots correspondent aux appuis, non à la boîte du dessin ; le mouvement réduit tient la pose initiale.
- `NoOoluthFlutter` anime les ailes autour du thorax et la nage depuis la tête vers la queue. Les colonies du bassin utilisent les mêmes articulations que les marais. Les tests de mouvement comparent les semelles à cap constant dans les huit directions et vérifient les articulations en mouvement réduit.
- Le budget de la vue écologique est de 48 individus. Les groupes hors champ cessent d’être dessinés. Après une longue absence ils retrouvent leur place sur le circuit courant. Les flancs et les décors de premier plan s’atténuent devant le Porteur. Les animaux ne bloquent ni le chemin ni les interactions.

### Eau, vent et précipitations

Les vaguelettes et les impacts sont calculés dans le repère du monde, à l’intérieur des polygones d’eau. Le pigment et la distance à la berge modulent la réfraction. Le gel coupe le déplacement optique. La sécheresse préserve les fonds déjà peints. L’orage anime des rides elliptiques, l’obscurité apporte des reflets froids et le reflux des éclats chauds.

La pluie et la neige utilisent trois plans de vitesses différentes, avec au plus 480 particules par effet météo. Les champs suivent le vent indépendamment du déplacement de la caméra. Le climat local de chaque secteur est respecté pendant un repli. La ville est exclue des précipitations. Les lianes restent fixées en haut et les fougères au sol. Les champignons ne ploient plus comme les feuilles.

### Survol du bassin suspendu

Dans le client Godot .NET, lancer `godot -- --noooluth-passage` depuis `apps/game-desktop` pour commencer sur la rive sud en accalmie, sans écriture de sauvegarde. Avec `--developer`, F8 permet de tester les changements de climat. Pour le jeu normal, le départ demande un sol praticable, les commandes disponibles et une accalmie sans transition en attente. La zone correspond à x de 410 à 1230 et y à partir de 605 dans le repère du tableau de 1672 × 941.

Le survol est ambiant. Il se joue une fois par chargement de la scène, sans modifier la progression, le calendrier, les routes, les découvertes ou le rôle de l’Œil du Visionnaire. Le joueur peut marcher. Une carte ou un menu qui bloque la marche suspend la séquence. Quitter les limites du bassin ou perdre l’accalmie locale libère l’ombre, le reflet, le souffle et la créature. Une interruption consomme cette apparition pour la scène courante. Une reprise depuis une sauvegarde peut la rejouer.

| Temps | Signal `PassagePhase` | Repère |
| --- | --- | --- |
| 0 s | `approche` | Quatre Vélocères sur la rive et début de l’ambiance |
| 4,9 s | `envol` | Envols successifs, puis fuite le long de la berge |
| 12,6 s | `ombre` | Front d’ombre sur le bassin, frondes et reflets du passage |
| 22,8 s | `regard` | Ouverture de l’œil aux bords jaunes et à la pupille violette |
| 30,2 s | `retrait` | Fermeture de la paupière et remontée |
| 47,5 s | `lumiere` | Retour progressif de l’éclairage |
| 56 s | `fin` | Retrait des éléments temporaires |
| En cas de sortie | `interrompu` | Arrêt avant la fin |

Le mode mouvement réduit coupe les particules, les envols, le déplacement de caméra lié à la créature et les oscillations secondaires. La silhouette traverse encore le bassin. Les quatre Vélocères de la rive font partie de la mise en scène, en complément des populations du catalogue.

### Vérifications

Le test `--noooluth-ecology-smoke` parcourt un cycle complet de chaque troupeau dans chacun de ses climats. Il contrôle les haltes, les appuis logiques, la distance entre deux images, la fuite et le retour au calme ; vérifie les marges transparentes des 21 cellules entières des Oréanes, le gel des images avec mouvement réduit, le fondu de présence, la pause sans destruction des sprites et les sept trajets nocturnes contre chacun des quatre masques d’eau du bassin. Il teste ensuite la scène avec des départs de contrôle dans le marais et sur la rive, les signaux, les matériaux du lac et des frondes, la marche, la pause, la fin et le passage au gel.

Pour la recette graphique, observer en jeu une berge avec F8, les Oréanes dans le marais, les Vélocères sur le plateau et le survol avec et sans mouvement réduit. Vérifier l’alignement des pattes au retournement, le contact des ombres, le défilement des flocons, la lisibilité du Porteur sous la carapace et le retour du son à la normale. Le contrôle automatique sans écran ne mesure ni les images par seconde sur GPU ni le mixage audible.

En mode exploration, l’écologie garde ses silhouettes et son horloge figées lorsqu’un menu suspend le déplacement. Une annonce de climat défavorable amorce le fondu des groupes concernés ; le nouveau terrain reste l’autorité des appuis et aucune créature aquatique n’est dessinée hors de l’eau. Les Léviathins du bassin gardent un circuit en eau profonde commun à l’accalmie et à la transition ; les salamandres nocturnes limitent leur évitement aux polygones d’eau réels.
