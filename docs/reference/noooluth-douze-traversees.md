# No’Ooluth · Les douze traversées

**Référence de conception validée par Thomas le 26 décembre 2026 — géographie, écologie et exploration.** Cette référence guide la construction de l'ensemble de la forêt. Elle ne constitue pas un manifeste exécutable ni une validation des futurs événements, récompenses, noms ou captures de toutes les cartes.

![Atlas schématique des douze traversées d’Astra](noooluth-design/traversees.webp)

- [Les 34 fiches d’aménagement et les trois expéditions d’Astra](noooluth-design/fiches-astra.md) : intentions détaillées extraites du HTML partagé, sans invention de données manquantes.
- [Modèle structuré des secteurs, liaisons, climats et expéditions](noooluth-design/traversees.json) : contrat de topologie de conception, non consommé par Godot. Les coordonnées sont **schématiques**, pas des coordonnées de collision.
- [Proposition originale et atlas interactif d’Astra](https://chatgpt.com/c/6b2fafa7-8b14-83eb-87ea-d70acd90e0d4?messageId=9815d981-da0a-5ee9-99f1-d127bf3d8d36). L'atlas complet reste consultable dans ce fil ; ne pas dupliquer ses 17 Mo de peintures embarquées dans l'exécutable.
- [Existant natif, bassin suspendu et règles de production](noooluth.md), [canon et arrivée narrative](noooluth-intentions-narratives.md), [reprise après l'audit d'Astra](noooluth-reprise-astra.md).

## 1. Intention et décisions

| Nature | Règle |
| --- | --- |
| Vision confirmée | No’Ooluth est un monde étendu, impossible et vivant, non un enchaînement de pièces. Une forêt de type jurassique luxuriant, par moments sombre, avec trois soleils, des écosystèmes très différents et des créatures sauriennes libres de toute obligation de reconstitution zoologique terrestre. |
| Géographie de référence | 34 secteurs jouables (dont deux plaques techniques de la capitale), 38 raccords permanents et 12 passages exclusifs, deux par climat. Le bassin, le lit des ammonites et la voûte vivante font partie du plan. Ce sont des objectifs de construction, pas des compteurs de contenu livré. |
| Jouabilité | Chaque climat change la manière d'explorer : des itinéraires nouveaux, des lieux et observations propres à l'état, des comportements de la faune et de la flore. Une simple recoloration ou un raccourci sans intérêt ne suffit pas. L'accalmie est un véritable état de jeu, pas une absence de gameplay. |
| Écologie | Des troupeaux et colonies de créatures sauriennes peuplent effectivement le monde. Ils se déplacent, réagissent aux astres, à l'environnement et au joueur. Le colosse est un véritable élément de gameplay, pas seulement une silhouette ou une cinématique. |
| DA | Aquarelle clair-obscur, 16 couches, proportions des charsets HD-2D existants, peintures vivantes, lumière et ombres ancrées dans la scène. Les animaux et végétaux sont des éléments indépendants, non collés en permanence aux fonds. |
| Canon | Le colosse, l’Œil et le Palais sont trois éléments distincts ; le Palais en haut du massif demeure physiquement inatteignable par le voile. Le groupe a déjà aperçu le colosse lors de l'arrivée. La capitale rassemble des êtres humains qui étudient les astres sans magie ni Arts ; prévision glissante à sept jours par observation/modélisation de leur système particulier. |
| À décider | Noms affichés définitifs, calendrier et durée des états, conditions narratives des chemins, récompenses, espèces exactes, règles du colosse, déplacements et seuils des événements, campements, économie de survie et combats. Thomas est l'auteur du canon. |

**État initial de la construction** : version publiée précédemment 31 plaques et 34 raccords ; bassin intégré dans le lot local `68a663ab` : 32 plaques, 36 raccords, 17 reliefs décoratifs, avec les six variantes et deux chenaux réactifs. Depuis ce jalon initial, les extensions L et V et les douze raccords exclusifs sont assemblés localement, avec contrôle du terrain natif. Les peintures du laboratoire du bassin sont intégrées, mais les états météorologiques des autres cartes n'ont pas encore tous l'ambition de ce laboratoire.

## 2. Topologie de référence

Le réseau permanent conserve des voies de retour ; la fermeture météorologique d'une connexion optionnelle ne doit jamais séquestrer le joueur. Les 38 arêtes permanentes connectent les 34 secteurs, même lorsque toutes les traversées exclusives sont fermées. Vérification du graphe à faire à chaque modification avec `python scripts/validate-noooluth-design.py`.

Le réseau géographique permanent n'est pas une autorisation narrative de promenade immédiate : l'arrivée a pour objectif **Trouver un abri**, puis le scénario conduira vers la cité. Le chemin direct G1 → G4 → T2 → H ne comporte que trois raccords dans le schéma. Les étapes du récit et les obstacles naturels, s'il y en a, sont à concevoir avec Thomas. Ne pas ajouter de verrou arbitraire pour allonger cet itinéraire et ne pas imposer des Arts au joueur comme unique moyen de regagner un refuge. Les voies de retour sûres doivent rester disponibles au stade narratif considéré.

| Climat | Passage 1 | Passage 2 | Résultat joueur attendu |
| --- | --- | --- | --- |
| Accalmie | G4 ↔ B · Le gué des herbivores | T7 ↔ F4 · La coulée des grands cous | Observer les migrations et utiliser les voies ouvertes par la faune. |
| Gel | B ↔ E1 · Le miroir incliné | D2 ↔ T3 · La chaussée blanche | Franchir l'eau durcie, contourner les résurgences liquides. |
| Sécheresse | L ↔ T3 · L’escalier des coquilles | E1 ↔ A1 · La faille respirante | Descendre dans le relief ancien, traverser les conduits exposés et découvrir les fossiles. |
| Orage / crue | V ↔ E3 · Les bois pris au piège | B ↔ D1 · Le balcon des nids | Se déplacer au-dessus du niveau d'eau, suivre les racines/refuges de la faune. |
| Obscurité | I3 ↔ V · La piste humide | V ↔ T9 · La galerie des ailes | Suivre les signes biologiques nocturnes, ouvrir des frondes et atteindre des galeries. |
| Transition | L ↔ T4 · La première marche | I3 ↔ E3 · Le fil des vasques | Explorer les dépôts, le reflux et les nouvelles vasques sans chronomètre punitif. |

Chaque passage possède une fiche détaillée dans [les données de référence](noooluth-design/traversees.json). Une arête du graphe ne saurait être réalisée en téléportation invisible. Pour les liaisons non adjacentes, concevoir un relief continu avec raccords peints, appuis, hauteurs et découpes ; si une plaque technique intermédiaire devient nécessaire, conserver le lieu narratif et clarifier la différence entre secteurs techniques et géographiques. Le nombre de raccords n'est pas une mesure de temps, de longueur ou d'agrément d'une marche.

### Boucles d'exploration

1. Observer les indices (animaux, eau, frondes, ombres, relief) → anticiper un état ou un déplacement → choisir une destination et une route → parcourir la géographie transformée → découvrir un lieu, obtenir une information ou une récompense → enrichir la carte et les connaissances → décider de revenir lors d'un autre état.
2. À terme, l'observatoire et les cartographes de la capitale donnent les prévisions locales ; les abris et campements permettent de préparer l'exploration sur plusieurs jours. Programmer un repos doit être une décision utile, non une attente forcée devant une porte. Les états reviendront et les observations manquées resteront accessibles à leur retour.
3. Les trois expéditions de l'atlas (mer au-dessus des arbres, ville vue d'en haut, convoi des salamandres) illustrent ce fonctionnement. Les récompenses proposées restent des pistes tant que la progression régionale n'est pas définie.

