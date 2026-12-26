# No’Ooluth — fiche de reprise pour Astra

## 1. Intention et canon validés par Thomas

No’Ooluth est un écosystème de type jurassique, immense et luxuriant mais aussi inquiétant, découvert sous le temple. Ce n'est pas une succession de salles : il doit donner la sensation d'une petite carte du monde. Les trois soleils, la forêt préhistorique et l'entité lovecraftienne haute de près d'un kilomètre font partie de l'identité du lieu. Le colosse est distinct de l’Œil et du Palais. Au centre, le massif porte un Palais réellement présent mais **inatteignable** : le même phénomène de voile empêche de l'approcher. La capitale est une vaste cavité unique creusée au pied du massif entre la Canopée et la Mer des racines, non une ville composée de tunnels.

La faune et la flore se sont adaptées biologiquement aux brusques évolutions des astres ; certaines espèces sont capables d'anticiper des changements. Les canopées et reliefs protègent partiellement des chaleurs désertiques et du froid arctique. L'objectif est de survivre plusieurs jours, d'observer les cycles et de revenir dans des zones transformées. Les habitants n'ont ni magie ni Arts : leurs connaissances de l'astronomie et de la météorologie ont permis de bâtir des instruments qui prédisent **les sept prochains jours glissants** de leur système particulier. Plus loin, la prédiction devient trop incertaine. Des machines peuvent légèrement infléchir le climat local, pas commander les trois soleils. Les héros découvrent ce savoir étranger ; ils ne l'apprennent pas comme un nouvel Art.

## 2. Les six états climatiques

Ce ne sont pas quatre saisons terrestres ni un simple filtre de couleur. Un état peut changer les appuis, les eaux, la hauteur, les obstacles, les plantes, les itinéraires et les observations disponibles. La récurrence des phases et leur durée ne sont **pas encore arrêtées**. La logique astronomique pourra combiner observations des positions des trois astres, irradiance, inertie thermique/hydrologique, relief et exposition. Elle ne prétend pas résoudre le problème général à trois corps.

| État | Clé technique | Fonction ludique et exemples |
| --- | --- | --- |
| Accalmie | `calm` | Déplacements sur les terres et rives normalement accessibles, flore et faune stables ; phase d'arrivée et de référence. |
| Gel | `frost` | De vrais sols de glace donnent accès à des îlots, rives ou zones sous des racines auparavant inaccessibles. |
| Sécheresse | `dry` | Retrait des eaux, lits praticables, sédiments, fossiles et strates exposés. |
| Orage / crue | `storm` | Des passages bas sont noyés ; les chemins hauts et autres appuis restent utiles. Flore et observations de crue changent. |
| Obscurité | `dark` | Flore nocturne et bioluminescence ; certaines frondes se rétractent et libèrent des passages. |
| Transition | `transition` | Reflux ou transformation temporaire ; accès à de nouveaux sédiments, empreintes et recoins. |

Un cycle possible évoqué pour le futur : accalmie → convergence/sécheresse → refroidissement/orage → retrait/gel → occultation/obscurité → transition. Ce n'est **pas** un calendrier validé ou implémenté. Le bouton de test F8 suit actuellement un ordre technique différent, sans valeur scénaristique. Une éclipse d'un seul soleil ne suffirait pas à créer l'obscurité générale ; la géographie et/ou le ciel particulier du lieu doivent l'expliquer.

## 3. Ce qui fonctionne déjà dans Godot

- Une seule scène continue : emprise 18 400 × 10 455, six biomes naturels de 3 à 4 lieux (20), neuf espaces de transition et une capitale composée de deux plaques techniques. 30 lieux nommés, 31 plaques jouables, 18 reliefs décoratifs, 34 raccords bidirectionnels et 16 groupes de rendu. Les noms des régions sont provisoires. Ne pas réduire le volume ni remplacer la forêt par des chemins rectilignes.
- 20 sous-zones remaniées en accalmie, 30 variantes structurelles supplémentaires, 50 peintures au total. Certaines associations zone/état gardent la géométrie d'accalmie et changent l'ambiance. Le registre régional résout simultanément la peinture, le sol praticable, les obstacles, rampes/hauteurs, eau, objets, profondeur, itinéraires et découvertes. Les 34 raccords inter-plaques restent utilisables dans les six états ; les fermetures actuelles sont principalement locales, **pas encore des verrous de quête entre grandes régions**.
- 42 repères provisoires liés à un état : 20 ont une variation physique d'appui selon la phase et 22 sont des observations d'ambiance/écologie. Ne pas les traiter comme des récompenses, quêtes ou PNJ déjà finalisés.
- Carte complète et mini-carte partagent les mêmes coordonnées, le brouillard de découverte, les accès actuels et les marqueurs. Un lieu connu reste connu lorsqu'un passage se ferme ; aucun chemin inconnu n'est dévoilé d'avance. Raccourci M, carte via menu/bouton, pas de zoom manuel.
- Le passage d'état préchauffe les textures proches, conserve le pied, la caméra, l'inventaire et la carte. Si l'appui occupé n'est plus praticable, le changement est différé jusqu'à un appui stable. Les secteurs distants sont chargés à la demande. Les 16 couches ne sont pas les collisions.
- Mode isolé de test : `-- --noooluth-preview --noooluth-regional=calm` (remplacer par `frost`, `dry`, `storm`, `dark`, `transition`), puis F8. En scénario, l'arrivée demeure en accalmie ; **aucune horloge, prévision à sept jours, météorologie autonome ni système de repos opérationnel n'a encore été implémenté**.
- La première version bêta du territoire n'est plus un mode jouable. Cette version est la version de référence.

