# Infinite Way · Exploration libre

Une traversée normale commence dans le Hall en exploration libre. Le moteur crée une salle spatiale sans graphe de déplacement. La reprise utilise la salle et la position enregistrées par le serveur. Le retour au Seuil conserve la partie. Le joueur peut abandonner explicitement pour recommencer.

Les anciennes sauvegardes à nœuds restent stockées, consultables par l’API et abandonnables. Le client explique pourquoi elles ne sont plus jouables. Aucune conversion automatique. Les routes publiques de déplacement par nœud sont retirées. Les identifiants historiques encore utilisés dans les données de combat et d’entraînement ne sont pas des destinations de marche.

Le drapeau VITE_HALL_SPATIAL_PREVIEW concerne le laboratoire isolé. Aucun réglage ne rétablit le déplacement par nœuds. Pour ajouter une pièce, déclarer sa géométrie versionnée, les cellules praticables, les arrivées, les obstacles, les interactions et les passages côté moteur. Relier la scène et Observer à la même session. Tester le retour, la reprise et les accès interdits avant d’ouvrir la pièce.

En production, le Hall et le Palier utilisent la [projection des tableaux peints des Veilles](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). Le suivi et la vue d’ensemble n’affectent ni le profil spatial ni les ordres. Les mentions d’orbite ci-dessous relèvent des essais historiques.

## Vérification fonctionnelle

Démarrer une partie normale, marcher puis revenir sur ses pas. Recharger et contrôler la position. Ouvrir puis fermer le carnet sans lancer de déplacement. Vérifier le refus d’une révision périmée, le verrouillage pendant un combat et la reprise au Palier après le passage du Hall. Vérifier qu’une ancienne URL de déplacement renvoie 404.

# Historique des lots expérimentaux

Les lots ci-dessous décrivent les prototypes successifs. Le contrat ci-dessus prévaut sur les anciens réglages et parcours.

## Lot 1 : essayer la marche, sans écrire dans une partie

Le prototype peut être ouvert dans le vrai client, sur la branche `feature/architecture-c-hall` issue de `develop` à `ec16ecc` :

```powershell
cd apps/game-client
$env:VITE_HALL_SPATIAL_PREVIEW = "1"
npm run dev
```

Ouvrir ensuite **/prototype/hall-libre** sur l'adresse affichée par Vite.
La configuration est désactivée par défaut. Sans elle, cette entrée ne s'ouvre
pas. Cela ne change pas le mode des vraies traversées. Aucun compte n'est nécessaire pour
le prototype. Le chargement du catalogue est toujours obligatoire pour le jeu.

Cliquer au sol ou choisir un repère. Glisser pour tourner, défiler pour zoomer.
Les flèches déplacent lorsque la scène a le focus ; Échap arrête la marche.
Les quatre héros réutilisent leurs charsets. Le meneur calcule un trajet sur
une grille de 0,375 unité et les suivants réutilisent ses virages. Les bases
des colonnes, des fauteuils et des seuils restent bloquantes, même cachées ou
tournées par la caméra. Le retour jusqu'au chariot est une démonstration de
déplacement, pas une ouverture de boutique ou un gain de la traversée.

Vérification : `npm test -- src/features/infinite-way/spatial`, `npm run typecheck`,
et `npm exec -- playwright test -c playwright.hall-spatial.config.ts`.
Les tests navigateur ouvrent le vrai rendu WebGL, pas une simulation DOM du
renderer. Ils couvrent l'aller-retour, le geste d'orbite et le mouvement réduit.
Ni les statistiques des héros ni les personnages du client ne sont modifiés.

## Socle serveur : même géométrie, sans nouveau mode de run actif

`hall.spatial.1.json` est le masque versionné commun au renderer et à Game
Engine. Le client et le serveur utilisent les mêmes cellules de 0,375 unité.
Le serveur sait calculer une trajectoire déterministe, vérifier la portée et
la visibilité et projeter l'avancement d'un trajet à une heure donnée. Un
nouvel ordre repart de la dernière cellule effectivement atteinte ; un arrêt
retardé ne peut pas interrompre un nouveau trajet. Les révisions obsolètes et
les destinations bloquées sont refusées sans modifier l'état courant.

### Essai connecté et reprise