## 3. Précontrats et architecture de généralisation

Les noms ci-dessous décrivent des responsabilités et non des noms de classes imposés. Le lot complet local du 26 décembre raccorde les variantes, les douze traversées, le maintien local des appuis et la sauvegarde, l’horloge, les abris et les 15 espèces ; voir l’état des tests dans noooluth.md et noooluth-ecologie.md. Les événements rares et le colosse restent à concevoir. Le bassin prouve une intégration locale d'une carte dans le moteur natif ; ne pas dupliquer un simulateur par carte. Les contrats d'interface concrets, versionnage, schémas de fichiers et couverture seront définis avant l'implémentation transversale.

| Contrat | Autorité / invariant |
| --- | --- |
| État astronomique | Une source de vérité pour le temps, trois astres, observations scientifiques et prévisions à sept jours. Produire des demandes climatiques, pas des collisions. Calibrage de la prédiction, durée et ordre restent à définir. Aucun contrôle magique local des astres. |
| État climatique local | Distinguer état régional demandé et état local appliqué. Un secteur peut être en cours de transition ; les autres secteurs ne sont pas gelés par l'appui occupé. La transition est progressive, lisible et ne retire jamais l'appui d'un personnage avant qu'il ait rejoint un appui compatible. Les demandes successives et le repli en cours ont des règles explicites et sont persistés. |
| Secteur peint | Identifiant stable, repère monde, peinture commune, variantes d'appui/hauteur/eau, raccords, découpes, props indépendants, lumières, faune, flore, points interactifs et observations. Les variantes visuelles ne définissent pas implicitement les collisions. Le manifeste ne remplace pas les appuis par les pixels des peintures. |
| Passage | Identifiant stable, extrémités, sens, hauteur d'entrée/sortie, condition climatique/locale/biologique, appuis concernés, animation d'ouverture/fermeture, parcours de retour sûr, marqueur cartographique. Définir états fermé → ouverture → ouvert → fermeture différée quand occupé ; le pied ne traverse que le support effectivement activé. |
| Habitat | Une population et ses comportements sont déclarés dans des données réutilisables (espèce, groupe, biotope, état, trajet de migration, zones de repos, distance de réaction, rôle de gameplay, paramètres visuels). Décorrelation de la simulation et du rendu : les éléments distants n'instancient pas chacun une physique ou un sprite. |
| Colosse | Entité persistante à grande échelle, localisation/phase communes aux cartes, observations, conséquences environnementales et règles de sécurité. Ni une vidéo ni un PNJ différent généré dans chaque secteur. Le contrat doit permettre à ses déplacements d'affecter des choix d'exploration et la faune. Les raisons, fréquence, capacités, interactions et identité restent à définir. |
| Cartographie | Même géométrie et mêmes états de passage que l'exploration. Déjà découvert reste connu ; état courant et incertitude sont distincts de la connaissance, les voies inconnues ne sont pas révélées à l'avance. Carte et mini-carte n'ont pas leur propre règle d'accès. |
| Sauvegarde | Position réelle, hauteur, climat régional et local, transition différée, passage, connaissance, état narratif, état nécessaire de la faune/du colosse, le tout versionné. Reprise sans déplacement arbitraire, sans perte de découverte et sans répéter la cinématique. Ne sauvegarder que les faits utiles, pas chaque particule ou image d'animation. |

