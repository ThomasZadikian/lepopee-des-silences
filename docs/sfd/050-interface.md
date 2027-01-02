# SFD-050 · Menus et Carnet du Pèlerin

## Menus d’exploration du client natif Godot

Le Carnet s’ouvre sur les membres présents, sauf lorsqu’une notification propose d’investir un nouveau point. Sélectionner un portrait ouvre la fiche détaillée. Le journal des quêtes, les découvertes, les notes des compagnons et les pistes disponibles gardent la présentation en double page. Les archives regroupent les découvertes et les notes des compagnons. Les pistes sont directement accessibles dès le briefing du laboratoire. La pause conserve la scène visible, présente l’objectif suivi obtenu auprès de `QuestTracking` et garde les actions de session de la scène, dont la sauvegarde. Elle ne modifie aucun objectif.

- **Équipement.** L’emplacement sélectionné reste visible quand on change de personnage avec Q ou E. Avant la tenue d’explorateur, la vieille bague dispose de son emplacement. Une fois les équipements disponibles, les dix emplacements restent à l’écran. Le choix d’une pièce présente les variations nettes et le porteur actuel. Un transfert ou une baisse effective de PV ou de PM demande confirmation. Annuler ne modifie aucune instance. Les exemplaires libres identiques sont regroupés à l’affichage.
- **Inventaire.** Le joueur choisit entre grille et liste, filtre les objets et les trie par catégorie, nom ou quantité. Ctrl + F ouvre la recherche. Le raccourci de favori est affiché et tient compte des touches déjà attribuées. Les favoris sont des clés de définition enregistrées dans les préférences locales, communes aux parties sur cet appareil. Ils n’ajoutent aucun objet au sac. Le retour depuis une comparaison préserve le filtre, la recherche et la sélection.
- **Soins.** L’herbe médicinale, l’herbe de mana et la pomme ciblent un membre vivant du groupe présent. L’action sur la ligne de l’allié consomme un seul exemplaire si le soin affiché est utile. La pierre verte traite ensemble les membres présents et vivants après la leçon des Arts. Les objets de combat et de quête conservent leurs restrictions.
- **Talents et Arts.** La progression et les choix viennent de `JourneyExperience.PlanTalents`. Le brouillon appartient au personnage courant et seule la validation l’applique. Changer de fiche abandonne le brouillon. Le registre des Arts indique les deux usages, leur coût et les ressources du personnage. Le verrou narratif et les actions contextuelles sont conservés.
- **Boutiques.** Le stock, les prix et les restrictions de port viennent du catalogue existant. La fiche de la marchandise affiche les effets par allié, la quantité possédée et le solde après l’achat envisagé. Le joueur choisit la quantité. L’achat ajoute les objets au sac sans les équiper. Une arme personnelle dont le destinataire est absent reste achetable et signale cette absence.

### Contrats et vérification

Le client partage `ExpeditionUi` pour la présentation, `NativeEquipmentPreview` pour les projections et `NativeFieldItems` pour la récupération. Le comparateur réutilise le calcul d’équipement et les statistiques de base. Le soin lit les définitions de `RunItem` et reçoit le groupe fourni par la scène. Les marchands réemploient `CanPurchase` et `TryPurchase`, y compris l’annulation du débit et des ajouts si la sauvegarde échoue. Le format de la sauvegarde de campagne reste inchangé.

La vérification `--experience-smoke` inclut `NOTEBOOK_ACTIONS_OK`. Elle utilise des données de test isolées et actionne les boutons de pause, soin, achat multiple, comparaison, annulation et transfert. Les parcours du camp, du temple, de l’hôtel et de la ville exercent aussi les écrans dans leurs scènes respectives. Voir [Équipement et échoppes](../reference/noooluth-equipment.md).

> Les sections historiques qui suivent font référence à l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

## Nocturne IV

Le décor reste visible en exploration. Les portraits, la pièce, son humeur, l’objectif et l’action contextuelle occupent les bords. Réutiliser les icônes, cadres, masques et variables de src/ui/nocturne. Garder les libellés accessibles indépendamment de la couleur et de l’ornement.

