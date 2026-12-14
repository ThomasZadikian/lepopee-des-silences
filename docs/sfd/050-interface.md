# SFD-050 · Menus et Carnet du Pèlerin

> **État de la branche : traversées suspendues.** Cette SFD décrit les mécanismes conservés par le moteur, pas le contenu jouable du catalogue vide. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** interface Web PC des menus, références, superpositions et décision en combat. Le design validé du carnet découle de la maquette 02 ; ses fonctions proviennent des écrans raccordés, pas des exemples illustratifs.

## Parcours et hiérarchie des menus

Dans le Hall, les **Médaillons vivants** sont cliquables sur le plateau lui-même. Au clavier, le focus présente la même rencontre et les mêmes deux suites qu’à la souris. La fiche reste sous la scène ; les médaillons ne se retrouvent pas dans l’interface de combat.

| Surface | Rôle |
| --- | --- |
| Accès, choix du personnage, compte | Écrans autonomes dans la DA commune ; la session (accès au compte et sortie de session) n’est pas rangée dans les actions de traversée. |
| Seuil du Palais | Lancer ou reprendre une traversée, consulter les accès de préparation et de référence. |
| Barre du Carnet en exploration | Cinq accès directs : **Équipe**, **Besace**, **Lois**, **Journal**, **Pause**. Le plateau reste ouvert derrière le carnet ; pas de deuxième rangée de raccourcis dupliqués en tête de carte. |
| Dialogues et offres pendant l’exploration | Superpositions de résolution sur la carte assombrie : PNJ, issue/choix, objet, marchand ou récompense selon la phase. Une comparaison ou un remplacement d’objet doit rester dans son parcours de résolution. |
| Combat | Interface compacte : menu auprès de l’unité active, cibles accessibles en scène, journal d’action autonome, indicateurs, verdict puis suite. Le Carnet de l’exploration n’est pas la source des commandes de combat. |
| Bilan et récompenses | Surfaces de fin de rencontre ou de traversée, distinctes de l’état du groupe, de la boutique et du compte. |
| Île des développeurs | Le bouton **Île des développeurs** ouvre un essai isolé depuis le Hall en exploration, avec l’équipe courante. Le bouton figure près de **DevTools** et **Session**, uniquement si l’atelier est autorisé. Le point de retour est le Hall d’origine. En combat, les deux sont dans **Menu**, dans l’Île comme dans une traversée normale active. En développement, il est réservé aux rôles Developer et Administrator avec les outils activés ; le serveur contrôle également le jeton et la propriété de la traversée. Le joueur n’en a pas besoin pour progresser. |


### Le Comptoir

La carriole à gauche du repère **Entrée** ouvre le Comptoir sans sélection de nœud. Le plateau courant reste visible sous un voile noir à 65 %, sans flou et sans interaction. La marchande occupe la gauche avec son portrait en pied détouré ; la diagonale dorée et le titre reprennent les annonces de combat. À droite, la conversation donne trois réponses et les onglets **Acheter**, **Vendre** et **Discuter** restent accessibles. La liste et la fiche détaillée sont côte à côte ; le solde est visible, la sélection d’un article ne lance pas l’échange. Échap ou **Reprendre la run** permet de partir sans transaction. Les onglets et les boutons restent accessibles au clavier, même sans animation.

## Repères dans l’arène

- L’initiative est une colonne fine à gauche du décor, derrière le reste de l’interface. Les portraits montrent le visage illustré des héros qui en disposent, ou le visage cadré dans la silhouette procédurale, avec le nom au-dessus et un contour doré pour l’unité active. Les unités absentes de l’initiative du moteur n’occupent pas de place dans la colonne. Sur une fenêtre assez large, le menu d’action garde la colonne libre, y compris au tour d’un allié à l’arrière. Le panneau se place au niveau du cadre de l’unité active, ou juste à côté si une figurine gêne. Les sous-menus restent reliés au panneau précédent : ils se déploient latéralement quand c’est possible et se replient au-dessus ou en dessous pour éviter les combattants et les cibles.
- Le journal de combat est en bas à droite. **Compteur de dégâts**, à côté du journal, et **Voir les dégâts**, sur le verdict, ouvrent le relevé de la rencontre en lecture seule. Échap ferme cette fenêtre et ramène au bouton d’origine, sans jouer un tour ni quitter le verdict. À côté du nom de la carte, **Menu** est fermé à l’ouverture et contient **Session**, **DevTools** (si autorisé) et **Animations**. Les commandes propres à la salle restent séparées.
- Si le niveau est renseigné, son badge déborde du coin supérieur droit du cadre. Les ennemis non communs, rares, épiques, légendaires ou chromatiques portent le badge de rareté au coin supérieur gauche ; son explication est accessible au survol ou au focus. La rareté non commune est verte. L’ennemi chromatique porte une aura arc-en-ciel, fixe si les animations sont coupées.

