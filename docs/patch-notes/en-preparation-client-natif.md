# Infinite Way : le prologue passe à l’exécutable Windows

## Pour jouer

- Le prologue se lance depuis `InfiniteWay.exe`, sans navigateur, serveur web, Docker ni SDK .NET à installer.
- Le titre, sa façade et la musique *Noctis Memoria* sont repris. **Découvrir Le Palais** permet de poursuivre du Camp au vestibule du Temple. Le mode Infinity Way reste en construction.
- Le Camp et le Temple reprennent les fenêtres de dialogue Nocturne et leurs bulles d’interaction. Le Carnet des explorateurs en double page présente les membres déjà recrutés.
- La sauvegarde locale reprend le prologue dans la bonne carte, avec le nom du Porteur et l’état du Temple. L’ancienne sauvegarde native du Camp est reprise en lecture sans être écrasée ; les données web restent intactes.

## Livraison

- Le lanceur de jeu et le pipeline de livraison de cette branche ciblent le ZIP Windows x64. La livraison automatique des images web est retirée de cette branche ; aucune instance existante ni sauvegarde de compte n’est arrêtée ou effacée par ces changements.
- Le Hall et le Palier, leurs ressources et leurs ateliers restent hors du parcours du prologue. Aucun embranchement ne les raccorde à la sortie du Temple.
- Les combats d’entraînement sont des ateliers du vrai moteur tactique. La progression du Palais, les techniques et combats scénarisés, les comptes et les sauvegardes historiques web ne sont pas déclarés migrés dans ce jalon.

## Retrait du client web

- Le client Vue, son lanceur, son image de conteneur et ses vérifications navigateur ne font plus partie de cette branche.
- Géométrie, illustrations, planches et médias réutilisables conservés hors du client web, sans les réintroduire dans le parcours du prologue.
- Les services, migrations, données de comptes historiques et volumes restent intacts. Un retrait du code n’arrête aucun déploiement.

## Prologue · aperçu isolé de la clairière

- La clairière retrouve sa voûte peinte et la trouée du matin à droite. Deux branches de chêne encadrent la recherche. La caméra suit le Porteur en plan large et accompagne le regard vers le loup après le zoom. Les 17 groupes associent le sous-bois à 43 placements dont les deux grands arbres indépendants, les plantes médicinales et le feuillage de premier plan.
- Cinématique temps réel : fondu lent, parcours de recherche à travers la clairière, silences et regards dans les différentes directions, cinq dialogues à validation manuelle (dont « Je crois me souvenir que c’était par ici. » avant le zoom), découverte avec icône d’herbe transparente, cueillette, confrontation et attaque. Une demande de combat est émise à la fin, une seule fois. La mise en scène laisse le temps de lire la blessure du loup avant le bond.
- Huit poses de marche du loup, déclenchées selon la distance parcourue. À l’arrêt, il protège sa patte avant de montrer les crocs au grondement. Deux poses distinctes accompagnent le repli et le bond.
- La lumière de la lanterne suit le Porteur. Les ombres restent au sol pendant les sauts. La poussière dans les rayons se raréfie pendant le face-à-face. Un frémissement de fougère annonce le loup et une projection de terre marque son bond. Ajouter `--reduced-motion` aux arguments de l’aperçu pour figer l’ambiance et désactiver particules et parallaxe. Voir [le guide de réemploi](../reference/clairiere-ambiance.md).
- Cet aperçu ne modifie pas encore le parcours Titre → Camp → Temple, les sauvegardes, ni les mécaniques des combats. Le bond ouvre la scène de combat commune. Le Porteur utilise sa fiche de départ. Le loup reste provisoire. Le ciblage, les changements de rang, la garde, le passage de tour et le journal sont disponibles. Aucune récompense, sauvegarde ou progression de campagne.
- Combat de profil Godot. Reprise des rangs et dimensions du client web, portraits, initiative, fiches, menus, atlas peints et bilan des dégâts. Le combat de la clairière et les entraînements utilisent les commandes du Game Engine. Le raccord des traversées persistantes du Palais reste à valider.
- Lancement dans Godot .NET : `-- --clearing-intro-preview` ; contrôle automatisé `-- --clearing-intro-smoke`. Le mode `-- --clearing-intro-autoplay` joue les dialogues et le duel automatiquement. Ajouter `--clearing-wide` pour voir la recherche à 1×.

## Raccords combat et reprise de campagne