> **État de la branche :** le lanceur local ouvre la boucle du Hall. Avec le Catalogue vide en configuration brouillon, les traversées restent suspendues. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** interface Web PC des menus, références, superpositions et décision en combat. Le design validé du carnet découle de la maquette 02 ; ses fonctions proviennent des écrans raccordés, pas des exemples illustratifs.

## Avant la traversée

L’accueil **Le tome des silences - Infinite way** reprend les lavis Nocturne IV sur la façade originale de la cinématique d’arrivée, avant composition des personnages. Les écrans d’accueil et de traversée partagent le titre officiel sans sous-titres de présentation. **Découvrir Le Palais** donne accès aux actions de création et de reprise d’une traversée normale tant que le prologue du mode Scénario n’est pas raccordé. **Infinity Way** est désactivé et marqué « En construction ». Ouvrir le sous-menu ou revenir à l’accueil ne crée, ne charge ni n’abandonne une traversée. Le choix du personnage, l’aide et la session restent accessibles. Aucun contrat moteur ni type de sauvegarde ne change.

Après connexion, le lancement affiche directement cet écran titre, même sans incarnation sélectionnée. Pour commencer ou reprendre, **Découvrir Le Palais** demande de choisir ou de créer un Porteur si nécessaire, puis ouvre directement le sous-menu de traversée. Sans incarnation, l’écran titre ne consulte pas les traversées du compte.

**Noctis Memoria** tourne en boucle à faible volume sur l’accueil et son sous-menu. Un bouton Musique permet de lancer la lecture si le navigateur bloque le démarrage automatique, ou de la couper. La préférence est enregistrée localement. Le thème s’arrête avant la cinématique d’ouverture et à la sortie du menu. Voir la [partition](../../Partition/README.md).

Le choix et la création du Porteur, le Seuil, sa confirmation de remplacement de traversée et les pages de préparation du personnage reprennent la palette Nocturne des menus en jeu. Le Seuil distingue clairement l’action disponible : démarrer sans traversée ouverte, ou reprendre quand une sauvegarde est disponible. L’habillage ne remplace ni les règles de compte, ni la confirmation avant abandon, ni la cinématique d’ouverture. Les écrans d’authentification ne font pas partie de cette passe.

Le titre du Porteur reste celui de sa classe. À l’affichage, il porte le prénom choisi par le joueur suivi de **Hisore**. Les trois autres protagonistes sont **Hizumi Mastore**, **Satyr Omoncul** et **Mina Omoncul**. La sélection, le groupe, les portraits de dialogue et les fiches de combat conservent leurs identifiants historiques ; les sauvegardes et les règles de départage ne sont pas modifiées.

## Parcours et hiérarchie des menus

Le groupe reste visible pendant la marche. Cliquer sur un portrait ouvre la fiche correspondante. Observer réunit les interactions et les destinations proposées par la scène. Les flèches permettent aussi de marcher. Lorsque WebGL est indisponible, la vue textuelle conserve les actions accessibles par ces commandes.

| Surface | Rôle |
| --- | --- |
| Seuil | Créer, reprendre, confirmer un abandon et préparer le personnage. |
| Humeur | Ouvrir l’Écho dès que la session et ses interactions sont prêtes. |
| Objectif | Consulter la suite du récit sans superposer un dialogue obligatoire. |
| Carnet | Feuilleter les chapitres sans déplacer le groupe. |
| Pause | Reprendre, gérer la session ou revenir au Seuil. |
| Comptoir | Approcher la carriole, consulter les offres et régler les achats. |
| Combat | Conserver les cibles en scène et le journal d’action. |
| Récompenses | Résoudre le choix en cours avant de reprendre la marche. |

## Repères dans l’arène