- Les cadres mesurés évitent de se couvrir lorsque l’espace le permet, sans déplacer ni la figurine ni sa cible. Une ligne fine relie à son unité un cadre vivant déplacé. Un ennemi K.O. garde seulement un repère compact tant que sa place n’est pas reprise. Après remplacement, sa figurine et son cadre ne reviennent pas.
- Un renfort annoncé par le moteur affiche au centre un cartouche temporaire, sans bloquer la scène. Pour ce boss : **Le mannequin invoque un allié**. Le cartouche se ferme à la fin de l’invocation, y compris sans animations.

## Ouvrir le carnet

- **Équipe → Vestiaire** : État de l’équipe pour les ressources et modificateurs de la traversée ; Statistiques et Équipement pour les fiches du personnage ; Talents est un raccourci vers l’Atlas plein écran. Voir [SFD-040](040-progression-et-equipement.md).
  - Le Vestiaire utilise une page de travail élargie sur ordinateur, avec un index compact et un panneau principal défilant. Changer de page revient en haut sans réinitialiser le personnage sélectionné dans les écrans d’administration du personnage.
  - **État de l’équipe** ouvre la **Galerie** : une carte par héros, avec sa silhouette, son niveau, ses ressources actuelles et un badge explicite en cas de K.-O. Les effets de la traversée figurent sous la galerie. La Besace reste un écran distinct et les techniques issues des talents se consultent dans les Talents ou le combat.
  - **Statistiques** reprend la Galerie sous forme de fiche : choisir un portrait affiche le héros en pied et les groupes Ressources, Offensive, Défense et Tempo de ce héros. La grille sépare la base connue, les bonus de la tenue, les gains de talents et le total au prochain combat, hors effets temporaires, lois et conditions de salle. Les bonus d’attributs permanents de la branche sélectionnée (par exemple ceux de Mina) sont inclus. La grille est en lecture seule : aucun point de statistique ne peut être investi. Hors traversée, l’écran affiche aussi le héros en pied et conserve les valeurs du profil permanent.
  - **Équipement** ouvre le **Vestiaire du Palais** en traversée : portraits cliquables, héros au centre, cinq emplacements fixes à gauche et cinq à droite, fiche et forge à droite. Les bordures de 3 px des cases et de 2 px du comparatif reflètent la rareté ; le rendu du héros utilise la figurine procédurale avec un repli SVG. La tenue du Hall persiste entre traversées, sans duplication dans le profil Player. Hors traversée, le comparatif historique de ce profil reste distinct.
  - **Talents**, accessible directement sur la carte ou depuis Équipe, ouvre **l’Atlas des Veilles** en plein écran, par membre : cinq voies visuelles, dix colonnes de rangs, l’inné et le final aux extrémités, bouton **Héroïque** et panneau de détail refermable. Les nébuleuses et les étoiles restent statiques si les animations sont coupées ou si le navigateur demande un mouvement réduit. Les talents non équipés sont grisés mais inspectables ; le zoom aide à lire la carte. Après avoir inspecté un astre, **Équiper**, **Remplacer** ou **Retirer** prépare une sélection. Le récapitulatif indique le niveau et le bonus ; **Appliquer les talents** confirme pour cette seule traversée. Les ronds en pointillés sont des emplacements libres, pas des talents verrouillés. Les noms et les états sont accessibles au clavier, sans animation. Le fil doré montre la sélection ; un lien pointillé orange ne s’affiche que pour un prérequis réel du talent consulté. En combat, **Voir les talents** depuis une fiche ennemie connue ouvre la vue dédiée en lecture seule : seuls les talents réels de cette instance sont affichés. Échap revient d’abord à la fiche, puis au combat.