- Relecture des états autoritaires pendant le combat, répartition des rangs jusqu'à leur appui, renforts et disparition des unités K.O. Restauration des fonds de combat historiques, sceaux et extinction des appliques, variantes d'atlas et cadences du système existant.
- Le replay de Réécriture infinie conserve les dialogues, l'ordre des événements, la position de Him’Lit et le verdict de défaite scénarisée, sans exposer ses statistiques. Aucun passage du prologue au Hall ou au Palier.
- Session de campagne native transactionnelle : reprise du combat au même tour, sélection réelle du butin via l'interface, sauvegarde des événements de crédit et prévention des doubles attributions. Les tests utilisent des fixtures locales ; aucune récompense n'est attribuée au compte réel, ni au loup tant que ses règles de rencontre ne sont pas validées.
- Contrôles supplémentaires de la projection, des états, des atlas et du dialogue scripté, ainsi que du résultat et de la sauvegarde de campagne. Le lanceur Windows contrôlera les marqueurs de ces scènes dans le paquet exporté.

### Perfectionnement de la fidélité SideBattle
- Reprise de la présentation du client historique : portraits circulaires, portrait en pied lors de l’annonce, initiative compacte, bandeau d’équipe, PV et mana, garde en surimpression jaune proportionnelle, noms de rareté, cadres ennemis en dégradé sans bordure.
- Dock unique centré, choix de cible sur la scène, prévisualisation au survol, non-réintroduction de l'action Garde dans le menu, couleurs des techniques et commandes de clavier conservées. Les actions autorisées sont toujours celles du domaine C#.
- Les portraits historiques du Hall et du Palier sont réutilisés ; aucune nouvelle illustration ni liaison de campagne. Cette révision rapproche le HUD de la référence web, sans certifier encore la parité visuelle des chorégraphies, du dossier détaillé et des menus ennemis.
- Les décisions ennemies rejouent désormais la phase de menu, de lecture des alternatives et de confirmation selon les cadences historiques, avant tout impact.
- Restitution des 13 charsets historiques de combat du Hall et du Palier (208 poses, fichiers WebP originaux) : attente, garde, attaque, recul, révérence et réception d'impact. Chaque cellule garde son ancre aux pieds et son échelle projetée ; filtrage pixel net. Les portraits restent illustrés. Le loup utilise les poses de la clairière déjà livrées par Astra, miroir côté ennemi. Le Tome conserve son animation séparée.
- Atelier de comparaison visuelle isolé `charset-reference-hall` : quatre héros, trois ennemis du Hall, mêmes charsets et décor que les captures de référence. Les commandes et le ciblage sont exercés par le moteur de combat réel, sans modifier la campagne ni ses fiches.
- Ciblage : survol doré selon la silhouette, halo pulsant rouge (ennemi) ou vert (allié) sur chaque cible légale, simultané au focus doré. Pas de cadre ni de modification des règles ou zones de ciblage ; effet désactivé pendant replay et dialogues.

### Système de combat unique
- SideBattle est officiellement la seule présentation de combat ; TacticalCombat reste la simulation C# commune. Une fabrique native unique assure les entrées clairière, entraînement et session persistante. L’ancienne scène intermédiaire de la clairière et le choix d'une scène de combat exportée sont retirés. Les deux transports natifs partagent le même routage de commandes et le même registre d’IA, sans toucher à la résolution de récompenses.
- Documentation normative et garde-fou de test : aucune salle ne peut substituer un atelier jetable à un combat de campagne. Le Palais reste non raccordé au récit ; aucun nouveau contenu ni rééquilibrage n’est introduit.
- Suppression des cercles et disques tactiques au sol : l’initiative reste indiquée sur les portraits, la cible annoncée par l’ennemi est signalée par un halo rouge sur sa silhouette avant l’impact. Seules des ombres diffuses d’ancrage subsistent. Le mode de capture automatique met en évidence la cible réelle en or et laisse apparaître une pulsation complète avant confirmation, sans ralentir les commandes du joueur.

### Tutoriel de combat · Perce-nuit
- Le loup introduit l'attaque classique au premier tour, puis Techniques et Perce-nuit au deuxième. Les choix sont guidés, les cibles gardent leurs halos, les autres actions sont temporairement indisponibles.
- Perce-nuit remplace Contre-garde comme talent inné du Porteur dans les nouveaux combats de campagne. Coup magique monocible, soin de 50 % des PV effectivement retirés, sans dépasser les PV maximum : puissance 18 / coût 8 PM provisoires. Effet de flamme et soin distincts raccordés aux impacts confirmés. Les anciennes branches de talents sont préservées jusqu'à leur refonte.

- Tutoriel étendu à quatre étapes : commandes mises en lumière, garde initiale de 20 points du loup, fenêtre explicative déclenchée par l'absorption, transfert de l'Herbe médicinale récoltée (20 PV, consommable), puis vrai état Analysé et dossier guidé ligne par ligne au quatrième tour. Son talent inné Morsure est visible dans la fiche. Le combat ne peut plus se terminer pendant les deux premières attaques.