- L’ordre des tours se lit dans la frise horizontale en haut, avec le numéro de manche en dessous. Les techniques disposent d’un descriptif au-dessus des commandes. Le ciblage remplace le bandeau du groupe par la cible, la prévision et les commandes de confirmation. Les cibles alliées restent disponibles par portrait. La touche I permet de consulter les fiches ennemies. Le nom, le liseré et le fond teinté d’une technique reprennent son registre du Catalogue, y compris côté ennemi.
- Le journal de combat est en bas à droite. **Compteur de dégâts** et **Voir les dégâts** ouvrent le relevé en lecture seule. **Menu** rassemble Session, DevTools si autorisé et Animations. Les modificateurs de salle restent séparés. Le bouton Historique des dialogues n’est pas affiché en combat.
- Aucun badge de niveau dans les cadres du terrain ou du groupe. Les dossiers détaillés conservent le niveau réellement fourni par le moteur. La rareté colore le nom de l’ennemi sans étiquette visuelle à côté : gris, vert, bleu, violet, orange ou arc-en-ciel. Le Chromatique garde son nom arc-en-ciel, sans halo autour de la figurine.
- Dans le client Godot, « Se déplacer » (D) affiche temporairement Arrière, Milieu et Avant dans l’ordre du terrain. Le sélecteur démarre sur le rang actuel. Les flèches gauche et droite ou la souris déplacent le repère vers la position projetée dans la formation. Les destinations interdites restent grisées. Entrée ou Confirmer dépense une action sur une destination autorisée. Échap ou le clic droit annule sans déplacer le héros. Hors sélection, aucun quadrillage ni libellé de rang permanent. Les rangs restent une règle du moteur ; leurs noms ne sont nécessaires qu’en choisissant la destination d’un déplacement ou en décrivant un effet. Le marquage au sol du Sceau et les repères des cibles réelles sont distincts et restent visibles.
- À la résolution d’un K.O., la figurine et l’ombre de l’unité disparaissent du terrain ; le cadre ennemi est retiré. Le portrait allié reste en bas avec **K.O.** Lorsqu’une technique autorise une réanimation, ce portrait devient la cible, et la figurine revient quand les PV repassent au-dessus de zéro. Les impacts et le journal restent attribués à l’unité.
- Un renfort annoncé par le moteur affiche au centre un cartouche temporaire, sans bloquer la scène. Pour ce boss : **Le mannequin invoque un allié**. Le cartouche se ferme à la fin de l’invocation, y compris sans animations.

## Menus de la traversée

Observer présente les repères de la salle. Le carnet rassemble groupe, équipement, talents, besace, lois, relations, journal et atlas. Les modifications d’équipement et de talents doivent se refléter après rechargement. La pause donne accès au compte et au retour au Seuil.

## Carnet · Découvertes (client natif)

Le journal de terrain ne montre que les suites effectivement remarquées. À gauche, liste consultable des entrées observées, leur lieu et leur état ; à droite, texte des indices réellement relevés. Aucun événement inconnu, compteur par pièce, itinéraire imposé ou révélation de la solution. Le journal est distinct du suivi de quête principal.

Le sceau doré « Résolue » est apposé seulement à la résolution de l'ensemble de la suite, jamais à la simple lecture d'un indice ni lors d'un refus réversible. Le résultat apparaît alors et reste consigné, même si le bénéfice est consommé. La prière du vestibule est la première entrée ; la lecture de la stèle la révèle, la prière acceptée et enregistrée la résout. Le journal est une projection des états sauvegardés du scénario, non une seconde source de progression. Ajouter les futures découvertes au registre commun et leurs états à leur scénario respectif. Après une respiration d’une seconde sans contrôle joueur, la première lecture de la stèle déclenche une courte aide dans le cadre commun, avec ouverture directe du chapitre Découvertes. Les relectures ne répètent pas cette présentation. À la fin de la prière facultative, après le message de bénédiction, une respiration identique précède la seconde aide qui explique le sceau et ouvre le résultat dans le Carnet. La progression principale demeure libre ; ignorer la stèle ne déclenche aucun tutoriel.

## Conversations natives · cadre de référence du Camp