Le laboratoire peut aussi persister ses déplacements. Il ne crée ni traversée
normale, ni récompense, ni achat. Même désactivée, l'ancienne traversée à
nœuds ne change pas. Pour activer explicitement le laboratoire côté moteur
en développement, avant de démarrer Game Engine :

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:HallSpatialPreview__Enabled = "true"
```

Démarrer aussi Player et le client, s'authentifier normalement, puis ouvrir
**/prototype/hall-libre?serveur=1** avec `VITE_HALL_SPATIAL_PREVIEW=1`.
Sans le paramètre, la démo précédente reste locale. Une erreur de connexion
ne fait jamais basculer le mode connecté vers une simulation locale.

L'API du laboratoire est propriétaire-seulement. La position et le reçu du
dernier mouvement sont mis à jour en une seule écriture PostgreSQL avec
comparaison de révision. Recharger la page récupère le même trajet et la
cellule effectivement atteinte. Deux onglets qui présentent le même ordre
reçoivent le même résultat ; un identifiant réutilisé avec d'autres
paramètres est refusé. Les reçus récents sont bornés et une révision obsolète
ne peut pas déplacer le groupe. Aucune sauvegarde de run n'est convertie.

## Lot 2 : une rencontre facultative avec aller-retour

Dans le Hall libre, sélectionner **La servante** ou **La console** ouvre un
aperçu. **S’approcher** donne un ordre de marche. L’arrivée montre l’action
possible ; elle ne parle pas, ne prend rien et ne rend rien. Parler à la
servante permet d’accepter **La broche égarée** ou de passer son chemin. Une
fois l’offre acceptée, il faut examiner la console, y prendre la broche, puis
revenir parler à la servante pour la lui rendre. Un refus ferme l’offre dans
cette session d’essai. Une reprise n’annule ni la décision ni le ramassage.

En mode connecté, le moteur vérifie l’instance, la fin du trajet, la portée
(1,25 unité pour la servante, 0,75 pour le ramassage) et le segment visible sur
le masque versionné. Il arbitre aussi les étapes et conserve le reçu des
mutations avec l’état sauvegardé. Une révision d’interaction distincte de
celle du trajet empêche deux onglets de prendre des décisions concurrentes.
Les sessions précédentes commencent sans offre résolue ; aucune migration de
sauvegarde de traversée n’est requise.

La broche est un état local à cette session, pas un objet d’inventaire. Elle
ne donne pas d’Éclats, n’écrit pas de relation de compte et n’altère pas
**Le Plateau fêlé**. La véritable traversée, ses combats, sa boutique et le
changement de pièce ne sont pas encore raccordés au déplacement libre.

## Lot 3 : séparer les deux modes de traversée

Une traversée enregistre son mode d’exploration indépendamment de son
mode de jeu. Le premier lot n’autorisait le démarrage spatial que dans les
tests et via des appels internes. Le départ normal suit désormais la
politique du serveur décrite en tête de ce document, sans muter une
sauvegarde existante.

Pour une traversée spatiale, les routes historiques par `runId` refusent
l’action par défaut, avant tout appel à leur gestionnaire. Sont notamment
bloqués la sélection d’un nœud, la sortie, le combat, le commerce, les
récompenses, le repos, le ramassage et les outils de développement. Le
propriétaire peut consulter la traversée et l’inventaire et abandonner ;
la sauvegarde aux points sûrs historiques ne s’applique pas au Hall libre.
La protection ne dépend pas du réglage qui autorise la création. Les futures
routes spatiales doivent vérifier leur action, leur portée et leur engagement
en plus de cette vérification de propriétaire.

Le mode ne convertit aucune traversée : le pilote et une partie restent
séparés, même lorsque le même compte utilise les deux.

## Lot 4 : marcher avec le groupe d’une traversée de test

Après authentification, le Hall d’une traversée spatiale active se
retrouve via `/run/<id>/hall`. Cette page ne se substitue jamais à une
sauvegarde classique et n’affiche pas l’équipe de démonstration si la
traversée ou la salle ne sont pas compatibles.

La carte charge l’équipe et les PV de cette traversée. Un clic au sol envoie
un ordre à `/api/v2/runs/{runId}/rooms/{roomId}/spatial/commands`. Le serveur
vérifie propriétaire, mode spatial, partie active, Hall courant et absence de
combat ou de récompense à traiter. Les déplacements et reçus sont enregistrés
par salle dans un stockage distinct ; ils ne changent ni les PV, ni les nœuds,
ni la révision de la traversée. Recharger reprend le même trajet dans le
même Hall. La broche reste dans le pilote indépendant. La boutique
et la sortie ne sont pas encore jouables sur cette carte.

## Lot 5 : repérer le premier adversaire

Le Hall spatial affiche **Le Veilleur** lorsque sa fiche active
`canon.enemy.veilleur-tapis` est publiée et rattachée au Hall dans Catalog.
La carte demande la liste au serveur pour la salle courante ; aucun ennemi de
remplacement n’est inventé si la fiche manque. Sélectionner la silhouette
montre l’aperçu. **S’approcher** donne un ordre de marche vers le repère
`watcher` du profil commun. Ni la sélection ni l’arrivée ne lancent d’action
automatique. La rencontre est contournable et n’ajoute pas de collision.

Le point d’approche ne correspond à aucun nœud sélectionné du graphe
historique. Le bouton **Affronter** utilise depuis le lot 8 une commande
explicite, avec validation serveur du site, de la portée, de l’arrivée et
de la visibilité. Une victoire, une fuite ou une défaite clôt ce combat
sans résoudre de nœud ni ouvrir de sortie.

## Lot 6 : sécuriser le déclenchement dans le moteur

Le démarrage interne du Veilleur prépare le vrai combat avec le groupe,
les compétences du Catalogue et les règles tactiques existantes. Il ne
sélectionne pas de nœud. Sous verrou de traversée, le moteur vérifie la
révision demandée, la fin du trajet, la portée et la visibilité. Le reçu
d’un démarrage validé empêche un doublon lors d’une reprise, y compris si
l’ouverture du combat a déjà décidé de l’issue.

L’état de la traversée, le reçu, la récompense éventuelle et l’événement
sortant basé sur l’issue sont enregistrés ensemble dans PostgreSQL. Une
écriture de marche concurrente ne peut pas déplacer le groupe derrière
l’engagement. Une annulation de la transaction ne laisse aucun de ces
éléments publié séparément.

## Lot 7 : jouer et retrouver les tours du Veilleur côté moteur

Les techniques, la fin de tour, le changement de rang et la fuite passent
par les mêmes règles que dans le combat historique. L’adaptateur spatial
vérifie l’instance de salle et le propriétaire, le combat et l’engagement
exacts, la révision de traversée et le héros qui a effectivement la main.
La résolution, les ressources du groupe, le reçu et la récompense éventuelle
sont écrits dans la même transaction. Une commande rejouée récupère l’état
courant sans relancer les animations ni réattribuer la récompense.

Après un rechargement, on retrouve le combat actif ou son issue ainsi que
l’identité de l’offre de victoire encore en attente. L’offre et les Éclats
proviennent de la résolution habituelle ; la fuite ne donne pas de butin.
## Lot 8 : ouvrir le parcours du Veilleur en développement

La surface d’essai du Veilleur est disponible uniquement dans l’environnement
Development, lorsque le Hall spatial et le duel sont activés (leurs valeurs
par défaut sur cette branche). Le serveur expose, par traversée et
instance du Hall, un démarrage explicite, l’état de l’engagement, les ordres
de combat et l’offre de victoire. Sans ce double réglage, l’inspection
du Veilleur ne rend pas le bouton disponible. Les routes historiques ne
permettent toujours ni de l’affronter ni de choisir son butin.

Le client partage le même écran tactique que les traversées historiques.
L’observation et l’approche ne démarrent pas le duel : seul « Affronter »
l’ouvre. Une reprise retrouve le combat en cours ou l’offre de victoire, sans
rejouer son ouverture. Une mutation dont la réponse est incertaine déclenche
une lecture de l’état du serveur, jamais un renvoi automatique de l’action.

L’offre doit être celle liée à la victoire du Veilleur. Choisir le vrai
bouton « Continuer » quand aucun objet n’a été tiré, ou un objet proposé
par le Catalogue, clôt l’offre et rend la marche à nouveau disponible au
même endroit. Une réponse perdue peut être redemandée avec le même
identifiant de commande, sans recréer l’offre ni l’objet. La révision et les
identifiants de résultat sont alors renvoyés même si l’offre a déjà été
consommée. Il n’y a aucun nouvel achat ni appel de mutation au service
Player dans ce parcours. Les consommables ne sont pas utilisables pendant
ce pilote, et la collecte d’un objet posé au sol faute de place reste à
brancher côté exploration spatiale.

## Lot 9 : se reposer au feu du Hall

Le feu se trouve dans l’aile ouest, à côté du passage libre. Il ne fait
pas obstacle à la marche. « S’approcher » déplace le groupe vers le point
d’accès ; seul « Se reposer » utilise la charge. L’ordre ne prend effet
qu’après l’arrivée et à 1,25 unité au plus, en vue du feu, dans le Hall
de la partie et avec les révisions d’état attendues.

Le repos existant rend jusqu’à **25 % des PV et du mana maximum** à chaque
héros vivant, sans relever un héros K.O. Le feu possède une seule charge :
le moteur persiste le même état que le feu de sortie, pour éviter de
doubler le repos quand ce raccourci sera raccordé. Réessayer la même
commande après une réponse perdue ne soigne pas de nouveau. La marche,
les nœuds, le butin et les portes ne sont pas modifiés.

Le client reprend le feu et ses braises depuis la sauvegarde. La
cinématique de repos existante se joue après une nouvelle validation,
pas sur un rejeu, et respecte la préférence de mouvement. Quitter la
cinématique laisse le groupe à la même place.

## Lot 10 : préparer la sortie, sans quitter le Hall

Le registre, le poste et le grand escalier ont trois points d’approche
distincts. Le moteur vérifie l’arrivée, la portée, la ligne de vue, la salle
et les révisions pour chacune des décisions. Signer réserve la voie du
laissez-passer ; le présenter au poste enregistre l’autorisation. Le
laissez-passer appartient à cette traversée, pas à la besace ni au compte.
Les deux reçus persistent et une répétition n’accorde aucune nouvelle
autorisation. Le trajet court ne passe ni par le Veilleur ni par le feu.

L’autorisation au poste ne vaut ni rencontre gagnée ni changement de pièce.
Le seuil peut préparer le vrai duel scripté de Him’Lit : quatre héros
agissent, puis la Réécriture laisse le groupe à un PV et ne donne aucun
butin. Le combat, toujours rattaché à la porte, reste lisible après
reconnexion jusqu’à l’acquittement de sa conclusion. Ni un combat ordinaire
ni une ancienne route du graphe ne peuvent le remplacer.

Ces étapes sont internes au moteur : la sortie n’est pas encore affichée
comme franchissable. Le défi alternatif du poste et l’acquittement de
l’outro doivent être connectés sans contourner l’autorité du seuil. Une
transition atomique ne sera exposée qu’avec un Palier dans lequel on peut
vraiment continuer et reprendre la partie ; reconnaître son nom dans une
réponse API ne suffit pas.

## Suite et règles à préserver

1. **Profil de salle et autorité.** Extraire les empreintes fixes vers un profil
   immuable commun au client et à Game Engine. Distinguer le mode d'exploration
   du mode de run. Position et trajet acceptés par le serveur dans une mise à
   jour ciblée : ne pas utiliser `EfRunRepository.UpdateAsync` pour chaque
   déplacement, car il réécrit l'agrégat. Reprendre un trajet sûr après coupure.
2. **Interactions explicites et persistantes.** Autoriser côté serveur selon
   instance, portée, visibilité et révision. Ne pas appeler `SelectNode` pour
   marcher. L'arrivée ne démarrera ni dialogue, ni combat, ni transition.
   Le feu conserve une seule charge et la même récupération. Une fuite
   n'autorise pas le passage. Le Plateau fêlé reste indépendant d'une
   éventuelle scène de broche.
3. **Combat et vraie sortie.** Réutiliser la résolution des combats et
   l'attribution unique du butin par engagement. Garder la politique de
   destination des portes latérales, la défaite scriptée d'Him'Lit et le crédit
   d'Éclats de la servante au premier vrai Hall → Palier. Dans le mode spatial,
   empêcher les anciennes routes d'activation de contourner les règles de
   portée, dont sélection de nœud, sortie, progression, marchand, repos et
   collecte. Une victoire n'est pas assimilée à un passage uniquement parce
   que le nœud est marqué résolu.
4. **Marchand réutilisable.** Le contrat historique réserve le Comptoir à
   l'entrée et consomme le droit de commercer après la transaction. En mode C,
   une visite ne renouvelle pas le stock. Sécuriser le paiement côté Player
   avec un identifiant durable rejouable : le débit distant actuel a lieu
   avant l'écriture Game Engine, donc un reçu uniquement local ne garantit
   pas l'unicité après une coupure.
5. **Comparer avant de généraliser.** Tester avec PostgreSQL et les services
   réels, comparer chemin court et chemin exploratoire, puis configurer le
   Palier après validation du Hall. Pas de généralisation automatique ni de
   fusion de cette branche de prototype.

Régressions à conserver : passage de la pièce 11 à 12, repos du Hall consommé
une fois, réutilisation du combat de seuil à la reprise, récompenses du Plateau
fêlé créditées une seule fois après le vrai passage, et restauration du même
stock/état de partie après rechargement. Les plans Hall/Palier du dossier C
sont des exemples de conception, pas les profils de production.

## Lot 11 : Palier libre et reprise après le seuil

Le profil partagé `palier.spatial.1.json` épouse le sol du diorama existant
(32 × 26,67 unités, cellules de 1/3). Il bloque les bords, le mobilier latéral
et l’estrade du Tome ; les approches du Tome et des deux portes sont
accessibles. Ces repères n’ouvrent ni dialogue, ni combat, ni destination.
La caméra, le décor et les charsets existants restent en place.

Le serveur choisit le masque à partir de la salle courante enregistrée par
le Catalogue. Les ordres et le stockage restent liés à la traversée et à
l’instance active ; ni les actions du Hall, ni les anciens nœuds ne sont
utilisés au Palier. Dans le client, « Reprendre » lit cette même salle :
une sauvegarde spatiale du Palier ouvre `/run/<id>/palier`, même depuis
un ancien lien vers son Hall. Une salle spatiale inconnue n’est jamais
ouverte dans l’ancienne carte.

Le moteur peut désormais accuser réception de la défaite scénarisée et
enregistrer dans la même transaction le Palier publié, sa position
d’arrivée et le reçu du seuil. Un rejeu exact retrouve ce reçu sans
réappliquer les soins ni déplacer le groupe. Le premier passage restaure
les PV, pas le mana, et ne donne ni butin ni crédit de victoire. Si le
Catalogue ou le profil de destination manque, la traversée reste dans le
Hall ; une réponse tardive ne peut pas rouvrir l’ancienne salle. Le
registre, le duel de porte et le départ ont d’abord été vérifiés en interne ;
leur raccordement au client est décrit au lot 12.

## Lot 12 : jouer le passage du Hall vers le Palier

En développement, une nouvelle traversée libre peut passer par le registre,
présenter son laissez-passer au poste, puis choisir d’affronter Him’Lit devant
la porte. Se déplacer ou survoler une interaction ne déclenche ni le combat
ni le passage. Il n’y a pas de route alternative de garde dans ce lot.

Le duel conserve ses quatre premiers tours alliés, sa Réécriture infinie
et son issue scénarisée. Après l’outro (ou son saut volontaire), le client
confirme le départ auprès du serveur et rejoint le Palier dans la même
traversée. Reprendre avant ce départ retrouve le même combat terminal ;
reprendre au Palier retrouve la salle et le dernier déplacement, sans
rejouer le duel ni restaurer à nouveau les PV. Si le Palier n’est pas publié,
le registre ne donne pas accès à un duel sans issue.

## Lot 13 : retrouver la servante dans le Hall libre

Le Plateau fêlé est la rencontre du jeu, indépendante de la broche du
laboratoire. La servante est visible près de son ancre. Il faut s’approcher
et choisir volontairement de lui parler ; le choix n’est appliqué qu’à
portée et en vue, après contrôle des révisions de la salle et de la marche.

Aider, se taire, prévenir le Majordome ou ignorer conserve les conséquences
existantes. Les Éclats d’aide ou de veille restent réservés au premier
passage réel au Palier. Les effets qui concernent le Majordome ne se
déclenchent ni sur le Veilleur ni sur Him’Lit. Une décision résolue est
relisible après rechargement, sans répéter la scène de signalement ni ses
effets. Le départ du Hall ne dépend pas de cette rencontre.

## Lot 14 : récupérer le butin laissé près du Veilleur

Lorsqu’un butin sélectionné après la victoire est posé au sol par manque
de place dans la besace, le serveur le rattache au point d’approche du
Veilleur. À portée, on peut le ramasser ou échanger un objet non équipé ;
l’objet laissé en échange reste récupérable à cet endroit. Une réponse
perdue n’entraîne pas un deuxième ramassage. Les ordres valident le
propriétaire, la salle, la position, les révisions d’état et la provenance
de l’objet. Cela ne couvre ni les caches d’Éclats ni les autres objets qui
n’ont pas encore de position spatiale authentique.

## Lot 15 : ramasser les Éclats du Hall

Chaque Hall libre propose de deux à cinq caches, réparties parmi huit points
validés sur le sol du diorama. Les emplacements restent les mêmes à la
reprise. Ils ne bloquent pas le trajet et ne se ramassent jamais par
proximité seule. « Ramasser les éclats » confirme un choix à 0,75 unité,
en vue de la cache, sans combat ni étape de carte à nœuds.

Le ramassage marque définitivement l’emplacement et enregistre un seul
crédit de **15 Éclats du Palais**. Le serveur inscrit le reçu et l’événement
de crédit dans la même transaction ; Player traite cet événement une fois
par cache. Cela ne consomme aucune place dans la besace. Le client signale le
crédit en cours sans simuler le solde. La scène de Mina accompagne une seule
fois le ramassage confirmé, pas la relecture ni la reprise. Le Palier
spatial ne réutilise pas les emplacements du Hall.

## Lot 16 : habitants et décors d’ambiance en exploration libre

Le Hall et le Palier libres affichent la mise en scène correspondant à
l’humeur V2 de la traversée. Ils reçoivent la projection du serveur et
réutilisent les sprites, décors et déplacements des habitants déjà définis
pour cette humeur. Le client ne tire pas une nouvelle humeur au chargement.
Sans projection V2 valide, il n’ajoute pas de foule synthétique.

Les trajectoires décoratives protègent les points d’approche et les
emplacements visibles des interactions spatiales. Ces habitants ne modifient
pas le masque de marche et ne prennent aucun clic de jeu. La servante, le
Veilleur et Him’Lit restent des rencontres à part. Ce raccord ne réactive pas
les choix de l’Écho, la création de PNJ interactifs issue des nœuds ni le
Comptoir : ils nécessitent leurs propres points et règles spatiales.

## Lot 17 : les choix de l’Écho sans nœud

Chaque Hall et Palier libre dispose de deux repères d’inspection. Il faut
arriver volontairement à portée, les voir et confirmer « Examiner ».
Marcher, relire la pièce ou examiner le même repère ne fait pas progresser
l’histoire une seconde fois. Ces découvertes sont propres à la salle.

Le panneau de l’Écho emploie les offres et le texte du serveur pour l’humeur
de la partie. Les décisions suivent la même politique que les traversées
historiques : un choix accepté reste dans l’historique, peut avoir une
suite au Palier et ne se rejoue pas au rechargement. Le souvenir gagné à
la conclusion est crédité une fois par Player ; l’ancienne route de choix
reste fermée aux traversées spatiales. Les repères ne sont ni des PNJ
générés, ni des combats, ni une condition pour quitter une salle.

## Lot 18 : le Comptoir du Hall en exploration libre

Le chariot du Comptoir est un repère facultatif du Hall, près de l’entrée.
On s’en approche avant de choisir « Ouvrir le Comptoir ». Consulter, discuter
ou repartir ne consomme rien : une visite n’ajoute ni stock, ni nouvel échange.
La vente est réservée aux objets éligibles de la besace (hors équipement
porté et objets au sol). Si le Catalogue publie le Reste de thé canonique,
le Comptoir en propose un à **350 Éclats du Palais**. Ni les tables de récompense
historiques ni un objet de secours ne remplissent le comptoir. Un achat ou une
vente confirmé consomme l’unique échange du Hall courant.

Game Engine vérifie la portée, la ligne de vue, l’arrivée et les révisions.
La place et l’article exact sont réservés durablement avant toute demande
de débit à Player. Si le résultat est incertain, les opérations concurrentes
sur la traversée attendent le règlement, mais le jeu peut relire le Comptoir
et reprendre le même paiement : la référence est attribuée par le serveur,
et le débit et sa décision sont sauvegardés ensemble dans Player.
Une confirmation ne remet l’article qu’une fois ; un vrai solde insuffisant
libère la réservation sans dépenser l’échange. Les crédits d’une vente sont
enregistrés avec le retrait de l’objet et transmis par l’outbox existante.

Le Comptoir spatial n’active ni la boutique historique à nœuds, ni un
marchand générique au Palier. Avant désactivation du mode sur un environnement
déjà ouvert aux joueurs, solder les échanges en attente.