- Restitution de la fiche de combat historique : véritable panneau latéral défilant, portrait et ressources en grille, section talents actifs avec ouverture de l'Atlas des Veilles, profil, affinités et techniques. Le quatrième exercice s'appuie directement sur cette interface et l'Atlas, plutôt que sur un panneau de texte de démonstration ; aucun second système d'analyse n'est introduit.

- Quatrième exercice enrichi : chaque champ de la fiche est expliqué individuellement (valeurs réelles, rareté, niveau, charge, statistiques, affinités et techniques). L'Atlas présente le talent inné, l'effet concret de Morsure et les anneaux/bonus de progression avec des validations séparées et surbrillance. Aucun changement de règles de résolution.
- Intitulés simplifiés : la fiche ne porte que le nom du combattant, le tutoriel emploie « L’analyse » et l’Atlas affiche « Retour à la fiche ».

- Deux derniers exercices : après L’analyse au quatrième tour, recul obligatoire du Porteur puis du loup vers l’Arrière par deux véritables commandes de mouvement. Au cinquième tour, Attaque indique « Hors de portée » ; Perce-nuit reste ciblable selon les règles de portée magiques existantes et remporte le duel sans attaque factice ni modification des formules. Le loup blessé commence à 60/100 PV et 20 points de garde pour survivre aux premiers exercices puis succomber au dernier sort. Le script de repli ne concerne que cette rencontre de tutoriel.

### Prologue · retour au camp
- La nouvelle traversée débute dans la clairière, avec la cinématique et les six exercices du duel. Après la victoire, fondu de retour à la position de fin de rencontre, répliques du Porteur, regard dans les quatre directions, aide aux déplacements et aux interactions à validation manuelle, puis exploration libre sur le même décor aquarelle. Herbe récoltée, loup vaincu, aucun deuxième combat.
- Chemins jouables au clic ou au clavier, obstacles et limites de la peinture respectés, caméra V. Le passage oriental est accessible en marchant : il débouche par fondu à l’entrée ouest existante du Camp, près d’Anselme, sans repasser par le titre. Le Camp conserve son objectif initial, ses PNJ et ses recrutements ; le premier checkpoint de la nouvelle traversée est enregistré à l’arrivée au Camp. Les anciennes reprises Camp/Temple restent compatibles ; le Hall et le Palier restent hors parcours.

- À la première arrivée au Camp par l’Ouest, un plan de jeu d’environ huit secondes présente la carte : fondu, recul en vue d’ensemble plus progressif, retour au Porteur et marche plus longue sur le chemin praticable. Anselme s’avance avec ses poses existantes, interpelle le Porteur qui se retourne avant le dialogue. Son interaction suit sa nouvelle position, sans téléportation après la scène. Aucun film ni décor supplémentaire ; interface masquée, commandes bloquées, mouvements des habitants et profondeur conservés. En mouvement réduit, la caméra reste en vue entière. La vue d’ensemble est rétablie pour la leçon sur les objectifs.

- Anselme interrompt le Porteur avec son prénom et son portrait. Deux fenêtres pédagogiques à validation manuelle mettent en évidence le suivi principal en bas à droite, puis la notification « Mise à jour du suivi de quête principal » en haut à droite et le nouvel objectif « Allez voir le maître d’œuvre Basile ». Les surbrillances restent actives jusqu’à validation ; le déplacement, la caméra et le Carnet sont suspendus. Une reprise avant la fin rejoue l’accueil, une reprise après validation conserve l’objectif sans répéter le tutoriel. Les dialogues et l’ordre de recrutement existants restent inchangés.

- Cinq trouvailles uniques dans le Camp, révélées seulement en vue rapprochée : les deux cristaux dorés donnent chacun une Babiole du camp (commune, sans effet, pas de prix de vente) ; trois Herbes médicinales (communes, soin 20 PV, pas de prix de vente) sont placées au bord des chemins. Le clic approche et ramasse, E fonctionne à proximité. Les objets disparaissent définitivement après acquisition, même après utilisation ou reprise. Le Carnet des explorateurs reçoit un chapitre Inventaire : quantités, rareté, effet et soin du Porteur à partir des PV réels du duel, plafonné à sa vitalité maximale. L’inventaire et les PV/PM du prologue sont sauvegardés et conservés vers le Temple ; aucune économie ni récompense de compte n’est ajoutée.