- Le Camp, la Clairière, le Temple et les répliques scénarisées de combat utilisent le même cadre peint translucide avec filet de laiton, titre Cormorant, texte ivoire et portrait du locuteur lorsqu’il existe. Les interactions narratives sans portrait conservent le même cadre, sans portrait inventé.
- Paginer les répliques sur trois lignes au maximum. Le premier clic ou appui pendant l’écriture révèle la page ; le suivant poursuit. Les choix ne deviennent actifs qu’après lecture complète. Le mode mouvement réduit affiche le texte immédiatement. Les décisions et leurs conséquences restent sous contrôle du scénario.
- Les nouvelles cartes réutilisent `NativeUi.DrawConversation` et, pour les réponses interactives, `NativeConversationOverlay` et `NativeDialogueButton`. Aucun panneau rectangulaire ad hoc ne doit remplacer ce cadre. Les aides pédagogiques, fiches et menus restent distincts.

## L’Écho · dialogues du Palais (référence historique du client Web)

Cette section documente les comportements historiques ; la présentation native normative est celle du Camp ci-dessus.

- Le locuteur actif est nommé et présenté en pied à gauche dans un cartouche gris fumé aux angles doux. Une seule réplique précédente reste au-dessus, en retrait. La première réplique n’a ni encart précédent ni espace réservé.
- Le texte reste dans l’interface, jamais gravé dans la vidéo. Un identifiant stable de locuteur et une expression par réplique sélectionnent le portrait. Si l’expression n’a pas d’illustration, le portrait neutre du **même** locuteur reste ; si aucun portrait n’existe, on affiche le nom et le texte seuls.
- Les nouvelles répliques se dévoilent lettre par lettre. **Afficher la réplique** montre le texte entier sans passer à la suite ; **Continuer** avance l’échange. En combat, le bouton **Continuer** garde le même libellé : si le texte se dévoile encore, le premier appui affiche la réplique entière sans reprendre le combat. L’historique et la réplique précédente restent lisibles d’un coup. Le mode sans animations et la réduction des mouvements affichent le texte directement. Les lecteurs d’écran reçoivent la réplique entière, sans annonce lettre par lettre.
- En cinématique, les repères déclenchent un court échange ou une pensée. La vidéo reste en pause pendant la lecture, puis reprend sans sauter de plan. Les répliques de test affichent littéralement `PLACEHOLDER` dans l’ouverture, le passage entre pièces et les neuf échanges du Repos, qui partagent désormais un seul film. Échap passe la cinématique. Si le média est indisponible, toute réplique non lue peut s’afficher sur fond fixe ; la progression reste indépendante du lecteur.
- Les dialogues de PNJ en exploration réutilisent L’Écho et conservent leurs choix et conséquences. L’onglet **Discuter** du Comptoir reprend le cartouche sans dupliquer le portrait en pied déjà à gauche ; achats et ventes sont inchangés. En combat, l’Écho important apparaît au centre dans une grande boîte, sur un voile sombre. Il suspend la lecture des actions et bloque les commandes de combat sans délai limite. Seul **Continuer** reprend la lecture ; Échap et les clics à l’extérieur ne le ferment pas. Le Majordome dit **« Bienvenu chez moi ! »** à son premier tour, après l’introduction, la rareté et le portrait de tour ; jamais à la reprise. Une réplique liée à une action arrive au moment de cette action, sans recouvrir les présentations. **« Venez m’aider, mes amis ! »** accompagne chaque appel confirmé de renforts, une seule fois par invocation même s’il fait apparaître deux unités.

- **Historique** relit les répliques déjà présentées et les réponses effectivement choisies, avec le nom, le portrait et l’expression disponibles, dans l’ordre et par scène. Il est accessible en exploration et dans les cinématiques qui le proposent. Les répliques de combat restent dans le relevé de la traversée, mais aucun bouton Historique n’est affiché dans l’arène. En cinématique, la vidéo reste en pause jusqu’à la fin de l’échange. Les répliques sautées ne sont pas ajoutées. L’historique est propre à la traversée et à la session de cet onglet : il survit au rechargement, sans être synchronisé avec le compte.