## 4. Ouverture narrative raccordée

Le corridor mène directement à l'Acte II en accalmie. Les quatre héros découvrent la forêt, Satyr analyse les lieux, Hizumi se heurte au voile, la caméra révèle le colosse et les trois soleils. Satyr évoque les risques astraux. L’Œil enlève Hizumi ; Mina échoue à le retenir puis interrompt la poursuite du Porteur. Le groupe décide de se mettre à l’abri pour survivre et retrouver Hizumi.

L'objectif devient **Trouver un abri**. Le tutoriel présente uniquement carte et mini-carte, sans expliquer ni annoncer la météo. La cinématique tourne en direct dans le moteur (pas de vidéo). Après la scène, le Carnet et les Arts n'exposent plus Hizumi ni Apaisement, mais ses ressources et notes acquises sont conservées. La sauvegarde enregistre la scène terminée, son absence, la carte et le climat ; elle ne rejoue pas le récit au chargement. Les anciennes sauvegardes déjà avancées conservent leur emplacement et leurs quatre héros jusqu'au retour à l'arrivée.

## 5. À construire et auditer ensuite

- Calendrier, ordre/durée des phases, anticipation météorologique sur sept jours, présentation diégétique des instruments scientifiques, abris/repos/campements et conséquence du climat sur la survie. Thomas définira les machines, la cadence et la scène pédagogique. Pas de changement arbitraire, de téléportation ou de blocage définitif si un joueur est sur un passage temporaire. Prévoir des délais d'évacuation et refuges stables.
- Scénario guidant les héros vers la capitale ; cheminements et verrous naturels cohérents (racines, rochers, cours d'eau, éventuellement ennemis trop dangereux). Pas de fermeture arbitraire par script, ni d'accès au sommet du massif. Thomas décide les PNJ, événements, énigmes, rencontres, mini-boss et récompenses. Plus tard, la jungle mène à la caverne de cristal puis à l'entrée du Palais.
- Trois catégories séparées : quête principale, découvertes locales et événements régionaux (suites de quêtes faisant évoluer l'univers). Les 42 repères sont une base de conception, pas des événements finalisés.
- Audit artistique : aquarelle clair-obscur vivante, éclairages/particules discrets, sprites pixel HD-2D cohérents, objets à leur juste échelle, chemins et reliefs non répétitifs. Contrôler chaque raccord, collision et altitude ; vérifier l'occlusion par pied et les belvédères de contemplation. Ne pas déformer le décor ni transformer les six phases en simples shaders.
- Audit technique : streaming, cache préchauffé, reprise des archives et changement de climat en déplacement. Piste à mesurer : le menu des sauvegardes appelle plusieurs fois la disponibilité de No’Ooluth et recharge les manifestes ; partager ce résultat de disponibilité par écran pourrait éviter un coût redondant, sans compromettre la validité de chaque slot.

### Sources et preuves dans le dépôt

- [Référentiel du territoire](noooluth.md), [règles climatiques et canon astronomique](noooluth-exploration-climatique-lab.md), [trame narrative](noooluth-intentions-narratives.md).
- `apps/game-desktop/assets/noooluth/world.json`, `assets/noooluth-regional/registry.json` et ses manifestes ; `NoOoluthRegionalClimate.cs`, `NoOoluthClimate.cs`, `NoOoluthRegionalPrewarm.cs`, `NoOoluthTerrain.cs`, `NoOoluthCartography.cs`, `NoOoluthProgress.cs`, `NoOoluthOpening.cs`.
- Preuves natives validées : `--noooluth-regional-smoke` (6 états, 42 découvertes, 34 raccords), `--noooluth-smoke` (traversée des 31 plaques et retour), `--noooluth-opening-smoke`, `--noooluth-resume-smoke`, `--faille-flow-smoke`, `--title-smoke`. Vérifier également l'exécutable Windows issu de la CI avant de le considérer validé.

## Reprise après l’audit d’Astra

Le bassin suspendu (« Nuit des frondes ») a désormais une intégration native dédiée, documentée dans [la référence No’Ooluth](noooluth.md#bassin-suspendu--extension-de-la-forêt). Cette extension n’adopte pas le prototype autonome comme nouveau moteur : les peintures et animations sont réemployées ; les six variantes, les quatre masques nocturnes, la sélection d’appuis, la carte, le Carnet et les archives restent sous le contrôle de l’exploration existante. Les chiffres ci-dessus décrivent l'état remis à Astra avant son audit.

Le plan directeur [Les douze traversées](noooluth-douze-traversees.md) est validé par Thomas comme référence de conception. Les 34 fiches, trois expéditions, 38 liaisons permanentes et douze liaisons exclusives sont conservées dans `noooluth-design/` en complément de cette fiche de reprise historique.
