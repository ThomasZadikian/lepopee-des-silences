# Exploration et événements

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot. Le parcours natif actuel démarre dans la [clairière](../reference/clairiere-ambiance.md), rejoint le Camp par l’Est, puis le Temple ; le Hall et le Palier restent séparés.

Une nouvelle traversée commence par le recrutement au Camp des fouilles. Au seuil des ruines, le serveur crée la partie dans le Hall en exploration libre. Le moteur crée une salle spatiale sans graphe de déplacement. La reprise utilise la salle et la position enregistrées par le serveur. Le retour au Seuil conserve la partie. Le joueur peut abandonner explicitement pour recommencer.

Les anciennes sauvegardes à nœuds restent stockées, consultables par l’API et abandonnables. Le client explique pourquoi elles ne sont plus jouables. Aucune conversion automatique. Les routes publiques de déplacement par nœud sont retirées. Les identifiants historiques encore utilisés dans les données de combat et d’entraînement ne sont pas des destinations de marche.

## Marcher et interagir

Le clic au sol demande un trajet vers une cellule. Le serveur vérifie la géométrie, la session et la révision, puis confirme la progression. Observer permet de sélectionner un repère. La consultation seule ne déclenche aucun combat. Les actions dépendent de la présence, de la portée, des choix déjà effectués et de la disponibilité de la session. Un affrontement ou un choix en cours doit être résolu avant de reprendre la marche.

### Marche libre et patrouilles

Le Hall et le Palier conservent leurs masques de 96 × 80 cellules et leurs coordonnées de sauvegarde. La taille physique de chaque cellule détermine directement les distances de marche, les portées et les pas exposés aux patrouilles. Le Hall mesure 48 × 40 unités (cellule de 0,5), le Palier 32 × 26,67 (cellule de 1/3). Hors obstacles, les surfaces accessibles sont respectivement de 1 589,75 et 653,33 unités carrées. La marche reste à 3 unités par seconde et la course à 4,95. Une unité vaut deux pas, diagonales comprises selon leur longueur.

### Cartes peintes du Hall et du Palier

Les deux salles jouables reprennent le cadrage du Camp des fouilles, référence pour toute nouvelle pièce d’exploration selon [la charte des tableaux peints des Veilles](../reference/gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). L’échelle et le plan restent propres à chaque lieu. La touche V ou la commande « Vue d’ensemble » bascule entre le suivi rapproché (×1,97 dans le Hall, ×1,48 sur le Palier) et la carte entière. Le cadrage choisi est conservé pendant les trajets. La rotation reste réservée au laboratoire. Les portraits ronds conservent les jauges de vie et de mana. Un survol ou le focus clavier affiche le nom du site sur un cartouche au lavis. Observer reste disponible pour les cibles hors champ.

Le client projette une illustration WebP 16:9 sur le sol avec une caméra orthographique. Le décor, les personnages et les zones cliquables partagent cette caméra. Les coordonnées sont définies dans `spatial/paintedRoom.ts`. Le Hall place son sol entre 28,5 % et 92,5 % de la hauteur du tableau, le Palier entre 31 % et 92,5 %. Le serveur et le client utilisent le même profil spatial. Le clic sur un repère de porte ou sur le Tome rejoint le point d’approche existant. Le franchissement est une action distincte, validée par le moteur. Dans la direction validée, le bâti reste peint et les vantaux animés en sont séparés. Un changement visuel n’ouvre pas un accès par lui-même. La formation conserve le trajet validé en passage étroit. La vue accessible reste disponible si le contexte WebGL est indisponible.

La profondeur visuelle ne change pas les déplacements. Un mobilier au premier plan peut cacher la silhouette du Porteur s’il passe derrière, sans bloquer un clic ni disparaître à son approche. Le vitrail du Hall et l’arcade du Palier ont des calques de lumière distincts. La lumière se décale légèrement en suivi, sans bouger en vue d’ensemble ou avec le mouvement réduit.

Les portes ouest et est du Hall sont orientées à 80°. Les marches et les battants conduisent aux cellules (6, 43) et (89, 43). Les battants s’ouvrent en 0,8 seconde à 1,25 unité du point d’approche et se referment au-delà de 2,4 unités. Ces galeries restent sans destination jouable. La porte centrale s’ouvre après confirmation du duel par le serveur. Seule la résolution du duel permet le passage au Palier. En mouvement réduit, les galeries changent instantanément d’état et le duel démarre sans délai.