Sources : [composant partagé](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/dialogue/PalaceDialogue.vue), [sélection des portraits](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/dialogue/palaceDialogue.ts), [repères et textes de test](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/runs/components/cinematicDialogue.ts).

## Vérification fonctionnelle

Démarrer une partie normale, marcher puis revenir sur ses pas. Recharger et contrôler la position. Ouvrir puis fermer le carnet sans lancer de déplacement. Vérifier le refus d’une révision périmée, le verrouillage pendant un combat et la reprise au Palier après le passage du Hall. Vérifier qu’une ancienne URL de déplacement renvoie 404.

Voir [le carnet](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/ui/nocturne/SpatialCarnet.vue) et [la scène](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/pages/HallSpatialPreviewPage.vue).

## Exploration native et retours de scène

La vue d’ensemble est fixe en exploration libre ; le joueur ne peut plus changer de zoom par V ni utiliser un rapprochement pour découvrir les objets. Les cadrages scénarisés sont conservés. Les cinq trouvailles du Camp ne deviennent visibles et accessibles que dans le halo « À travers le voile », une fois introduit dans le scénario. La portée suit les pieds du Porteur : cercle en perspective sur le sol, halo doré diffus sous les décors, couleurs légèrement atténuées à l’extérieur. Entrer dans la portée rend les objets visibles et cliquables ; en sortir les masque et annule leur sélection éventuelle. Rayon logique identique au rendu, indépendant de la caméra. L’activation est locale à la carte ; aucune consommation hors combat.

La Clairière, le Camp et le Vestibule forment un parcours réversible par leurs passages physiques. Le joueur conserve ses compagnons recrutés, ses ressources, ses indices, ses récompenses et ses capacités apprises ; les interactions uniques ne se rejouent pas. Le Camp reste verrouillé vers le Temple avant la validation du rapport de Basile. Une ancienne sauvegarde se rouvre en vue intégrale. Le Hall et le Palier restent hors du parcours.

### Interface commune du prologue natif

Toute nouvelle carte jouable utilise les composants peints de `NativeUi` : titre « Le Tome des Silences » et nom du lieu en haut à gauche, objectif principal en bas à droite, boutons Carnet/Arts/Menu aux mêmes emplacements, bulles d’interaction et notifications en lavis d’encre aux filets dorés. Aucun cartouche rectangulaire propre à une carte ; pas de bandeau permanent de commandes après le tutoriel, ni de bouton global pour rejoindre une sortie. Les passages s’utilisent en approchant physiquement du seuil, ou via les interactions contextuelles existantes. Les états désactivé, survol et focus suivent la même charte. Les cadres de dialogue communs et le Carnet en double page conservent leurs mises en page dédiées. Les laboratoires de rendu Hall/Palier ne sont pas des cartes jouables du scénario.

## Exploration libre et lavis Nocturne

Un clic au sol envoie le groupe vers une destination. Le maintien renouvelle le point sous le curseur. Sur les cartes peintes du Hall et du Palier, l’angle est fixe. La rotation du décor reste propre au laboratoire. Double clic ou Maj pour courir, flèches ou ZQSD / WASD pour marcher selon la caméra, E pour l’action contextuelle et Espace, Échap ou clic droit pour arrêter la marche. La caméra commence en suivi rapproché. **V** ou « Vue d’ensemble » bascule sur la carte entière sans tourner la caméra ni demander de déplacement.

Cliquer un élément du décor sélectionne le site et lance son approche. Le joueur confirme séparément tout achat, repos, choix ou duel. Observer regroupe les lieux par proximité et par fonction. Les caches apparaissent dans la liste à quatre unités de décor. Maintenir Tab fait apparaître les repères sans bloquer la navigation au clavier. L’objectif du passage localise la porte pendant 3,2 secondes. Un halo jaune indique les personnages interactifs. Les habitants qui parlent au passage restent sans halo. Les autres objectifs ouvrent l’Atlas.