### Cas à éprouver

- Passage d'une phase à l'autre alors que le joueur est dans le fond du lit, sur un nénuphar, sur la glace ou une branche flottée : les autres zones peuvent évoluer, l'appui occupé reste sécurisé jusqu'au repli. Sauvegarder dans l'état intermédiaire et reprendre au même pied. Ce comportement régional/local est **nouveau** par rapport au bassin actuel, qui diffère encore globalement l'application et renonce à la demande non appliquée lors d'une reprise.
- Clic ou clavier de chaque côté d'un passage dynamique, y compris si le joueur se trouve à cheval sur deux plaques : ouverture, animation, obstacle et carte synchronisés ; toujours une route de sortie praticable et testée dans les deux sens.
- Perte d'une fenêtre d'accès entre deux expéditions : retour possible, connaissance conservée, occasion renouvelée au prochain état, pas d'impasse ni de récompense perdue définitivement par surprise.
- Simulation à faible cadence, mouvement réduit, assets chargés uniquement autour du cadrage, vérification graphique de chaque couture et profondeur à l'échelle normale. Mesure des performances sur le PC de test, pas seulement temps des smoke tests.

## 4. Écologie vivante et troupeaux sauriens

[Catalogue de faune et habitats de No’Ooluth](noooluth-ecologie.md) : les 15 espèces d’Astra, Noctaires renommés, effets et événements naturels, premier raccord natif nocturne. Les mécaniques du colosse restent expressément réservées à Thomas.

L'objectif n'est pas de peupler arbitrairement chaque plaque de sprites. Un animal doit appartenir à un biotope et ses comportements donner du sens au lieu. Les espèces, noms et anatomies seront créés progressivement, avec liberté de fiction : créatures inspirées de dinosaures/sauriens, grandes ou petites, terrestres, aquatiques, arboricoles ou volantes. Aucun catalogue réel de dinosaures n'est imposé.

**Pistes de conception** (non définitives) :