### Figurines HD-2D · normalisation
- Nouvelle référence unique de sprites pixel art compact, dans le style du Porteur A affiné : quatre héros en exploration, cinq habitants du Camp, le loup et 33 atlas de combat dédiés (héros, ennemis historiques, entraînements), plus trois poses propres au Tome Ouvert. Les sprites d'exploration des héros contiennent huit dessins de marche par direction avec deux indices de maintien. Proportions, appuis et cadrage contrôlés ; portraits et illustrations des fiches préservés.
- Éclairage C appliqué aux personnages dans les scènes peintes et en combat, ombres froides et lumière dorée. L'arène C est plus ouverte ; la vue du Camp conserve les 205 placements et 16 couches existants. Aucun asset de décor n'a été remplacé. Les mécaniques, dialogues, rangs et tutoriels restent inchangés.
- Contrôles automatisés des atlas et des résidents, parcours natif, tutoriel et entraînement ; [référence de production](../reference/charsets-hd2d.md).

### Perce-nuit · effet peint dédié
- La technique innée du Porteur possède deux atlas transparents inédits (huit dessins distincts chacun, 192 × 192 pixels par cellule) : gerbe rouge-or orientée vers la cible depuis le verre de la lanterne et combustion de contact aux reflets bleu-cyan et vert émeraude. Les flammèches et lavis s'éteignent progressivement. Cinq sous-images fondues par dessin, précalculées au chargement du combat (65 images/s pour le vol et 70 pour l'impact), conservent les originaux peints et évitent les sauts de silhouette entre poses.
- La pointe lumineuse de la gerbe quitte la lanterne, monte en arc puis redescend vers l’ennemi ; l’atlas peint pivote selon la tangente de la courbe. En mouvement réduit, elle conserve le trajet direct. Elle atteint la cible au contact visuel dédié (0,740 s), synchronisé avec le rejeu de la résolution du combat. La combustion n'apparaît qu'après un impact confirmé, y compris sur la garde ; aucun effet de brûlure en cas d'esquive, de raté ou d'immunité. Le soin vert du lanceur reste conditionné aux PV réellement récupérés. Aucune modification du talent, des règles, des autres animations ou des décors.

- Morsure utilise l’effet de coup générique existant et le déplacement de mêlée standard, sans nouveau dessin de griffe ou pose spécifique de morsure. Le profil du loup, ses animations cinématiques et le tutoriel restent inchangés.

### Prologue · présentation native sans film embarqué
- Vérification du parcours réel depuis l’écran titre : la clairière, le duel, le retour et l’accueil du Camp sont des scènes Godot, pas des vidéos. Le chemin de l’atlas d’exploration du Porteur est partagé par les scènes. La vérification native échoue sur une vidéo précalculée dans les ressources actives, un lecteur vidéo dans les scènes du prologue, ou un atlas/décor d’introduction différent des ressources communes. Les cinq vidéos historiques du Palais restent des références de production hors de l’exécutable et ne sont pas réintroduites.

- Introduction : une seule herbe médicinale violette apparaît au sol. Retrait de la copie flottante qui la dédoublait et des deux placements inutilisés ; le point d’exclamation, la cueillette, la notification et le soin de 20 PV sont conservés. Les herbes récupérables du Camp restent inchangées.

### Prologue · conversations des compagnons
- Les rencontres scénarisées font l’objet d’un bref fondu noir, avec des déplacements de placement effectués seulement à écran opaque. Hizumi et le Porteur se font face ; au recrutement de Mina et Satyr, les quatre compagnons sont réunis en cercle, tournés vers le centre. La caméra cadre légèrement plus près, les acteurs réutilisent leurs véritables atlas, appuis, occlusions, ombres et éclairages du Camp. La scène reste jouée en direct.
- Dialogue de Mina et Satyr validé : neuf répliques, de « Mina et Satyr Rastre, je présume ? » à « Maintenant que nous sommes tous réunis… ». Les répliques d’approche anticipée et celles de Hizumi restent inchangées.
- Le passage à l’objectif suivant, la notification et la sauvegarde interviennent après la dernière réplique. Un fondu de sortie rétablit la vue d’exploration et le Porteur seul parmi les compagnons recrutés. Échap annule sans recruter, en restaurant l’appui et l’orientation précédents. Déplacement, caméra, Carnet et interactions sont suspendus durant la scène ; les trouvailles ne se révèlent pas au zoom de mise en scène.

- Suite validée de la conversation à quatre : cinq nouvelles répliques exposent la langue ancienne, la recherche des origines par le mécène et le danger de la chambre. Hizumi intervient et Mina s’interroge sur ce que les explorateurs y ont vu. Quatorze répliques validées au total ; la suite narrative reste à valider.