Les lavis utilisent le fichier vectoriel partagé `lavis.svg`. Le milieu dense protège le contraste et les extrémités irrégulières s’effacent dans le décor. Les filets d’or restent secondaires. Les transitions du panneau Observer agissent sur l’opacité et la translation sans modifier les dimensions du rendu 3D. Respecter la préférence de réduction des animations et préserver les zones de clic au clavier et au pointeur.

## Carnet en double page

L’accueil, le Camp et le Temple ouvrent le [Carnet des explorateurs](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/camp/ExplorerNotebook.vue) sur les statistiques du profil. Le feuillet de gauche porte le sélecteur et la silhouette du personnage. Celui de droite donne ses réserves maximales, ses caractéristiques et leurs explications. Équipe rassemble les personnages du profil. Équipement affiche leurs objets équipés en lecture seule. La sélection est locale, sans recrutement, modification de sauvegarde ou consultation d’une traversée précédente. Le bouton Menu reste indépendant.

Dans le Palais, [le Carnet de la traversée](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/ui/nocturne/SpatialCarnet.vue) conserve ses neuf chapitres, les ressources courantes, les changements d’équipement et les brouillons de talents. Les deux carnets partagent [la reliure](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/ui/nocturne/TomeDialog.vue) et [le papier](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/ui/nocturne/folio.css). Les flèches dans la navigation changent de chapitre. Échap ou la croix referme le livre puis rend le focus au bouton d’origine.

La couverture pivote autour du pli central. Le changement de chapitre tourne un feuillet dans le sens de navigation. Un nouveau geste remplace l’animation en cours. Les deux faces peintes sont décoratives et ne dupliquent aucun formulaire. Les effets respectent la réduction des mouvements du navigateur et la désactivation des animations dans le jeu. Aucun calcul de caméra, de déplacement ou de texture de la carte ne dépend du feuilletage.

### Rubriques Arts et Talents

La barre d’actions de combat et le Carnet séparent les Talents existants des Arts personnels. Le Camp et le Temple offrent un bouton Arts ouvrant le registre du personnage choisi. Le registre présente les quatre Arts individuels avec leur description d’exploration ; leurs effets de combat et leurs interactions de carte ne sont pas encore raccordés. Les habitants du Palais ne bénéficient pas de cette catégorie. Les données d’origine et d’appartenance sont déterminées par les identifiants canoniques, pas par l’apparence ou les dégâts magiques. Le bouton et l’onglet Arts restent grisés et inaccessibles avant leur déblocage introduit par le scénario. Un raccourci rapide en exploration est prévu, sans implémentation anticipée.

## Horizon — allègement du combat (2 janvier 2027, candidate)

Les fiches de combat, d’états et de rapports utilisent un même panneau d’encre translucide, dans le CanvasLayer modal qui continue de bloquer les commandes d’arrière-plan. Le contenu court adapte la hauteur ; les dossiers longs et les tutoriels conservent leur défilement. Le mode contraste rétablit un fond opaque. Le bandeau de tour montre le portrait complet du combattant, allié ou ennemi, pendant 1,02 s (0,55 s en mouvements réduits). Le rang de l’acteur se distingue par la ligne lumineuse et la ligne de groupe, sans cercle d’acteur ; les repères de ciblage et de mécanique de sceau restent distincts. L’intention ennemi générique n’affiche plus de fenêtre, seul l’avertissement de sceau ayant une conséquence tactique est conservé. La fiche de ciblage s’ajuste aux lignes réellement affichées, conserve la formule de magnitude, le choix direct et le bouton Retour ancré en bas.

La retouche suivante affine le bandeau de tour (62 pixels de design Full HD) avec l’art entier qui dépasse volontairement en haut et en bas, sans modifier la durée. Les fiches regroupent les champs courts sur une seule ligne, y compris les affinités, les statistiques et l’XP de base ; les valeurs longues restent repliables, sans titre superflu au-dessus des ennemis cliquables. Les suggestions de raccourcis utilisent la même petite typographie (12 unités logiques) dans le combat, le carnet, les dialogues et les autres menus, sans réduire la zone de clic.