Le Comptoir du Hall est suspendu. Le serveur refuse les nouveaux achats et ventes. Le client masque la carriole, la marchande, le halo et la destination dans Observer. Seule la vérification d’un ancien paiement en attente reste accessible à la reprise. La cellule (28, 72) et les distances de patrouille restent inchangées. Les conversations du Palier se déclenchent près de (39, 55) et (57, 32). Les identités des rencontres et des caches sont conservées.

Publier le moteur et le client ensemble. La révision de grille reste à 1 car les indices, les obstacles et les chemins enregistrés sont compatibles. Une marche encore active à la mise à jour est recalculée avec sa date de départ et les nouvelles distances. Recharger le client après publication.

La session spatiale conserve le quota, le seuil courant, le nombre de rencontres engagées et la distance déjà acquise avant le trajet. Le serveur compte uniquement les cellules atteintes en cas d’arrêt ou de changement de cap. La graine détermine l’humeur. L’identifiant de salle et le numéro de la patrouille déterminent le tirage reproductible. Les plafonds sont de trois à cinq patrouilles dans le Hall et de deux à quatre au Palier.

| Humeur | Intervalle en pas exposés |
| --- | --- |
| Ordinaire | 40–90 |
| Hostile | 20–45 |
| Assoupi | 60–110 |
| Curieux | 30–65 |
| Bienveillant | 60–100 |
| Oublié | 25–90 |
| Deuil | 40–80 |
| Fête | 35–75 |
| Mélancolique | 35–80 |

L’entrée est protégée dans un rayon de 1,6 unité de décor. Les abords de l’ancien emplacement du Comptoir, du feu, de la porte, de la servante et du Veilleur sont protégés jusqu’à leur portée augmentée de 0,35 unité. Une zone protégée suspend le décompte. Attendre et tourner la caméra sont gratuits.

Le serveur tronque le chemin sur la première cellule exposée atteignant le seuil. À l’arrivée, `ambush` impose la rencontre, y compris après reconnexion. La transaction d’ouverture consomme une seule patrouille et stabilise la position. La voie de combat ordinaire existante sélectionne le site côté serveur. Les reçus du Veilleur, des patrouilles et du duel restent distincts. Les objets excédentaires sont regroupés près du Veilleur dans le Hall et à l’entrée du Palier.

### Autorisation du Hall

Le groupe rejoint directement la porte du Palier. Le serveur vérifie la portée, la ligne de vue, la disponibilité du Palier et les révisions. Le duel contre Him’Lit reste obligatoire. Aucune signature, preuve ni présentation ne conditionne le duel ou la sortie. Les anciens reçus restent lisibles.

Pour ajouter une salle, fournir sa géométrie versionnée, ses ancres, ses zones protégées, son quota, sa composition de combat au Catalogue et son lieu de récupération du butin. Tester la reprise pendant la marche, à l’interception et après le combat. Une nouvelle géométrie incompatible exige une stratégie de reprise.

Les descriptions historiques des événements ci-dessous ne définissent plus le mode de déplacement.

## Île des développeurs

Les essais de combat utilisent une copie de l’équipe, hors progression. Aucun déplacement dans la traversée réelle ne résulte d’une commande de l’atelier. L’identifiant d’un combat ou d’un emplacement de test ne peut pas servir de commande de marche.

## Vérification fonctionnelle

Démarrer une partie normale, marcher puis revenir sur ses pas. Recharger et contrôler la position. Ouvrir puis fermer le carnet sans lancer de déplacement. Vérifier le refus d’une révision périmée, le verrouillage pendant un combat et la reprise au Palier après le passage du Hall. Vérifier qu’une ancienne URL de déplacement renvoie 404.

Voir [la scène](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/pages/HallSpatialPreviewPage.vue) et [le contrat](../reference/architecture-c-hall.md).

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

Le Hall et le Palier ont chacun deux conversations d’ambiance. En passant à proximité d’un habitant, le joueur entend une courte réplique adaptée à l’humeur. La bulle laisse la marche et la caméra libres. À l’arrivée, le serveur valide la proximité et la ligne de vue sur les cellules du trajet achevé. Il comptabilise chaque conversation une fois dans la salle. Les décisions restent explicites dans l’Écho et conservent leurs effets et souvenirs. Les conversations sont facultatives.

Utiliser `GET /api/v2/runs/{runId}/rooms/{roomId}/spatial/palace` et ses opérations `POST /discoveries` et `POST /choices`. La lecture ne modifie rien. Les deux écritures exigent `requestId`, `expectedRunRevision`, `expectedMovementRevision` et `expectedGeometryRevision` ; la conversation ajoute `landmark` (`First` ou `Second`) et le choix ajoute `offerId` et `choiceId`. Un rejeu exact restitue la projection courante sans réappliquer l’action. La route ancienne reste réservée au parcours à nœuds.