- Conversation de recrutement achevée : huit répliques validées supplémentaires (22 au total). Satyr évoque les archives du Conseil ; Hizumi questionne le risque et Mina choisit de suivre son frère. Le Porteur propose de retrouver Basile. Après le fondu de sortie, notification de recrutement, équipe complète dans le Carnet, objectif « Aller voir Basile », caméra habituelle et reprise effective des déplacements avec le Porteur seul.

- Dernier rapport de Basile : 14 répliques validées, à cinq voix. Le maître d’œuvre rejoint les quatre compagnons sur le chemin devant son poste avec sa pose entière existante ; il évoque ses deux amis revenus fous, donne le chemin vers le niveau inférieur et laisse les pièces latérales à l'initiative de l'équipe. Après validation, fondu de sortie, notification de mise à jour et objectif « Rejoindre la pièce au fond du temple ». Aucune marche automatique : le joueur reste libre au Camp et peut rejoindre le vestibule existant. Le même objectif principal persiste au Temple ; la stèle et la porte restent des actions contextuelles. Les salles inférieures et adjacentes restent à construire.

- Conformité au *Pèlerin* : Satyr et Mina portent désormais le nom **Omoncul** dans les dialogues, le Camp, le Carnet et les combats. Les identifiants historiques, sauvegardes, caractéristiques et talents sont inchangés. Cette décision remplace le nom Rastre précédemment affiché.

- Sceau stellaire validé : apparition progressive des deux arcs, puis extinction à la résolution de l’Art. Projeté sur le sol au pied du lanceur avant tous les sprites. Sa présence dépend de la catégorie Magic du véritable sort en cours, non de l’animation ni des dégâts reçus ; pas de sceau pour les attaques de base, objets, déplacements, effets périodiques ou conséquences automatiques. Mode mouvement réduit conservé. Aucun changement de règles ni de temps de combat.

- Arts et Talents : catégorie et entrée distinctes dans le combat et le Carnet, accès direct aux Arts au Camp et au Temple. Techniques renommées Talents sans changer leurs clés, effets ni règles ; tutoriel adapté. Le registre des Arts est vide et exclusivement réservé aux personnages originaires du monde du *Pèlerin*, sans attribution aux habitants du Palais.

- Les Arts restent grisés dans le Carnet, au Camp, au Temple et en combat jusqu’à leur introduction scénaristique. Aucun clic, raccourci ni ouverture directe ne permet de contourner ce verrou ; un seul Art par personnage est prévu, dont les usages restent à définir.

- Règles des Arts à venir : plusieurs Arts par personnage sont désormais possibles, utilisation de mana en combat, un usage partagé par personnage et par combat au départ, pas de réutilisation d’un même Art, utilisations hors combat illimitées. Contrat préparé sans attribuer ni débloquer d’Arts.


- Arts personnels : attribution initiale au Porteur (À travers le voile), à Hizumi (Apaisement, proposition), à Mina (Télékinésie) et à Satyr (Érudition), descriptions dans le Carnet et clés de capacités d'exploration. Verrou scénaristique intact ; aucun effet de combat ni nouvelle énigme n'est raccordé.


- Temple : remplacement du petit vestibule à porte verrouillée par l’atrium des arcades (2 400 × 1 350), ouvert sur un corridor en ruine. 16 groupes de rendu, 38 objets ancrés, 30 empreintes, éclairage, poussière, ombres et occlusions au pied ; stèle facultative et reprise compatible. Le passage s’arrête toujours au seuil du prototype. Aucun autre raccord scénaristique.

- Atrium : proportions des établis, jarres, caisses, instruments, cordes, stèle et autel recalées sur la silhouette réelle du Porteur. Collisions redimensionnées avec les objets ; la taille de la carte et les colonnes ne changent pas.


- Vestibule : première énigme facultative de la prêtresse. Inscription de Thomas, prière près de la statue, pose dédiée, lumière pulsée, aura chaleureuse et bénédiction unique sauvegardée. Le moteur divise par deux le premier dégât subi du prochain combat scénaristique ; aucune nouvelle rencontre raccordée ni modification de l'objectif principal. Les Arts restent verrouillés. Contrôles de sauvegarde et de résolution du premier impact ajoutés.

- Normalisation des conversations natives sur le cadre peint validé du Camp : Clairière, Vestibule et dialogues scénarisés de SideBattle partagent le rendu, la typographie, les portraits et la pagination de trois lignes. L’écriture progressive et la double validation sont uniformisées ; la cadence plus lente des cinématiques est préservée. Les choix sont intégrés au même cadre et restent inactifs avant la lecture complète. Contrôles de disposition et des validations ajoutés ; aucune modification des décors, récompenses ou règles de combat.