- **Besace** : inventaire de traversée et actions réellement supportées par les objets.
- **Lois** : lois actives et climat ; révoquer une loi seulement lorsque la capacité correspondante est disponible.
- **Annonce d’entrée** : avant le premier choix d’une salle, un seul panneau présente sa météo et toute nouvelle loi effective. Il reprend le bandeau sombre des annonces de tour, avec un sceau et les effets expliqués en clair. Une loi déjà annoncée et encore active n’est pas répétée. La météo est présentée même si elle est identique à la salle précédente, mais une reprise dans la même salle ne relance pas le panneau. **Entrer dans la salle** ou **Échap** le ferme ; il n’a pas de limite de lecture. **Carnet → Lois** conserve la météo et les lois actives. Les aperçus **DevTools → Lois** et **DevTools → Salle** montrent le même panneau sans modifier la traversée.
- **Rendu météo** : les mêmes neuf profils visuels s’appliquent en exploration et en combat, à partir de la valeur envoyée pour la salle. Pluie et grêle n’ont pas le même mouvement, la brume se déplace au ras du sol, l’orage ajoute des lueurs, et la canicule projette des faisceaux ambrés qui dérivent, des reflets au sol et un frémissement de l’air, sans soleil fixe ni flou sur l’interface. Les cendres et les autres conditions ont leurs propres formes et couleurs. Les effets ne capturent ni les clics ni le focus. Lorsque les animations sont coupées ou réduites, l’ambiance reste visible sans mouvement.
- **Journal** : le Journal de traversée dépend de la possession du **Carnet de bord**. Sans cet objet, le chapitre ouvre **Aide & références**, qui reste accessible avec les liens Tutoriel, Statuts et Manifestations. Le journal de combat n’a pas cette condition.
- **Pause → Traversée** : Reprendre ferme le carnet ; sauvegarde, sortie de salle et abandon suivent [SFD-010](010-compte-et-traversee.md). L’abandon ferme la double page avant d’ouvrir sa confirmation dédiée ; annuler laisse la traversée active. **Options** présente le réglage **Animations**. En absence de choix, il respecte la préférence de réduction des mouvements du navigateur ; le choix manuel est mémorisé sur ce navigateur. Ce n’est ni une configuration graphique globale ni une promesse de désactiver tout rendu.

Le carnet comporte un onglet par chapitre et un index de pages. Dans les navigateurs supportant le dialogue natif, son ouverture rend l’arrière-plan inerte ; fermeture par bouton, Échap ou clic extérieur prévu par le composant, retour de focus au déclencheur s’il existe encore. Les fonctions doivent rester accessibles au clavier, le survol présentant une information complémentaire également atteignable par le focus lorsque prévu.

## Vérification fonctionnelle

1. Au clavier et à la souris en exploration, ouvrir chaque chapitre, passer d’une page à l’autre, fermer et retrouver le focus. Vérifier qu’aucun nœud ne s’active derrière le carnet.
2. Tester un compte avec puis sans Carnet de bord : l’aide reste accessible et le Journal de traversée n’est disponible que lorsque le moteur l’indique.
3. Couper les animations, recharger et vérifier le maintien du choix ; les chemins, les choix et les dégâts demeurent lisibles.
4. Traverser un dialogue, une récompense, une consultation de l’équipement, un combat et un verdict. Vérifier la lisibilité et l’action principale de chaque surface, ainsi que l’absence de faux boutons issus d’une maquette. La version mobile ne fait pas partie du périmètre.

## Sources de vérité

- [Carte et chapitres](../../apps/game-client/src/pages/RunPage.vue), [dialogue et focus](../../apps/game-client/src/shared/components/CarnetDialog.vue), [double page et index](../../apps/game-client/src/shared/components/CarnetSpread.vue), [styles communs](../../apps/game-client/src/shared/styles/carnet.css), [réglage d’animation](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.vue).
- [Seuil](../../apps/game-client/src/pages/ThresholdPage.vue), [session](../../apps/game-client/src/features/account/components/SessionMenu.vue), [combat](../../apps/game-client/src/features/side-battle/HallSideBattle.vue), [récompenses](../../apps/game-client/src/features/rewards/components/RewardOfferPanel.vue).
- [Tests du carnet](../../apps/game-client/src/shared/components/CarnetDialog.test.ts), [tests des contrôles](../../apps/game-client/src/pages/RunPage.controls.test.ts), [tests du plateau](../../apps/game-client/src/features/infinite-way/InfiniteWayRunBoard.test.ts).

## Préparation et lecture de la carte

L’écran **Au seuil du Palais** propose **Reprendre** et **Nouvelle traversée**. En exploration, le survol ou le focus montre toujours le chemin et ses suites immédiates, sans ancien panneau de risque ni mode de ciblage de Lanterne. Le Carnet reste accessible depuis la carte.