| Groupe | Comportement possible | Conséquence ludique / observation |
| --- | --- | --- |
| Herbivores à long cou en troupeaux | Migrent vers l'eau en accalmie, couchent certaines fougères, se dispersent lors des crues. | Deux gués visibles uniquement quand le biotope est favorable ; traces et feuilles couchées indiquent une route. |
| Sauriens cuirassés | Cherchent l'ombre, les rochers chauds ou les terrasses selon les astres. | Indiquent abris et surfaces thermiquement stables ; observer sans devoir combattre. |
| Amphibiens et petites salamandres bioluminescentes | Se regroupent dans les vasques nocturnes, fuient légèrement le porteur, remontent vers les rives lors d'une variation de débit. | Guident vers frondes, pouponnières et passages humides. Leur IA ne doit pas créer un prérequis arbitraire d'ouverture. |
| Créatures arboricoles / essaims volants | Colonies suspendues, migrations visibles à distance, repos sous la canopée. | Signaux annonçant un changement, indices vers des accès hauts ou bas, vie de la forêt pendant les marches. |
| Prédateurs ou faune territoriale | Changent de territoire avec la météo et la disponibilité des proies. | Potentiels risques ou rencontres à concevoir plus tard : aucun nouvel ennemi ou système de combat décidé ici. |

Faire vivre les troupeaux signifie synchroniser les déplacements entre plaques réelles, conserver leur trajectoire logique lorsque la caméra les quitte, éviter qu'ils disparaissent au bord d'une zone ou bloquent durablement un passage. Les grands groupes peuvent être simulés à échelle régionale puis représentés par un nombre raisonnable d'agents visibles près du héros. Les rencontres animalières passives et l'écologie sont distinctes des rencontres de combat.

## 5. Le colosse comme élément de gameplay

Thomas confirme que la créature millénaire, immense (près d'un kilomètre), doit avoir une véritable incidence sur l'exploration. L'Œil a déjà enlevé Hizumi ; le colosse a déjà été observé au loin au début de l'Acte II. La proposition « La colline qui change de place » doit donc devenir la découverte facultative de **ses mouvements et de leur portée**, non une nouvelle première révélation du colosse. Ne pas décider de son identité, de son intention, d'une affiliation, ni d'un éventuel combat.

**Pistes à arbitrer pendant la conception du gameplay** :

- Lorsque sa masse se déplace, les animaux se regroupent, les vibrations et l'eau renseignent le joueur avant une transformation. Une progression de la silhouette, des oiseaux en fuite et des empreintes donnent des indices cohérents d'un secteur à l'autre.
- Ses mouvements peuvent modifier temporairement des niveaux d'eau, libérer ou obstruer des accès naturels, dévoiler des traces et modifier le comportement d'un troupeau. Ces conséquences doivent être des faits d'un modèle de passage et de territoire, pas une mise en scène purement décorative.
- Les effets sont observables depuis des abris/belvédères, et aucune obstruction temporaire ne doit enfermer définitivement le groupe. L'échelle du colosse est un enjeu de lumière, de perspective et de géographie, pas un simple sprite de combattant agrandi.
- Le joueur pourrait apprendre à anticiper ses déplacements par des empreintes, des vibrations ou les habitudes de la faune. Son rôle exact, ses trajectoires et les éventuels liens avec le climat restent des choix narratifs et mécaniques à valider.

## 6. Ordre de construction

1. Figer les contrats climat régional/local, passage, géométrie, habitat, carte, sauvegarde et colosse. Utiliser le bassin réintégré comme scénario de référence ; ne pas conserver un second moteur autonome.
2. Boucle occidentale : Canopée → Bassin → Marais → Lit des ammonites → Crêtes → Massif → Capitale. Construire de vraies transitions, reliefs et observations ; mettre en jeu circulation des troupeaux, gel, lit asséché et reflux. Chaque carte doit avoir une fiche de production (peinture(s), 16 couches, ancrages, géométrie et états, météo, raccords, parcours, écologie, tests).
3. Éprouver les trajets bidirectionnels et les passages exclusifs, les sauvegardes pendant les transitions climatiques locales, les refuges et la connaissance. Construire la capitale et son savoir scientifique avec Thomas ; pas de calendrier arbitraire avant validation.
4. Boucle orientale : bosquet, mer de racines, voûte vivante, cheminements verticaux et écosystèmes nocturnes. Vérifier la lisibilité du niveau du pied, des rampes et du tablier avant d'ajouter davantage de couches.
5. Faire la mise en scène à grande échelle du colosse et ses conséquences ludiques, sur une géographie déjà éprouvée. Le contrat colosse est anticipé dès l'étape 1, même si sa portée finale est validée plus tard.

Ce plan est l'objectif de la prochaine phase. Une carte n'est déclarée livrée qu'après réalisation artistique, intégration des collisions et de la cartographie, captures en jeu et contrôles natifs. La conformité du graphe seul ne prouve aucune traversée physique.