- Carnet Découvertes : journal de terrain des indices effectivement examinés, liste défilante et sélection, lieu, inscription et résultat. Sceau doré de résolution uniquement lorsque la suite est achevée ; persiste après usage de la bénédiction et reprise. Aucun compteur de complétion, révélation des événements inconnus ou modification du suivi principal. Première entrée : la prière de la prêtresse.

- La première énigme présente le journal en deux étapes : lecture initiale de la stèle, aide contextualisée et accès direct aux Découvertes ; puis après la bénédiction, explication du sceau et consultation du résultat. Relecture sans répétition, aucun tutoriel si le joueur contourne l’énigme. Tests de navigation et de verrouillage ajoutés.

- Respiration d’une seconde entre la fermeture du dialogue (stèle ou bénédiction) et l’aide Découvertes : le décor reste visible, les commandes restent verrouillées, puis le cadre commun revient. Contrôles de durée, de mouvement, de caméra et de Carnet.

- Exploration libre sans zoom manuel dans les trois cartes du prologue ; les cadrages du récit et les couches peintes sont préservés. Le Voile du Porteur révèle les cinq trouvailles du Camp avec désaturation et pulsation dorée ; collecte unique, aucun accès par zoom, introduction des Arts toujours verrouillée et sauvegardée.
- Passages physiques réversibles Clairière Est ↔ Camp Ouest et Camp Ruines ↔ Vestibule : reprise au bon point d’entrée, sans rejouer combat, dialogues de recrutement ni tutoriels. Progression et inventaire (y compris les acquisitions, journal et verrou des Arts) restent communs ; la Clairière peut être sauvegardée et reprise depuis le titre. Le seuil du prototype ne piège plus le joueur. Test du parcours réel aller-retour avec retour au titre et reprise de la Clairière, aucune liaison au Hall.

- À travers le voile : portée locale autour du Porteur, halo ocre-doré diffus inscrit dans le plan du sol sous les sprites et les accessoires. La zone suit ses appuis ; seuls les objets à portée sont rendus visibles et interactifs. Sortie de portée, désactivation et collecte masquent les cibles sans perdre les acquisitions. La désaturation est atténuée à l’extérieur ; progression des Arts toujours verrouillée. Tests de déplacement, bornes du halo et occultation.

- Interface d’exploration : Clairière, Camp et Vestibule réutilisent le même titre calligraphié, cartouche d’objectif, boutons peints Carnet/Arts/Menu et bulles contextuelles. Suppression des cadres rectangulaires spécifiques au Vestibule et des rappels permanents de déplacement ; retour au titre toujours accessible, Arts toujours verrouillés avant leur introduction. Les dialogues conservent leur cadre commun, les tutoriels et les décors leur fonctionnement. Contrôles de navigation communs ajoutés aux smoke tests.

- Vestibule : retrait du bouton permanent « Franchir le passage ». Le seuil reste franchissable à pied, par interaction E à proximité ou par clic sur le passage/la bulle locale. Aucun changement de déplacement souris ou clavier dans les autres cartes.

- Vestibule : petit foyer éteint (cendres, bois consumé, pierres), intégré aux couches existantes avec empreinte au sol, sans lumière de feu. Interaction locale facultative : court fondu, quatre compagnons disposés face au foyer, cadre de conversation commun, puis retour au Porteur seul. Aucun repos, récompense ou changement d'objectif ; répliques à écrire avec Thomas. Contrôles de collision, mise en scène, verrouillage des commandes et reprise ajoutés.

- Conversation du foyer : quatorze répliques et un temps de narration approuvés, avec portraits et pagination du cadre peint. Après la dernière réplique et le fondu de retour, les notes personnelles apprises sur le Porteur et Hizumi sont consignées dans le chapitre Compagnons du Carnet. Huit onglets recalés dans la reliure, sélection des protagonistes recrutés, portrait et notes défilantes, sans biographie révélée d’avance. Après une courte respiration, tutoriel unique ouvrant directement Compagnons ; provenance, sauvegarde, annulation et relecture sans doublon vérifiées. Aucun effet de repos, récompense ou changement de quête.

- Vestibule : arrivée présentée en jeu par un fondu et un travelling de 5,8 s vers les voûtes, avec dézoom jusqu'à la vue entière. Les commandes et le HUD sont suspendus ; la présentation ne se rejoue pas après un aller-retour ou une reprise. Le mode mouvement réduit limite la scène au fondu.

- Deux trouvailles cachées accessibles via l'Art « À travers le voile » après son déverrouillage scénaristique : crayon au voisinage des fouilles et pierre gravée bleue à l'est. Visuels aquarelle dédiés, halo local commun, collecte unique et notification. Le crayon ouvre une découverte facultative ; rapporté à Basile après son briefing, il est reconnu comme celui d'Alex, son ami devenu fou. À la fin du dialogue, remise unique de deux herbes médicinales et une pierre gravée rouge, sceau de résolution dans le journal ; annulation, retour et reprise sans duplication. Aucun changement de quête principale.

