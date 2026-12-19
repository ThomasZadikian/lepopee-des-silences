# Infinite Way : expérimentation du Hall libre

## Lot 1 : essayer la marche, sans écrire dans une partie

Le prototype peut être ouvert dans le vrai client, sur la branche `feature/architecture-c-hall` issue de `develop` à `ec16ecc` :

```powershell
cd apps/game-client
$env:VITE_HALL_SPATIAL_PREVIEW = "1"
npm run dev
```

Ouvrir ensuite **/prototype/hall-libre** sur l'adresse affichée par Vite.
La configuration est désactivée par défaut. Sans elle, cette entrée ne s'ouvre
pas, et la traversée à nœuds reste inchangée. Aucun compte n'est nécessaire pour
le prototype. Le chargement du catalogue est toujours obligatoire pour le jeu.

Cliquer au sol ou choisir un repère. Glisser pour tourner, défiler pour zoomer.
Les flèches déplacent lorsque la scène a le focus ; Échap arrête la marche.
Les quatre héros réutilisent leurs charsets. Le meneur calcule un trajet sur
une grille de 0,25 unité et les suivants réutilisent ses virages. Les bases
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
Engine. Le client et le serveur utilisent les mêmes cellules de 0,25 unité.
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

Une traversée enregistre désormais son mode d’exploration indépendamment de
son mode de jeu. Les traversées existantes et le bouton de départ normal
restent en `legacyNode`. Le moteur peut créer une traversée `spatial` dans les
tests et via des appels internes, uniquement en développement avec
`HallSpatialRun__Enabled=true`. Ce réglage n’ajoute ni option publique ni
mutation de mode à une traversée existante.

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

Avec le client de développement déjà lancé selon le lot 1, ouvrir
`/prototype/hall-libre?partie=<identifiant-de-traversée>` après authentification.
La traversée spatiale de test doit déjà exister. Activer côté moteur
`HallSpatialRun__Enabled=true` et la disponibilité du catalogue
(`CatalogContent__RunsEnabled=true`). Aucun nouveau bouton de départ n’est
proposé sur l’écran principal. Sans traversée compatible ou si la salle n’est
plus active, le client refuse plutôt que d’afficher les quatre héros du pilote.

La carte charge l’équipe et les PV de cette traversée. Un clic au sol envoie
un ordre à `/api/v2/runs/{runId}/rooms/{roomId}/spatial/commands`. Le serveur
vérifie propriétaire, mode spatial, partie active, Hall courant et absence de
combat ou de récompense à traiter. Les déplacements et reçus sont enregistrés
par salle dans un stockage distinct ; ils ne changent ni les PV, ni les nœuds,
ni la révision de la traversée. Recharger reprend le même trajet dans le
même Hall. La broche reste dans le pilote indépendant. Les combats, la
boutique, le feu et la sortie ne sont pas encore jouables sur cette carte.

## Lot 5 : repérer le premier adversaire

Le Hall spatial affiche **Le Veilleur** lorsque sa fiche active
`canon.enemy.veilleur-tapis` est publiée et rattachée au Hall dans Catalog.
La carte demande la liste au serveur pour la salle courante ; aucun ennemi de
remplacement n’est inventé si la fiche manque. Sélectionner la silhouette
montre l’aperçu. **S’approcher** donne un ordre de marche vers le repère
`watcher` du profil commun. Ni la sélection ni l’arrivée ne lancent d’action
automatique. La rencontre est contournable et n’ajoute pas de collision.

Cette livraison permet seulement de repérer l’adversaire et de l’approcher.
Le bouton **Affronter** reste indisponible : ouvrir ensuite un vrai combat
exigera une commande séparée, avec vérification serveur de la fin du trajet,
de la portée et de la ligne de vue, puis une résolution et des récompenses
persistées par engagement. Le point d’approche ne correspond à aucun nœud
sélectionné du graphe historique. Le domaine sait déjà distinguer la
victoire, la fuite et la défaite pour un site spatial, sans résoudre un
nœud ni ouvrir une sortie ; cette clôture n’est pas encore appelée par
l’interface.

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
Development, avec `HallSpatialRun__Enabled=true` et
`HallSpatialRun__CombatEnabled=true`. Le serveur expose, par traversée et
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
