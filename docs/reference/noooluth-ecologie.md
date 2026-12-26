# No’Ooluth · Faune et écosystèmes

Référence de conception du 26 décembre 2026 issue de [la proposition d'Astra](https://chatgpt.com/c/6b2fafa7-8b14-83eb-87ea-d70acd90e0d4?messageId=7af523eb-7a09-544c-b9ca-7c6e22b02f39), acceptée par Thomas avec une correction : les prédateurs nocturnes se nomment **Noctaires**, non Veilleurs. Le Veilleur du Temple demeure inchangé. Le colosse est un élément de gameplay confirmé ; Thomas élaborera lui-même ses mécaniques. Ne pas décider sa nature, ses actions précises, ni modifier la trame d'arrivée.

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

## Premier lot natif

- Catalogue de 15 espèces et 7 événements naturels (les événements et les espèces sans habitat sont des définitions seules).
- Quatre habitats nocturnes peints : deux colonies de salamandres et deux de papillons lunaires dans les marais 2 et 3. Réemploi de la planche validée du bassin, sans modification de son laboratoire ni remplacement des fonds. L'appui aquatique est vérifié sur le masque d'eau ; les sprites n'ont ni collisions, ni combat, ni récompenses. Des variations de taille suggèrent adultes et jeunes.
- Simulation découplée du streaming : horloge logique commune aux habitats, budget borné ; proche = poses, réactions et trajectoire individuelle ; moyen = pose fixe et tracé simple ; éloigné = aucun sprite. Recherche et occupation de la zone à partir de la caméra et du pied. La recréation de la scène picturale lors d'un changement climatique ne réinitialise pas l'horloge. Les colonies nocturnes se fondent progressivement à l'apparition et cessent d'être rendues hors de leur climat ou sous une UI masquant l'exploration. Mouvement réduit = poses fixes.
- Pas de nouveaux états narratifs ni de sauvegarde de particules. Aucun changement de la topologie, du cycle astronomique, des rencontres ou de l'enlèvement. La future version des migrations qui influencent la géographie devra préserver ses états utiles et les partager avec les passages et la cartographie.
- Les Oréanes, Vélocères, Cuirassés et autres espèces exigent encore leurs planches d'animation, habitats, trajectoires, migration entre secteurs, signaux climatiques et vérifications visuelles ; ne pas annoncer les troupeaux comme jouables avant ces étapes. Approche recommandée : une première migration d'Oréanes, sans passage bloquant tant que le contrat de transition locale n'est pas prêt, puis une deuxième population pour éprouver l'anticipation d'orage et les refuges.

Vérification : `--noooluth-ecology-smoke` depuis le lanceur natif (catalogue, habitats, conditions, trois distances, mouvement réduit, scène réelle, suppression des sprites après changement climatique).

## Assemblage des 15 espèces

Les treize planches alpha complémentaires (plus les deux espèces du bassin déjà validées) sont raccordées au catalogue, aux 24 habitats des six biomes sauvages et aux 50 combinaisons climat/habitat. Les atlas à pivots stables sont regroupés sous `assets/noooluth-ecologie/species/` et leurs séquences sous `sprite-atlases.json`. Les Oréanes ont de longues migrations réparties au sol : les adultes et jeunes gardent leurs proportions, les groupes peuvent dépasser le cadre. Les autres espèces suivent leur habitat réel, réagissent à l'approche du joueur, à une annonce de météo, ou gagnent des refuges propres à leur état. Les habitats terrestres et aquatiques sont vérifiés sur les surfaces actives, les animaux ne bloquent pas le joueur. Pas de combat ni de récompense ajoutée arbitrairement.

Les phénomènes rares décrits dans la référence restent des propositions d'événements indépendants à mettre en scène ultérieurement (les sept entrées ne constituent pas des scripts actifs). Le colosse est volontairement hors périmètre, en attente de Thomas et Astra. La faune déjà mobile, les mouvements des végétaux et les particules des six climats fournissent la vie actuelle du monde.
