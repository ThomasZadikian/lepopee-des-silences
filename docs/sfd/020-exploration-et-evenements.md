# SFD-020 · Exploration Infinite Way et Hall

> La boucle du Hall est ouverte avec le lanceur local. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md) pour le périmètre et les autres configurations.

**Périmètre :** graphe et interactions de la traversée normale. Le Hall est la référence visuelle ; les autres salles n’ont pas nécessairement sa topologie ni sa richesse de décor.

## Choisir un chemin

- Le Game Engine génère et conserve le graphe orienté de la salle : nœuds, parents, événement, profil de récompense et destinations. Le client rend ces liens ; il ne rend pas un nœud disponible sur le seul survol.
- La longueur dépend de la pièce. La porte, le marchand hors parcours et le ramassage ne comptent pas comme étapes. Le Hall ouvre **quatre départs** ; chacun a une bifurcation à deux choix, soit **huit itinéraires de huit étapes** qui mènent tous à la porte principale. La bifurcation est placée de la deuxième à la quatrième étape. Un repos remplace l’un de ses combats, avec une alternative de combat depuis le même parent ; le Majordome reste sur une rangée sans Repos.
- Le Hall montre quatre portes : le Palier au centre, le Sous-sol à gauche, la Salle des émotions à droite (porte à deux battants) et la Salle de la tortue à droite de l’escalier. La génération raccorde une à trois portes secondaires, chacune à sa propre étape intermédiaire, après quatre à sept étapes jouées. Le joueur peut bifurquer vers cette sortie ou continuer le parcours normal vers le Palier, dont le seuil reste après huit étapes. Les portes hors du graphe restent décoratives ; une porte reliée n’est accessible qu’en suivant son chemin. Les destinations secondaires ne sont pas publiées : ces seuils ouvrent une nouvelle instance du Hall, sans passage par le Palier et sans duel. Les cartes déjà enregistrées conservent leurs connexions jusqu’à la prochaine génération.
- Le Palier propose **trois voies de cinq étapes** sans accès transversal. La porte de gauche mène aux Couloirs et celle de droite à la Méditation. Selon la graine, l’unique repos est au début de la voie de gauche ou à la troisième étape de la voie de droite ; l’autre emplacement est un combat. Au centre, la dernière rencontre est devant le Tome et le joueur peut ensuite choisir entre les destinations publiées et admissibles. Le Tome devient un combat de boss seulement quand son profil est publié ; d’ici là, la cinquième étape centrale est un combat ordinaire. Une voie latérale sans destination admissible ouvre uniquement le retour temporaire vers le Hall. Si aucune des deux destinations n’est admissible, les trois voies donnent accès à ce retour. Les autres pièces de campagne ne génèrent jamais plus d’un nœud Repos : après le premier, un tirage Repos devient un combat. Les scénarios fixes de l’Île des développeurs restent hors de cette règle.
- Le Comptoir est une **carriole cliquable à gauche de l’Entrée**, à côté du parcours et sans lien avec ses nœuds. On peut l’ignorer ou ouvrir, discuter et refermer sans avancer. Elle n’est plus accessible dès le premier choix et il n’y a pas de marchand à la sortie. Son [stock propre au Hall](040-progression-et-equipement.md#marchand-du-hall) n’utilise pas la table historique. L’aperçu conserve l’identité de l’adversaire le plus rare de la composition réelle et la rencontre du Majordome garde sa composition fixe. Le Comptoir ne réactive pas les événements Objet, Souvenir, Présence ou Malédiction. Pour une traversée déjà entamée, le changement de carte s’applique à la prochaine pièce générée.
- Le graphe du Hall est matérialisé par des **Médaillons vivants** disposés sur son sol. Chaque combat accessible montre l’adversaire le plus rare annoncé par le moteur ; sans aperçu, seul le sceau neutre apparaît. Le survol ou le focus nomme la rencontre sous la scène, éclaire l’approche et montre les suites directes par des sceaux, sans les déverrouiller. En WebGL, figurines et tracés sont des éléments de la pièce et le décor les masque normalement. Le rendu SVG conserve les mêmes positions et les mêmes choix. Le feu de camp d’un nœud Repos reste visible même quand le nœud n’est pas encore accessible ; seuls les choix accessibles sont cliquables. La flamme et son halo s’animent quand les animations sont activées. L’Île des développeurs garde sa présentation propre.
- Dans le Hall et le Palier, cliquer sur une porte met en évidence les chemins qui peuvent encore y mener depuis la position actuelle, sans valider d’étape. Une porte non raccordée ou devenue inaccessible affiche **Aucun trajet disponible**. Quand la porte est à portée, un bouton distinct permet de la franchir ou de lancer le duel du seuil. La carte ne calcule aucun droit supplémentaire : elle repart des prochains nœuds autorisés par le moteur.
- Survol, focus et animation conservent les embranchements existants : seules les suites du nœud courant sont accessibles. L’animation de déplacement ne change ni la validation du nœud ni l’état de combat. Dans le Hall WebGL, le décor est recalculé à la définition de la profondeur atteinte, avec un budget de pixels borné ; la caméra et les zones cliquables conservent le même point de fuite. Pas de recalcul haute définition à chaque image du mouvement. Un lissage de contours (FXAA) s’applique à l’image mise en cache du décor, avant les flammes animées et l’agrandissement à l’écran. Il n’est recalculé que lorsque le décor est redessiné et ne filtre pas l’interface.
- À la **porte principale**, lors de la première tentative de franchir ce seuil en traversée normale, **Him’Lit affaibli** défend seul le passage, même après un détour par une porte secondaire. Le premier clic ouvre la rencontre, sans changer de salle ni permettre de fuir. Le duel se termine par une **défaite scénarisée**, sans Game Over ni butin. Le duel laisse les quatre héros à **1 PV**. Après la scène de conclusion, la porte s’ouvre ; au premier passage vers le Palier, le groupe récupère tous ses PV, sans gain de mana. Une reprise ou un Hall exploré après le duel ne duplique pas le combat. Voir [la séquence et les règles de reprise](125-himlit-au-seuil.md).
- La porte confirme l’arrivée dans **une nouvelle instance** de la destination. La porte principale du Hall conduit au Palier s’il est publié et compatible avec la profondeur, même lorsque le groupe revient dans le Hall. Une ancienne porte principale enregistrée vers le Hall est corrigée au franchissement, sans modifier la carte existante. Les portes secondaires conservent leur destination de repli. Le compte de salles franchies avance d’une unité ; chaque nouveau combat normal reçoit **+2 % aux caractéristiques ennemies par salle franchie**, sans cumul par nœud ni nouvel ajout à la reprise.
- Le cadre **Modificateurs** affiche le bonus de pièce appliqué aux caractéristiques ennemies après talents et rareté, fournie par le moteur : +0 % à la première pièce, +2 % à la deuxième, +4 % à la troisième et +18 % à la dixième (neuf sorties confirmées). Ce facteur de pièce multiplie le bloc déjà bonifié par les talents et la rareté ; ces deux derniers restent additifs entre eux. L’atelier n’ajoute pas de bonus de salle.
- Les événements de nœud s’ouvrent au-dessus du plateau assombri ; le plateau reste visible mais les choix du prochain chemin ne doivent pas se superposer à une résolution active. Un combat bascule à l’écran de combat, une sortie change de salle.

Une sortie confirmée qui crée une nouvelle instance de salle (même un retour dans un nouveau Hall) joue la vidéo universelle en anime 2D (4,6 s, 60 images/s) avant l’annonce de loi et météo. Les choix dans la même salle, une sortie refusée et la reprise d’une sauvegarde ne jouent pas cette vidéo. Échap ou **Passer la transition** révèle la nouvelle salle sans annuler le passage. Un échange de test `PLACEHOLDER` suspend la vidéo à un repère de lecture et la dernière réplique la relance au même instant. Cette réplique de transition est omise après la conclusion de Him’Lit pour ne pas ajouter de dialogue aux deux échanges de sa scène. Si la vidéo est indisponible, le texte est accessible sur fond fixe ; Échap passe aussi l’échange. Sans animations ou en mode mouvements réduits, la traversée continue directement.

**Direction future, non implémentée :** à la génération d’une pièce, les emplacements des nœuds et la répartition des événements qui leur sont liés pourront varier, sauf exceptions propres à la pièce. Le Hall fait déjà varier la rangée de la bifurcation et l’emplacement du repos, sans changer le nombre ni la longueur des itinéraires.

La **Halte du seuil** est un feu de camp cliquable à droite de la porte, visible dès que celle-ci est accessible. Comme la carriole, c’est une interaction hors graphe, qui ne compte pas dans la limite d’un feu généré : ni déplacement, ni validation d’un nœud, ni changement de pièce. Elle utilise la même récupération, le même fondu et les mêmes scènettes que le Repos. Le moteur enregistre le soin une fois par Hall ; fermer ou passer le film laisse la porte utilisable. On peut ignorer ce feu. Les cartes enregistrées avec un Repos sur la dernière rangée gardent leur ancien comportement jusqu’au prochain Hall.

### Le plateau fêlé

Dans le premier Hall d’une nouvelle traversée normale, un emplacement de l’étape 2 ou 3 accueille une rencontre sans combat. L’événement occupe un nœud existant et ne crée ni lien ni salle. À un nœud direct de la servante et tant que son médaillon est accessible, l’assiette tombe, puis la servante s’agenouille et dissimule l’enveloppe, en boucle. Les animations désactivées gardent la figurine immobile. À l’engagement, un panneau sur la droite présente son portrait et les choix. Un rechargement reprend la scène ou son résultat sans réappliquer une conséquence.

| Choix | Traversée en cours | Compte |
|---|---|---|
| Aider discrètement | +2 % de dégâts infligés par le groupe, sans cumul, hors duel écrit de Him’Lit | 50 éclats réservés et souvenir de l’aide |
| La regarder sans rien dire | Indice révélé : −50 % sur les dégâts infligés à l’équipe par le **Majordome** lors d’un seul affrontement contre lui. Ni ses escortes ni les combats ordinaires ne déclenchent ce bonus | 25 éclats réservés, aucune trace relationnelle |
| Prévenir le Majordome | Il s’approche dans le diorama, échange provisoire, puis la servante se dissipe. Un Porteur de Plateau passe sa première action lors du prochain affrontement contre le Majordome | Souvenir du signalement, pas d’éclats |
| Ignorer la rencontre | Aucune conséquence | Aucune |

Les 50 ou 25 Éclats du Palais sont crédités **une fois**, lors du premier passage effectif du Hall vers le Palier, pas à l’ouverture de la rencontre, à une sortie latérale, au rechargement ni à l’abandon. Les bénéfices non consommés visant le Majordome expirent en fin de traversée. Aide et signalement restent des faits durables distincts ; les anciens choix d’aide ou de signalement identifiables rejoignent le compte lors d’une nouvelle traversée normale, sans crédit rétroactif, et sont présentés sans fausse date de choix.

**Journal → Relations** donne accès aux visages et faits connus, y compris sans le Carnet de bord. Le résumé d’attitude dépend des faits, mais n’efface aucune ancienne décision et ne sert pas de jauge de réputation.

### Trésors facultatifs du Palais

**Hall spatial (mode développement)** : le moteur expose entre deux et cinq caches facultatives au sol sur des emplacements praticables du Hall. Le tirage dépend de la traversée et de l’instance de salle ; recharger ne déplace ni ne renouvelle les caches. Il n’est pas nécessaire de gagner un combat : le groupe doit avoir terminé son déplacement, se trouver à 0,75 unité ou moins et disposer d’une ligne de vue. Une cache ramassée est retirée des interactions et envoie un seul crédit de 15 Éclats au service Player, sans objet en Besace et sans modifier le graphe. Le ramassage confirmé par le moteur ne garantit pas que le solde de compte a déjà été mis à jour. Ce lot n’étend pas les caches spatiales aux autres salles.

**Parcours à nœuds** :

Chaque nouvelle pièce du Palais en traversée normale tire **de deux à cinq trésors**, visibles dès l’entrée sous forme d’éclats dorés. Dans le Hall, ils se placent toujours à côté de combats distincts des deuxième à quatrième rangées. Ailleurs, ils privilégient les combats ordinaires, puis les autres événements si nécessaire, sans ajouter ni remplacer de nœud. Les portes et les gardiens n’accueillent pas de trésor. Le placement est enregistré à la génération ; la reprise conserve le tirage et ne rajoute rien aux pièces déjà créées. Certains trésors se trouvent sur des branches incompatibles : un parcours ne donne pas accès à tous les trésors tirés.

Le bouton **Ramasser le trésor** apparaît une fois l’événement associé terminé et son bilan fermé, tant que l’équipe reste sur ce nœud. Si l’étape est un combat, seule une victoire donne accès au trésor. Fuir ou emprunter un autre chemin ne permet pas de le récupérer. Chaque ramassage crédite **15 Éclats du Palais** au compte, une seule fois par trésor, sans prendre de place en Besace et sans modifier le butin de combat. Il ne fait pas avancer le groupe et ne rouvre pas le combat.

Le clic lance un fondu au noir. Après confirmation du ramassage, **L’Éclat de Mina** montre les quatre protagonistes autour du trésor : Mina se baisse, le récupère et le présente au groupe (7,5 s, 60 images/s). La carte réapparaît en fondu et indique le montant gagné. Si l’un des quatre est absent ou K.O., le jeu affiche le montant sans jouer la scène. Échap, **Passer la scène**, un média indisponible ou les animations désactivées ne retirent pas la récompense. Le film ne se rejoue pas à la reprise de la traversée.

## Ce que les événements exécutent

| Événement | Résolution dans le jeu |
| --- | --- |
| Présence | Résolution du PNJ par le contenu associé ; ouverture du dialogue et, le cas échéant, choix puis résultat. Ce type de nœud n’est pas généré dans le Hall actuel. Le Majordome rencontré en combat est une définition distincte. |
| Objet | Génère une offre à résoudre ; la sélection et la contrainte de place sont traitées par le moteur, pas par l’icône du nœud. |
| Marchand (Île d’essai, ancien graphe) | Ouvre le Comptoir au-dessus du graphe. En campagne, le Comptoir des nouvelles pièces est une interaction d’entrée hors graphe. |
| Souvenir | Affiche l’écho narratif résolu ; ne pas le confondre avec une quête scénarisée qui en ouvrirait une autre. |
| Repos | Rend **25 % des PV et du mana maximum** à chaque membre encore debout, sans dépasser ses maxima ni ranimer les K.O. Aucun combat, butin ou achat. Dans le Hall normal, la récupération est enregistrée avant la cinématique plein écran. Dès le clic, un fondu couvre la carte ; quand la première image est prête, la scène apparaît progressivement depuis le noir. À chaque Repos, un tirage équiprobable choisit l’un des neuf échanges : le groupe, un des quatre duos ou un des quatre solos contemplatifs. Le film commun **Au coin du feu** (13 s hors lecture, 1080p60) montre toujours les quatre protagonistes ; le client recadre le même plan selon les intervenants. À 3,70 s, le film se fige et les illustrations plein pied d’origine s’affichent. Le personnage qui parle est éclairé, l’autre reste en retrait dans les duos. Les portraits et le texte ne sont pas gravés dans la vidéo. Après le dialogue, le film reprend au même instant, élargit le cadre puis se rapproche des braises avant le fondu. À la fin naturelle du film, la carte se révèle progressivement depuis ce noir, le nœud validé. Chaque échange reste provisoire (`PLACEHOLDER`), sous forme de pensées intérieures dans les solos. Un média indisponible laisse lire l’échange sur fond fixe. Échap et **Passer la scène** passent le film et le dialogue ; le réglage sans animations et le mouvement réduit conservent le retour direct. Une reprise n’applique pas le soin une seconde fois et ne rejoue pas le film. Les événements à choix conservent leur interface. |
| Malédiction / Loi | Choix réel pour les événements prévus par leur résolveur ; distinguer la loi du Palais active ou révélée à l’entrée du Hall d’un embranchement toujours présent dans la topologie. |
| Combat, boss | Ouvre le combat serveur. Les rencontres ordinaires sont formées à partir des profils compatibles dans la salle (voir [SFD-030](030-combat.md)). |
| Sortie | Confirme la transition vers la salle de destination. Dans le premier Hall, elle lance d’abord [la rencontre de Him’Lit](125-himlit-au-seuil.md) et attend la conclusion du duel avant de franchir la porte. |

## Le Hall comme espace partagé

Le décor de référence est généré par code : architecture en perspective, piliers, tapis, table à thé, escaliers, portes, flammes et halos. Les sorties doivent correspondre visuellement aux seuils des portes ; les particules et les animations de nœuds ne portent aucune règle de jeu. Exploration et combat dans le Hall reprennent le même décor logique et son état d’appliques **par instance de salle**, avec cadrage/accentuation propres à chaque mode. Allumer ou éteindre les appliques dans un mode doit se retrouver dans l’autre ; ce contrôle n’est ni une action de combat ni un modificateur de rendement. Cette mutualisation ne démontre ni une scène Three.js unique gardée en mémoire, ni un gain de ressources mesuré.

## Île des développeurs

La terrasse de l’Île est hors canon. Depuis le Hall d’une traversée normale, le bouton **Île des développeurs**, à côté de **DevTools**, apparaît seulement en exploration libre lorsque le client et le serveur de développement autorisent l’atelier et que le compte a le rôle Developer ou Administrator. Il ne consomme aucun nœud et ne fait avancer ni la salle ni la traversée.

- L’atelier demande uniquement de configurer les adversaires. Au lancement, le moteur copie l’équipe courante : membres, registres, équipement porté, statistiques, talents, PV et mana, y compris les K.O. Les presets de héros ne s’appliquent pas à cette copie. L’atelier n’importe ni la Besace ni les lois et le climat du Hall.
- L’essai utilise un identifiant distinct et ne rend ni récompense ni progression au compte ou à la traversée. **Retour au Hall** pendant l’essai ou à sa fin revient à la même traversée. Un nouvel essai relit l’équipe courante. L’accès serveur vérifie le rôle, la propriété et le point sûr.

**Ancienne sandbox autonome.** Le parcours historique de test garde son mode distinct et n’est plus l’écran de départ. La terrasse est distincte du Hall. Elle conserve le même langage de perspective, de progression et de chemins, mais se reconnaît à ses arches de pierre claire au-dessus de la mer. Le décor est procédural et repris comme arène lors du combat de profil.

- Nouveau parcours : cinq paliers jouables (6, 5, 3, 4 et 4 possibilités), puis une porte de retour vers la terrasse. Le premier palier propose Combat, Présence, Objet, Repos, Marchand et Souvenir. Les paliers suivants peuvent contenir des combats ordinaires. Le configurateur d’essai donne la rareté et le niveau de chaque ennemi.
- Le Catalog lie les mannequins et la Gardienne du Phare à cette salle. Choisir la Présence permet de suivre le dialogue et de revenir sur le parcours. Le combat, les objets et le marchand passent par les résolveurs existants.
- La traversée d’essai est distincte de la traversée du Palais. Un graphe déjà enregistré ne change pas quand le Catalog ou la topologie est mis à jour. Pour voir le nouveau circuit depuis une ancienne sandbox, utiliser **Réinitialiser** sur l’Île après confirmation. Ce bouton ne réinitialise pas la traversée normale. Sauvegarder et quitter la terrasse ramène à l’Île ; le bouton **Reprendre** du Seuil reste dédié à la traversée normale.

## Vérification fonctionnelle

1. Dans une campagne locale, compter quatre départs de type Combat. Ouvrir puis fermer la carriole : les mêmes quatre nœuds restent disponibles. Emprunter un chemin et vérifier que le Comptoir disparaît jusqu’à l’entrée suivante.
2. Sur un chemin relié au Repos, vérifier le choix entre Repos et combat, la récupération du groupe hors K.O., puis la sortie, avec et sans rechargement.
3. Vérifier la lisibilité et la persistance des appliques dans la même instance, puis sa remise à l’état initial au passage de la porte.
4. Dans un Palier neuf, essayer chacune des trois voies. Confirmer cinq étapes avant la sortie, l’absence de bifurcation transversale et les portes proposées selon le Catalogue. Vérifier la reprise après une étape et le retour temporaire au Hall si aucune destination n’est disponible.
5. Dans l’Île, lancer les deux adversaires de la [SFD-100](100-adversaires-atelier-du-hall.md), contrôler les branches, le rang annoncé par le Sceau et l’action Attaque même sans sort choisi.

## Sources de vérité

- [Graphe du Hall et des salles](../../services/game-engine/src/Leds.GameEngine.Infrastructure/Generation/InfiniteWay/InfiniteWayRoomGraph.cs), [résolution de nœud](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ResolveCurrentEvent/ResolveCurrentEventCommandHandler.cs), [résolveur Repos](../../services/game-engine/src/Leds.GameEngine.Application/Events/Resolvers/RestNodeEventResolver.cs).
- [Intérieur du Hall](../../apps/game-client/src/features/infinite-way/hallInterior.ts), [perspective](../../apps/game-client/src/features/infinite-way/hallPerspective.ts), [chemins et entrée du nœud](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.vue), [appliques côté serveur](../../services/game-engine/src/Leds.GameEngine.Application/Runs/HallSconces/SetHallSconcesCommand.cs), [adaptation au combat](../../apps/game-client/src/features/side-battle/sharedHallStage.ts).
- [Terrasse de l’Île partagée](../../apps/game-client/src/features/infinite-way/islandInterior.ts), [rendu de l’Île sans WebGL](../../apps/game-client/src/features/infinite-way/IslandScenerySvg.vue).
- [Tests du plateau](../../apps/game-client/src/features/infinite-way/hallBoard.test.ts), [tests des appliques](../../services/game-engine/tests/Leds.GameEngine.UnitTests/Runs/HallSconces/SetHallSconcesTests.cs).

## Lisibilité des embranchements

Un nœud ordinaire indique **Combat**, sans classe de danger. Ce classement
n’intervient plus dans la composition, la puissance des ennemis, leur IA,
les récompenses ni les monnaies de combat. Le survol conserve l’aperçu du
chemin et des suites immédiates ; la Lanterne du seuil et son ancien aperçu
de difficulté ne sont plus proposés.


## Lois ambiantes d’une traversée

- En traversée normale, le moteur tire une loi ambiante à chaque entrée de salle, y compris au premier Hall, dès qu’une définition compatible est disponible. Il évite de répéter la loi de la salle précédente lorsqu’une autre peut s’appliquer. Les lois propres à une salle nommée restent indépendantes du tirage ambiant. Le tirage n’est pas déclenché par un nœud, un combat ou un rechargement. L’Île des développeurs et l’atelier ne reçoivent pas de loi aléatoire.
- Les lois de campagne correspondent au répertoire précédemment publié, moins les onze lois retirées. Une loi ambiante occupe une salle, s’applique à ses combats et expire à la sortie, avec son effet et son affichage. Un même nom peut revenir lors d’un nouveau tirage. Les lois fixées par une définition de salle ne sont jamais tirées ailleurs et ne consomment pas le tirage garanti. **Visites terminées** est liée à l’Hôpital et **Falaise** à la Falaise ; aucune n’est forcée dans le Hall.
- La règle de la salle est conservée à la reprise. L’annonce et sa relecture sont décrites dans la [SFD Interface](050-interface.md). L’atelier et l’Île des développeurs ne reçoivent pas de loi ambiante.

| Périmètre | Lois publiées |
| --- | --- |
| Ordre et choix d’action | Sablier renversé, File Indienne, Tapis Propre, Éloge Funèbre, Poches Cousues, Miroir |
| Attaques et soins | Duel, Curée, Écriture, Treizième Coup, Première Impression, Destinée, Silence Dû, Troisième Tasse, Souvenir Doux |
| Garde, vitesse et parcours | Pieds Essuyés, Pas Léger, Hôte Généreux, Dévoration, Portes Ouvertes |
| Météo | Voile, Accords, Deuil Sec, Marée Haute, Répit |
| Salles nommées | Visites Terminées (Hôpital), Falaise (Falaise) |

### Météo de la salle

- Chaque nouvelle pièce de **traversée normale** reçoit une météo déterministe. Une recharge ou une reprise ne relance pas le tirage, et les combats de la salle utilisent le même état que l’exploration.
- Lorsqu’un effet remplace la météo ambiante, seul le climat effectif compte. Ordre de priorité : forçage DevTools, objet, loi climatique, tirage ambiant. Le climat de l’Île et de l’atelier n’est pas tiré automatiquement. Le forçage DevTools se fait hors combat et expire avec la salle.


| Météo | Tirage ambiant | Effet propre en combat |
| --- | ---: | --- |
| Accalmie | 30 % | Aucun modificateur de combat propre. |
| Grisaille | 12 % | Puissance de base des techniques ennemies −10 %. |
| Pluie | 12 % | Garde de départ des alliés +5. |
| Brume | 12 % | Focus de base −25 %, dans les deux camps. |
| Canicule | 8 % | Puissance de base des techniques ennemies +10 %. |
| Orage | 8 % | Dégâts des techniques magiques +15 %, dans les deux camps. |
| Grêle | 6 % | Effet visuel uniquement. |
| Pluie de cendres | 6 % | Dégâts de feu +25 %, soins produits −25 %, dans les deux camps. |
| Pluie violacée | 6 % | Nouveaux dégâts périodiques +25 %, dans les deux camps. |


Références : [publication Catalog](../../services/catalog/src/Leds.Catalog.Infrastructure/Persistence/CatalogCampaignLawsBootstrap.cs), [tirage en traversée](../../services/game-engine/src/Leds.GameEngine.Application/PalaceLaws/AmbientPalaceLawPromulgator.cs), [météo effective](../../services/game-engine/src/Leds.GameEngine.Domain/Rooms/RoomWeather.cs).

## Palais vivant V2 · branche de travail

### Déclenchement

StartRun initialise les nouvelles traversées normales du Hall ou du Palier. Une sauvegarde sans marqueur reste inchangée. Le fichier Catalog `services/catalog/src/Leds.Catalog.Domain/Gameplay/Palace.v2.json` est embarqué à la compilation du moteur. Pour une nouvelle version, conserver la table V2 pour les parties ouvertes. La sélection dérive de deux flux distincts de la graine. Ordinaire pèse 20, les huit autres états 10 chacun. L’intensité varie de 1 à 4.

Le moteur enregistre dans les fragments de la traversée le marqueur, les décisions et les identifiants de reprise. Aucun changement de nœud, d’inventaire, de combat ou de récompense. Les interactions ne sont disponibles qu’en exploration libre. Le Palier conclut les choix du Hall sur toutes les voies. Une anomalie textuelle peut se manifester à partir de la deuxième étape. La Fête nécessite Thomas pour recevoir le pli. La marche funèbre ajoute la nuance Contrarié au Hall.

### Contrat

Le champ facultatif RunDto.ambience contient version, theme, name, intensity, notice, activity, nuance, traces, offers, history et éventuellement nextStep et lastInteraction. Chaque offre peut exposer un hint contextuel sur son objectif. Envoyer POST /api/v2/runs/{runId}/palace/interactions avec roomId, expectedRevision, requestId (UUID), offerId et choiceId. Le serveur lit le propriétaire dans l’identité authentifiée. Instance, révision ou offre périmées entraînent un conflit. Une répétition exacte renvoie la projection courante sans réappliquer le choix. La lecture finale écrit un événement PalaceMemoryIntegrationEvent dans la boîte d’envoi. Player applique une seule fois la clé memory.{theme}.1. La prochaine traversée du même état peut rencontrer le témoin au Palier.

### Écho en exploration libre

Le Hall et le Palier spatiaux utilisent les mêmes récits, décisions et souvenirs que le parcours à nœuds. Les conditions « première étape » et « deuxième étape » correspondent ici à une puis deux **inspections distinctes** dans la salle courante. Il faut s’arrêter à portée du repère, avec une ligne de vue : marcher, combattre, ramasser une cache ou recharger ne comptent pas. Les inspections du Hall restent enregistrées mais ne comptent pas au Palier. Les choix narratifs se font dans L’Écho, à l’arrêt, sans obligation de parler à un personnage placé dans le décor. Aucun de ces choix ne bloque l’accès au Palier. Les habitants d’ambiance ne constituent pas une génération de PNJ interactifs.

Pour une traversée spatiale activée, utiliser `GET /api/v2/runs/{runId}/rooms/{roomId}/spatial/palace` et ses opérations `POST /discoveries` et `POST /choices`. La lecture ne modifie rien. Les deux écritures exigent `requestId`, `expectedRunRevision`, `expectedMovementRevision` et `expectedGeometryRevision` ; l’inspection ajoute `landmark` (`First` ou `Second`) et le choix ajoute `offerId` et `choiceId`. Un rejeu exact restitue la projection courante sans réappliquer l’action. La route ancienne reste réservée au parcours à nœuds.

### Intégration visuelle

Le [registre des 43 usages](../reference/palais-vivant-inventaire.csv) distingue les illustrations, les éléments partagés et les effets calculés. Le client dispose de 21 atlas de 16 cases et de quatre bandes de trois poses assises. Les 348 cases ne représentent pas 348 personnages distincts. Pour remplacer un dessin, conserver son cadrage, sa transparence et sa position dans la planche. Contrôler son ancrage au sol aux deux niveaux de zoom et pendant la rotation.

Le Hall et le Palier partagent neuf états. Ordinaire conserve le décor de base. Deuil, Fête, Mélancolique, Hostile, Assoupi, Curieux, Bienveillant et Oublié associent accessoires de salle, tentures et lumière. Le combat reprend les signes de l’état sur le décor existant. Le Majordome peut porter un brassard.

Les domestiques, serveuses, invités, invitées et messagers disposent de poses directionnelles et de gestes. Copiste et violoniste restent à leur poste. Le client recherche une bande latérale libre d’au moins trois unités. Si elle manque, il omet la ronde. Chaque duo avance cinq secondes, interagit cinq secondes, revient cinq secondes puis attend huit secondes. Le transfert d’objet est visuel et ne modifie aucun inventaire. Les habitants restent visibles pendant la ronde et la danse ; une atténuation locale peut les faire passer au second plan devant un repère ou à proximité du groupe. Les nœuds gardent la priorité et les accessoires fixes conservent leurs masques. La réduction de mouvement permet une lecture statique.

### Écho et mémoire

Les offres et traces viennent du moteur. Les neuf fils indiquent la prochaine action à partir des offres et choix confirmés. Le cadre des interactions affiche la suite au même endroit que les choix, même quand l’offre choisie disparaît, et indique la fin quand aucune étape ne suit. Un choix autonome ou une conclusion indique que l’on peut reprendre le parcours ; sa confirmation ne masque pas un récit encore ouvert. Une vision active prend la priorité sur le fil jusqu’au retour. Le guidage est recomposé après rechargement sans autre état à persister. Ces interactions racontent des scènes et peuvent laisser un souvenir de compte, sans gains d’inventaire ni passage obligatoire. Les échanges de repos tiennent compte de la situation avant les soins. La résolution du combat alimente les traces de victoire. Les visions s’ouvrent dans L’Écho et peuvent être passées. La reprise dépend de la projection serveur. Les notifications ont trois places avec priorité et délai de répétition. La discrétion et le volume restent locaux. Les motifs Web Audio sont synthétisés et démarrent à volume nul. Les actions textuelles restent disponibles sans WebGL.

### Récits et anomalies par état

Chaque état a son propre récit et sa propre anomalie, mais réutilise le même système d’offres, de visions et de souvenirs. Sauf les branches particulières du Deuil et de la Fête, le récit accepté dans le Hall se conclut en lisant le registre au Palier. Les anomalies sont facultatives et ne sont pas garanties à chaque traversée. Les conversations, le feu, la musique et le buffet sont des moments de récit ou d’ambiance, pas des objectifs de progression.

| État | Récit du Hall | Anomalie possible |
| --- | --- | --- |
| Ordinaire | Le service du matin | La pendule sans aiguilles |
| Deuil | Les fleurs blanches | Le cinquième convive |
| Fête | L’invitation | Le bal des absents |
| Mélancolique | La note perdue | Le reflet en retard |
| Hostile | La protestation | Le tribunal vide |
| Assoupi | La ronde | Le souffle des rideaux |
| Curieux | Le portrait | La marge attentive |
| Bienveillant | Le ruban prêté | La main invisible |
| Oublié | La cote absente | L’étagère manquante |

**Deuil** : les lys peuvent être déposés au Hall ou au Palier, avant de lire le registre au Palier. **Fête** : l’invitation peut être ouverte tout de suite ou rester scellée, avec une possibilité supplémentaire au feu sous conditions. Ces branches modifient la scène ou le rappel au registre, pas l’accès au Palier.

### Recette

Exécuter PalaceLifeTests côté moteur, puis npm test et npm run build dans apps/game-client. Lancer npm run test:e2e -- palace-life palace-scenes palace-visions avec Chromium. Comparer les deux salles pour chaque état, vérifier les interactions à mouvement réduit et contrôler la disparition des offres consommées. Les scénarios navigateur utilisent la route réelle du jeu avec réponses HTTP simulées. Compléter sur environnement intégré par un passage Hall → Palier, une reconnexion après interruption et une nouvelle traversée après consommation de la mémoire par Player. Mesurer les temps de trame sur machine cible. Les captures ne valident ni tous les graphes générés ni les performances. Les visions sont de courtes scènes illustrées dans le panneau.

### Recette locale du 19 décembre 2026

PostgreSQL 16.16 isolé, trois bases migrées par les API en mode développement. Catalogue de la boucle du Hall. Compte créé par Player avec adresse de test validée en base et authentification multifacteur. Traversée pilotée par les commandes HTTP du jeu. Chromium ouvre les sauvegardes réelles pour les mesures visuelles. Aucun remplacement de réponse HTTP.

Les deux premiers essais se terminent en défaite. Pour isoler le parcours narratif, le troisième utilise des instantanés de personnages renforcés en base dans cette seule traversée (attaques à 350, défenses, vitesse et initiative à 100). Aucune validation de l’équilibrage ne peut en être déduite. État Bienveillant, huit étapes, repos de sortie, duel de Him’Lit, passage au Palier, cinq étapes et retour temporaire au Hall, puis suspension et reprise. Le registre lu deux fois avec le même identifiant conserve la révision 66 et une seule ligne memory.bienveillant.1 dans player_permanent_unlocks.

Temps locaux aller-retour sur le parcours renforcé, lecture du corps comprise. Avant optimisation, les 13 entrées de nœud ont une médiane de 117 ms, les 13 résolutions de 116 ms et les 26 techniques de 130 ms. Ces petits échantillons ne constituent pas un objectif de production.

La projection réutilise le groupe déjà construit. Chaque pièce possède son propre échange de deux répliques. Un changement de mouvement seul ne recharge plus les planches. Après douze intervalles consécutifs de plus de 45 ms et de moins d’une seconde, la résolution interne WebGL descend par pas de 0,25 jusqu’à 0,65 au minimum sur écran standard. Après 180 intervalles rapides consécutifs, elle remonte par pas de 0,125. Les cibles HTML restent à leur taille initiale.

Sur le Palier, Chromium 1280 × 720, SwiftShader, panneau fermé, 60 intervalles requestAnimationFrame, la moyenne passe de 9,9 à 12,6 images/s. Le 95e centile du temps de trame passe de 150 à 133 ms. Cette mesure de cadence du navigateur ne certifie pas la présentation de chaque image par le GPU. Refaire le test sur carte graphique physique avant validation de la fluidité.

### Souvenirs des sept autres états · 19 décembre 2026

La recette utilise les API Player, Catalog et Game Engine et trois bases locales PostgreSQL 16.16. Le compte est distinct de celui du premier essai. Son courriel a été confirmé en base et le second facteur enrôlé par Player. Le moteur tire les états. Les tirages sans scénario restant sont abandonnés via l’API. Les statistiques des quatre personnages sont renforcées dans les instantanés de test comme lors du précédent contrôle. Aucun souvenir ni choix n’est injecté.

Pour chaque état, le premier passage résout huit étapes du Hall, le duel, cinq étapes du Palier et les deux sorties. Le deuxième va jusqu’à la reconnaissance du souvenir au Palier. Les identifiants ci-dessous sont les huit premiers caractères des identifiants de traversée de cette base éphémère. L’intensité est indiquée pour chaque passage.

| État | Boucle complète | Seconde traversée | Intensités | Clé Player |
| --- | --- | --- | --- | --- |
| Fête | 4031dba4 | 75564199 | 4 → 4 | memory.fete.1 |
| Deuil | 51f06f99 | 0260553d | 3 → 1 | memory.deuil.1 |
| Mélancolique | 1e05c725 | c2f3343d | 1 → 3 | memory.melancolique.1 |
| Curieux | a8353de3 | e694cb36 | 1 → 3 | memory.curieux.1 |
| Assoupi | 624f3b7d | 738f71e8 | 2 → 3 | memory.assoupi.1 |
| Oublié | bfd1a252 | 15c8e6d2 | 3 → 2 | memory.oublie.1 |
| Hostile | e5b94a8c | 59248942 | 2 → 4 | memory.hostile.1 |

Les sept contrôles de stockage ont donné les mêmes résultats avant et après redémarrage de PostgreSQL. Sept événements de mémoire ont été traités sans erreur ni nouvelle tentative. Chaque clé conserve le premier identifiant de traversée. Les sept secondes traversées ont confirmé le choix du témoin au Palier.

Contrôles à reproduire sur un compte vierge pour chaque état testé

1. Accepter le fil narratif. Pour le Deuil, déposer les lys. Pour la Fête, prendre le pli avec Thomas présent. Écouter les conversations et conclure toute vision ouverte.
2. Au Palier, soumettre deux fois la lecture du registre avec les mêmes identifiants et la même révision. La seconde réponse doit conserver la révision de la première. Suspendre et reprendre. Le registre consommé ne doit plus être proposé.
3. Vérifier les nœuds résolus dans run_nodes par profondeur de run_rooms, hors sorties. Contrôler que game_engine_outbox_messages contient un seul PalaceMemoryIntegrationEvent traité pour le compte et cet état. La ligne de player_permanent_unlocks doit référencer la traversée qui a produit cet événement.
4. Sur une nouvelle traversée du même état, vérifier la présence de palace.witness dans run_memory_fragments. Relire le registre puis choisir « Reconnaître la voix » au Palier. Vérifier palace.choice.witness.remember et l’absence de second événement ou de changement de source.
5. Arrêter les services, redémarrer PostgreSQL et répéter les contrôles de stockage. Comparer les lignes de chaque compte séparément.

Ce contrôle porte sur les commandes HTTP et la persistance. Il ne couvre ni le rendu dans le navigateur, ni les performances GPU, ni l’équilibrage.