- Pierres gravées rouge et bleue : objets de combat ciblant un allié, consommation unique, respectivement +10 % d'attaque et -5 % de dégâts magiques reçus pendant trois tours complets du bénéficiaire. Les effets ne se cumulent pas avec leur propre copie ; la réutilisation renouvelle la durée. Effets effectifs via le moteur de combat, descriptions dans le Carnet, utilisation et persistance vérifiées. Pas de prix affiché, pas d'effet hors combat. Le crayon n'est pas utilisable en combat. Les Arts restent verrouillés en attendant leur introduction narrative.

- Proposition de deuxième carte du temple (galerie et annexe ouest) : nouvelle architecture peinte en T, entrée au sud, annexe contiguë sans transition, escalier descendant au nord-est. Carte de 2 400 × 1 350, 16 groupes de rendu, 22 accessoires ancrés, masques d’occlusion des murs issus du même atlas, lumières propres à la carte et navigation vérifiée depuis l’entrée vers les deux branches et retour. Aperçu autonome dans Godot (`TempleGallery.tscn`, `--gallery-smoke`, `--gallery-capture`) ; pas de raccordement scénaristique, d'événement ni de modification des sauvegardes avant validation.

- Proposition galerie affinée : mur maçonné en perspective séparant le couloir de l'annexe, unique arcade ouverte. Emprises de murs indépendantes du fond, passage praticable dans les deux sens ; fermeture du seuil dans la preuve de navigation sépare physiquement les deux zones. Masque du mur utilisant les coordonnées UV exactes du fond peint : les piliers et la voûte passent devant le Porteur pendant la traversée. Les 16 groupes et 22 accessoires sont conservés, sans transition ni nouveau raccordement scénaristique.

- Correction de profondeur de l'arcade : le masque unique est remplacé par trois plans issus de la même texture peinte, avec ancrages de profondeur indépendants (jambage éloigné, voûte, jambage proche). Le Porteur reste devant le pilier éloigné lorsque ses pieds sont devant celui-ci, puis passe derrière le pilier proche. Tests de recouvrement réel des deux côtés et de l'ouverture du passage ; le décor, les collisions et les 16 groupes sont conservés.

- Affinage du contour du jambage proche : la moulure saillante, son fût et son embase utilisent désormais le contour exact de la pierre peinte, sans trait rectiligne qui laissait le sprite chevaucher quelques pixels de maçonnerie. Les tests vérifient explicitement l'occultation du chapiteau et du fût ainsi que la transparence de l'ouverture. Aucune modification du fond, des ancrages de profondeur, de la navigation ou des collisions.

- Galerie validée par Thomas : raccord bidirectionnel natif depuis le seuil nord du vestibule vers l'entrée sud de la galerie. Passage à pied, interaction E ou clic contextuel ; retour au vestibule devant sa porte, sans boucle automatique, sans rejouer la présentation ou les événements. L'annexe ouest reste sur la même carte (arcade et trois profondeurs inchangées). L'escalier nord-est est une limite honnête tant que la salle inférieure n'existe pas.
- Sauvegarde/reprise de la galerie via le vrai menu d'accueil, Inventaire, Carnet, Arts et objectif principal conservés. Aura de la prêtresse réutilisée par le même composant et portée du Voile disponible une fois appris ; aucun nouveau déverrouillage ou objet ajouté. Les anciennes reprises marquées « Completed » au seuil du vestibule reviennent du côté vestibule sans changement de pièce automatique. Le test du parcours réel couvre désormais les deux sens, sauvegarde dans l'annexe puis reprise depuis le titre, retour au Camp/Clairière avec récompenses et découvertes inchangées.

- Galerie, annexe ouest : tableau du temple surplombant une immense forêt, aquarelle clair-obscur validée par Thomas, reprise sur la surface murale existante. Observation libre par E à proximité, clic sur la peinture ou bulle contextuelle : illustration agrandie, texte « Ce tableau semble représenter un temple assez ancien qui trône en haut d’une falaise. » dans le cadre commun, fermeture par validation ou Échap. Le joueur retrouve sa position et ses commandes ; observation répétable, aucun objet, entrée de quête, récompense ni modification de l'objectif. Le contrôle automatisé traverse l'arcade pour atteindre le tableau et vérifie l'ouverture, l'immobilité, la fermeture et la conservation de l'inventaire.