### Intégration visuelle

Le [registre des 43 usages](../reference/palais-vivant-inventaire.csv) distingue les illustrations, les éléments partagés et les effets calculés. Le client dispose de 21 atlas de 16 cases et de quatre bandes de trois poses assises. Les 348 cases ne représentent pas 348 personnages distincts. Pour remplacer un dessin, conserver son cadrage, sa transparence et sa position dans la planche. Contrôler son ancrage au sol dans les deux cadrages et pendant le suivi du groupe.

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

## Prologue · Le Camp des fouilles

Dans « Découvrir Le Palais », « Nouvelle traversée » ouvre le camp. Une reprise rejoint directement la salle sauvegardée.

La référence des interactions reste la démo Camp-des-fouilles-Recrutement.html. La [composition du décor suit le Camp V2](../reference/bibliotheque-cartes.md). Conserver le cartouche au lavis au survol ou au focus, les ellipses dorées au sol, le portrait détouré et les filets or de la fiche. Le menu Session du titre est masqué dans le camp pour dégager les commandes de caméra et de sortie.

Le Porteur arrive seul par le chemin au sud-ouest. La proposition B active le suivi rapproché. V alterne avec la vue complète sans changer la position. Clic au sol, flèches et ZQSD déplacent le Porteur. Échap interrompt un trajet ou ferme une fiche. Les cinq habitants facultatifs ont chacun une fiche illustrée sans dialogue.

Le joueur choisit un compagnon sur la carte ou dans la galerie de portraits pour approcher et recruter. Au clavier, E à portée effectue la même action. Une seule interaction avec Mina ou son frère Satyr Omoncul recrute les deux au sud du feu. Hizumi Mastore attend au nord-est du foyer et peut rejoindre avant ou après eux. Les anciens identifiants techniques thomas et mane restent stables. Les recrues suivent leur prédécesseur dans l’ordre de recrutement, avec un espacement de 72 pixels le long du trajet. Aucun dialogue ni combat ne conditionne le recrutement.

| Identité proposée | Occupation | Position |
| --- | --- | --- |
| Anselme | Chef de fouille, carnet | Tentes ouest |
| Iria | Intendante, mains au feu | Tabouret central |
| Silas | Manœuvre, panier | Navette entre le camp et le sentier nord-est |
| Nora | Céramologue, tri des tessons | Tamis au sud-est |
| Basile | Cartographe, lecture du plan | Auvent est |

Les ruines restent accessibles dès l’arrivée. Tant que le groupe compte moins de quatre membres, le seuil indique les recrues manquantes et refuse le passage. « Rester au camp » conserve la position. « Franchir le seuil » redonne la main à la procédure normale de création, avec confirmation préalable si une ancienne traversée existe. Quitter le camp retourne au choix de traversée. La formation reste en mémoire côté client jusqu’au départ. Quitter ou recharger le camp réinitialise le recrutement. Le serveur crée le groupe complet lors de la création de partie.

Le repère de 1 672 × 941 superpose un fond forestier, un terrain et les objets de `campScenery.ts`. Les polygones de circulation, les sites et les points d’approche restent dans `apps/game-client/src/features/camp/camp.ts`. Le masque retire les empreintes des objets placés. Le tri commun aux PNJ, aux héros et au décor compare les pieds à la ligne de chaque pièce indépendamment du zoom. Un pas de grille vaut huit pixels de référence. Le calcul A* commun au prototype du Hall interdit de couper les angles. Les cinq portraits et leurs feuilles WebP indépendantes sont sous `art/`. Chaque feuille contient quatre cellules de 160 × 148, dans l’ordre face, occupation, pas et dos. Seul Silas parcourt une boucle dans cette version. Tester le chemin du titre au seuil avec `npx playwright test camp.spec palace-title` depuis le client. Les réponses des services de ce test sont simulées.

## Direction future du Hall · portes (non implémentée)

Conserver le seuil principal. Retirer l’ouverture du fond à gauche lors de la prochaine reprise du décor. Prévoir une porte sur chacun des murs latéraux. Pour les rendre lisibles depuis la vue peinte, montrer les murs de trois quarts dans deux renfoncements et séparer le chambranle, le battant fermé et le passage découvert. Le battant est fermé au repos. Son apparence et la disponibilité du passage devront refléter la progression confirmée par le serveur.

Piste à tester à l’ouverture uniquement — un bref mouvement vers une vue peinte de la porte concernée, puis retour au suivi du groupe ou transition de salle. Conserver une ouverture sans mouvement de caméra lorsque les animations sont réduites. Le cadrage, les accès et les déclencheurs actuels restent inchangés dans la présente version.