- Observation du tableau : remplacement du voile noir par un fort flou du décor en temps réel, sans atténuer sa palette. Le tableau et le cadre de texte restent nets ; la copie écran et le shader sont actifs seulement pendant l’observation. Le test vérifie leur activation et leur disparition à la fermeture.

- Tous les dialogues natifs : marge latérale du titre et du texte portée de 22 à 46 unités logiques, titre et corps un peu descendus, marge de pied de cadre harmonisée. Cadre, typographies, portraits, textes et pagination conservés. Le contrôle des métriques vérifie que les trois lignes et la zone des choix restent distinctes, y compris avec portrait.

### Correction du ciblage et des informations de combat
- Le conteneur plein écran ne capture plus les clics destinés aux combattants. Le clic sur un sprite ou sur la plaque d’un ennemi vivant utilise ses coordonnées dans la scène, même quand la fenêtre est redimensionnée ; les boutons et les étapes modales conservent leur priorité.
- Les prévisions de dégâts se placent dans un espace libre, séparé du nom, des PV, du mana et des états. Le placement ne modifie ni les rangs ni la taille des sprites.
- Le test de la clairière passe désormais par la distribution réelle des événements souris de Godot pour confirmer la première attaque et ouvrir la fiche analysée, et contrôle la séparation géométrique de la prévision.

### Proposition jouable · Chambre des lentilles voilées
- Nouvelle carte souterraine à 16 groupes distincts, entièrement éclairée par cinq projecteurs magiques peints et indépendants. Architecture en pénombre sans rayons fixes, accessoires réutilisables, seuils et piliers avec masques de profondeur et empreintes au sol.
- Éclairage Godot 2D à portée limitée (ambre et nacre), ombres par source sur les éléments de décor et le Porteur, poussière locale, même sprite pixel et même interface Nocturne ; aucune fenêtre ni lumière du jour. Le mouvement réduit conserve les ombres et supprime la pulsation et les particules.
- Aperçu isolé --lentilles ; test --lentilles-smoke, démonstration --lentilles-preview. La liaison à la galerie, la chambre de la folie, les énigmes et le déblocage narratif des Arts attendent la validation. Aucun changement de sauvegarde ni de progression.

- Correction après validation visuelle : chaque projecteur possède un masque d’ombre distinct pour le Porteur, activé par sa position au sol devant l’appareil plutôt que par une seule superposition écran. Une lanterne mobile et discrète éclaire réellement le sol et les éléments proches ; aucun effet sur le Voile ou les Arts. Le passage arrière exact du quatrième projecteur est couvert par le test.

- Les socles des cinq projecteurs portent une variation respirante du sceau stellaire existant, en perspective au sol, sans effet de combat ni déblocage. Le sceau reste immobile en mouvement réduit.
- Préparation de la présentation de l'arrivée nord-est : fondu, balayage de la chambre, marche des quatre protagonistes sur les chemins réellement praticables et placement face au premier projecteur. Aucun dialogue inventé ; les Arts restent verrouillés. La scène est encore un aperçu isolé, le raccordement et la conversation attendent la suite du scénario.

### Chambre des lentilles · introduction des Arts
- Galerie et chambre raccordées dans les deux sens par les escaliers, reprise native à la position sauvegardée ; la future chambre de la folie reste indépendante.
- Scène en direct : dialogue sur les sceaux autonomes découverts par le Conseil et la théorie de l’Éther de **Satyr**, puis démonstrations du Voile (pierre gravée rouge réellement ajoutée au sac), d’Érudition (lecture de la stèle), de Télékinésie (peluche et bloc déplacé avec empreinte au sol) et d’Apaisement (soin de 10 PV). La récompense et la leçon sont uniques. Les Arts deviennent accessibles seulement au terme de la scène.
- Mana d’exploration individuelle et persistante : Voile 5 PM/s par tranches de 0,2 s, interruption à épuisement, halo local ; Érudition et Télékinésie 10 PM par utilisation ; Apaisement 7 PM pour 10 PV à un allié choisi, plafonnés à sa vitalité maximale. Les démonstrations imposées par la scène ne prélèvent pas de Mana ; les usages libres en prélèvent. Les menus suspendent la durée active ; traverser une carte réinitialise l’activation du Voile, pas les PM. Les effets de combat demeurent non raccordés. Aucun mécanisme de régénération de Mana ajouté.
- Le Carnet affiche les coûts et les ressources individuelles, propose le soin ciblé sans gaspillage sur une cible saine ; les autres Arts contextuels sont exposés par leurs définitions aux futures énigmes.
- Vérification réelle : interaction du carnet, coût exact, soins et rejet des cibles saines, exhaustion du Voile, sauvegardes, descente, leçon, remontée puis réutilisation dans les cartes précédentes.
