# Combat natif unique — SideBattle

**Décision de référence, 23 décembre 2026.** SideBattle (Godot .NET) est le système graphique et interactif par défaut et le seul système de combat du jeu. Tous les combats au tour par tour utilisent le domaine C# TacticalCombat, ses commandes et ses événements. Cette décision s'applique à toutes les salles, tous les modes, tutoriels, entraînements et boss futurs. Aucun second moteur, prototype de combat jouable ni rendu web de secours ne doit être introduit.

## Contrat d’intégration

- **Présentation** : `apps/game-desktop/SideBattle.tscn` et `SideBattle.cs` (charsets, atlases d’effets, replay, ciblage, progression des rangs, interface, annonces, verdicts). Les variantes de décor et les scripts de boss sont des configurations du même système.
- **Création** : passer exclusivement par `BattleScreen`. Les aperçus jetables utilisent `OpenPreview` ou `CreatePreview`. Une traversée utilise `CreateForSession` avec une session persistante autoritaire, un contexte de décor et un titre. La même scène est instanciée dans tous les cas. Une salle de campagne ne peut jamais substituer une rencontre d’atelier en cas d’erreur.
- **Simulation** : `services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/TacticalCombat.cs`, les gestionnaires existants de `Runs/TacticalCombat` et les résolutions du GameEngine. `BattleCommandRouter` mutualise l'exécution native entre entraînement et campagne. La vue ne calcule pas les dégâts et ne décide pas de la légalité des cibles.
- **Persistance** : `NativeCampaignSession` conserve les combats et récompenses ; `SpatialBattleSession` adapte les commandes spatiales du même moteur. Ce sont des transports, pas des moteurs alternatifs. `SideBattleSession` sert uniquement aux essais jetables sans gains de campagne. La création de roster et de géométrie reste indépendante de la simulation.
- **Historique** : l’ancien client web a été retiré du dépôt actif. Ses sources et planches conservées dans Git et le paquet artistique servent d’archives et de références ; ni navigateur, ni WebGL/SVG alternatif, ni prototype actif. L’ancienne scène intermédiaire `ClearingEncounter.tscn` est également retirée. Aucune suppression de données ou de sauvegardes.

## Ciblage et indications visuelles

La frise et le nom du combattant identifient le tour. Pendant la décision, un filet d’or au sol marque le héros actif. Les halos de silhouette conservent leurs couleurs de survol, de cible hostile ou de cible alliée. Quand le joueur cible un allié, il peut utiliser son portrait même si la figurine est au sol ou absente. Les indications de choix disparaissent au lancement du geste. Les animations, leurs points de contact et les deux arcs des portraits ennemis restent gérés par le rendu de combat.

- **Talents, Arts, objets.** La sélection au clavier ou à la souris affiche le détail dans un bandeau de lavis. Les coûts et les prévisions proviennent du moteur. La prévision de Perce-nuit inclut les PV absorbés par le lanceur, limités à ses PV manquants, hors aléas. La fiche de la cible reste sur le terrain pendant la validation.
- **Déplacement.** D ouvre les trois rangs et sélectionne le rang actuel. Gauche et droite parcourent les rangs accessibles. Le filet doré suit la place calculée par la projection de la formation. Entrée valide un autre rang. Échap annule. Le Sceau indique le rang menacé, ses occupants et le moment de l’impact. Sa marque persiste pendant les décisions suivantes tant que le moteur la maintient.
- **Analyse.** Après la résolution de l’Art de Satyr, la fiche s’ouvre à la prochaine décision si l’ennemi est toujours présent, vivant et connu. I permet d’y revenir, gauche et droite changent de créature. Les attributs inconnus et le profil secret restent protégés. Le clic direct conserve le dossier latéral pour consulter une technique sans quitter la scène.

Le test natif d’entraînement attend les marqueurs `BATTLE_NOCTURNE_OK` et `RANK_SELECTOR_OK`. Le premier parcourt les commandes et demande le dessin des pages dans Godot sur un combat isolé. Le second contrôle le choix, l’annulation et le déplacement réel. Ils ne mesurent pas la qualité du rendu graphique Windows.

### Manifestation d’un Art magique — sceau stellaire

La manifestation du sceau est un effet de lancement et non un indicateur tactique. La vue s’appuie exclusivement sur la catégorie `Magic` de la technique réelle du lanceur (DTO du moteur). Un geste, une animation, la consommation de mana ou une conséquence automatique ne constituent pas une invocation. Les coups de base, objets, déplacements, garde de base et ticks ne produisent aucun sceau.

Le motif aquarelle stellaire est projeté en ellipse sur le sol, au point d’appui du lanceur, dessiné avant toutes les figurines et dimensionné selon leur hauteur. Deux arcs se tracent, restent lumineux au lancement, puis s’effacent à la résolution. Les quatre pages d’atlas WebP lossless sont chargées une fois par scène et les temps se calent sur le replay existant, sans ajouter de pause, de nouvelle résolution ni de logique métier. Le mouvement réduit conserve un fondu et un motif fixe. Les contrôles natifs et l’exécutable Windows exigent `BATTLE_ART_SEAL_OK`.

### Arts et Talents (24 décembre 2026)

Le menu **Talents** reprend toutes les techniques existantes et leurs règles. **Arts** est une catégorie distincte, commune à l’exploration et au combat, dont les définitions appartiennent à un personnage précis originaire du monde du *Pèlerin*. Les habitants propres au Palais n’y ont pas accès. La catégorie ne dépend ni de la magie des dégâts ni des talents. Le registre `CharacterArts` associe un Art personnel initial à chaque protagoniste ; aucune commande de combat n’est attribuée et aucun Art n’est déduit du sceau stellaire. Le Carnet possède deux pages distinctes (fiche de référence des talents et Arts individuels) et le Camp/Temple offrent un accès direct aux Arts. L’action Perce-nuit reste un talent. Un personnage peut posséder plusieurs Arts individuels, chacun avec son usage en combat et en exploration. En combat, l’utilisation consomme du mana ; chaque Art ne peut être utilisé qu’une seule fois, et la limite initiale est d’une seule invocation réussie par personnage par combat, tous Arts confondus. Cette limite pourra évoluer. En exploration, le nombre d’utilisations n’est pas limité. Les règles de coût et de compteur restent un contrat à raccorder au moteur lors du premier effet de combat validé. Jusqu’à un événement d’introduction autorisé par l’auteur, le menu Arts est grisé et inaccessible (bouton, onglet, raccourci et ouverture directe). `NativeProfile.ArtsIntroduced` reste faux tant que le déblocage scénaristique et sa persistance ne sont pas définis. La distinction conserve les clés existantes et le tutoriel, sans modifier les actions de combat existantes.

### Respiration du replay de combat (26 décembre 2026)

Le temps des gestes ordinaires et des effets finis de `SideBattle` est étiré de 28 % sur une horloge commune : mouvement, point de contact et atlases sont synchronisés (Perce-nuit, sceaux, souffle de salamandre). Le calcul du moteur et les commandes ne changent pas. Une fois l’impact appliqué, le retour lisible reste pleinement visible pendant au moins 1,75 s pour une action directe ordinaire (plus si plusieurs cibles ou lignes), jusqu’à la fin des effets s’ils sont plus longs. Puis le bandeau et les chiffres s’effacent pendant 0,30 s, suivis d’une respiration de 0,65 s sans nouveaux ordres ni bandeau ; le décor et les poses d’attente restent vivants. Les conséquences automatiques et les frappes intermédiaires d’un combo lié ont un temps de lecture et de repos adapté, sans les confondre avec des actions indépendantes. Le mode mouvement réduit préserve le temps de lecture et la respiration, avec gestes raccourcis et effets fixes. Aucun changement de rythme des menus, du ciblage, des scripts narratifs ou des règles de combat.

Contrôles `COMBAT_PRESENTATION_PACING_OK` et `CLEARING_PACED_ACTION_OK` : synchronisation des horloges, contact effectif, maintien des dégâts, fin des effets, fondu et intervalle de repos sans nouvelle commande, y compris en mouvement réduit. Le tutoriel garde ses validations manuelles.

## Périmètre raccordé

La clairière (aperçu et tutoriel), les entraînements et le parcours de test persistant utilisent la scène unique. Hall et Palier restent en dehors du parcours scénarisé tant que leur raccordement n’est pas validé. La normalisation du système n'ajoute pas d'événements ni de routes. Les règles de jeu, les statistiques et les assets validés ne changent pas.

Les tests natifs et l’export Windows exigent le marqueur `SINGLE_BATTLE_SYSTEM_OK`, ainsi que les contrôles existants de projection, charsets, ciblage, replay, boss, butin et sauvegarde. La décision de référence ne signifie pas que chaque animation complexe a déjà été validée visuellement.

Voir aussi [spécification de combat](../sfd/030-combat.md) et [guide des ateliers](../../apps/game-desktop/COMBAT-TRAINING.md).

## Tutoriel de la clairière et talent inné du Porteur
- Nouveau talent inné, **Perce-nuit** : une gerbe de flamme sur un ennemi, dégâts magiques et récupération de la moitié des PV effectivement retirés (arrondi inférieur, plafonné aux PV manquants). Ni garde absorbée ni excédent de dégâts, esquive ou immunité ne donnent du soin ; les règles de blocage de soin restent actives.
- Puissance 18, coût 8 PM, portée 3, registre neutre, sans recharge : valeurs provisoires avant validation de la nouvelle fiche du Porteur. Les nouveaux combats de campagne l'accordent automatiquement. Les anciennes branches et ateliers spécialisés de Contre-garde restent testables en attendant la refonte de ces talents ; Contre-garde n'est plus innée dans les nouveaux combats de campagne.
- Intro : premier tour du Porteur, attaque classique et choix de cible ; deuxième tour, Talents → Perce-nuit → cible. Les autres actions sont verrouillées pendant les deux exercices, le loup riposte réellement. Les actions sont validées dans la session de la clairière et résolues par le moteur unique, sans dégâts ou soins simulés dans l'interface. Les étapes suivantes conduisent à la victoire réelle, puis à l’exploration libre de la clairière et au Camp. Aucun raccordement au Hall ni au Palier.

### Tutoriel complet (six étapes)
1. Attaque de base : le loup possède 20 points de garde. La première absorption confirmée par le moteur suspend le replay avant la riposte et présente l'explication de la garde. Le loup reste vivant durant les deux premiers tours.
2. Talents : Perce-nuit, véritable ciblage et soin calculé par le moteur. Seul le contrôle à utiliser reçoit une bordure lumineuse discrète ; les cibles gardent le halo de silhouette.
3. Objets : l'Herbe médicinale (20 PV) est créée au moment exact de la cueillette et le même objet est transféré à l'inventaire du combat. Le Porteur doit la sélectionner puis se cibler. Le moteur consomme l'objet et applique le soin, plafonné aux PV manquants.
4. Analyse : au quatrième tour, le script pose le vrai état Analysé sans simuler un lancer de compétence. Le joueur clique sur le loup, puis le dossier présente chaque ligne par surbrillance, dont son talent inné Morsure. Le changement de rang devient disponible seulement après l’explication finale. L'inspection détaillée des combats de campagne reste soumise à l'analyse/aux connaissances déjà acquises (les ateliers spécialisés restent accessibles).

5. Rangs : au quatrième tour, le Porteur se déplace à l’Arrière, le loup recule à son tour ; les événements du moteur animent ces deux déplacements.
6. Portée : au cinquième tour l’attaque classique est hors de portée, Perce-nuit reste sélectionnable et abat réellement le loup.

### Fiche de combat et Atlas des Veilles
- Port natif des composants historiques `EnemyBattleDossier.vue`, `EnemyTalentRings.vue` et de leur positionnement dans `HallSideBattle.vue` au commit `85f0aa289`. La fiche latérale reste à côté du combattant sans masquer la scène : portrait, nom coloré selon rareté, niveau, ressources organisées en grille, talents actifs, profil, affinités et techniques. Le corps défile indépendamment de l'en-tête. La fiche du héros reste compacte.
- « Voir les talents » ouvre la constellation de la branche avec la figure peinte, les rangs et les détails du talent sélectionné. Les rangs non acquis restent grisés. Les flèches parcourent les talents acquis et Échap retrouve la fiche d’origine. Le tutoriel garde le portrait central du loup pour le talent inné.
- Le tutoriel utilise exactement les contrôles du dossier et de l'Atlas ordinaires, surligne chaque ligne réelle et défile vers elle ; la leçon des talents demande d'ouvrir l'Atlas, de sélectionner Morsure puis de revenir. Les ennemis non analysés ne donnent pas accès à la fiche détaillée ; Him'Lit conserve ses « ??? » et les connaissances acquises gardent leur fonctionnement.

### Leçons détaillées du dossier
- Chaque champ réel de la fiche du loup possède sa propre étape et son explication, notamment le niveau distingué de la rareté ; les ressources, les deux attaques/défenses, vitesse, focus, registre, affinités, techniques et coûts sont expliqués à partir des valeurs affichées. Les statistiques inconnues ne doivent jamais être révélées par une explication.
- L'Atlas comporte quatre temps interactifs : ouvrir Morsure, comprendre le caractère inné, lire l'effet concret de Morsure et interpréter les anneaux / bonus de talents. Le retour est disponible seulement à la dernière étape. Chaque indication éclaire la vraie région correspondante.
- Les attaques de base sont neutres vis-à-vis des affinités émotionnelles. Elles sont cependant réduites par la défense physique ou magique correspondant à leur canal de dégâts et peuvent être critiques via le Focus. Les soins, les dégâts et soins périodiques peuvent aussi être critiques. Les constantes de Focus et le bonus de talents viennent du domaine. Les textes d'explication s'affichent au-dessus du HUD avec validation manuelle.


### Bénédiction de la prêtresse

Récompense d'une énigme facultative du vestibule, distincte des Arts et des Talents. La sauvegarde native mémorise la lecture de la stèle, l'obtention unique et la charge en attente. L'entrée d'un combat scénaristique `SideBattleSession.StartScenario` transfère la charge au Porteur avant les initiatives ; les ateliers et campagnes indépendants ne la consomment pas. Il n'existe pas encore de combat raccordé après le vestibule. Le statut durable `status.priestess.blessing` est porté par le combattant et sauvegardable par le checkpoint natif. Le premier dégât positif passant par `Combatant.ApplyDamage` est divisé par deux (arrondi à l'entier supérieur), puis résolu sur la garde et les PV ; la charge disparaît. Ni dégât nul, ni esquive, ni coût de PV direct ni aperçu de cible ne la consomment. Un impact déjà annulé ne la consomme pas. La fiche de statut décrit explicitement cette réduction unique. Une seconde frappe ou un futur combat n'est pas protégé par cette même récompense.

Contrôles `PRIESTESS_EVENT_OK` et `PRIESTESS_BLESSING_COMBAT_OK` : lecture, refus, pose et lumière, charge persistante, transfert unique, sauvegarde/reprise de la rencontre, attaque réelle réduite puis normale, garde et coût PV. Le combat de vérification est un scénario de test moteur, pas une nouvelle rencontre accessible.

## Présentation des Arts et du registre d’actions

Les quatre Arts personnels réutilisent les effets peints de l’atlas. Le Voile associe le geste à la protection confirmée, Analyse envoie les lettres du grimoire et Télékinésie relie le lanceur à la cible du déplacement. Apaisement distingue le signal d’invocation du lys, réservé au soin réel. Les préparations et les trajectoires ordinaires des talents apparaissent et s’effacent progressivement. Perce-nuit conserve sa trajectoire dédiée. Le mode mouvements réduits garde ses poses fixes.

Le registre affiche trois entrées par page pour les talents, les Arts et les objets lorsqu’une pagination est nécessaire. Le bandeau d’équipe utilise les lavis existants. La taille et la position des figures restent définies par la projection du combat. Les tests de logique utilisent `--training-smoke`, `--clearing-intro-smoke`, `--folie-encounter-flow-smoke` et `--grotte-flow-smoke`. Vérifier en affichage natif les intitulés longs, le focus clavier, les portraits des quatre alliés et la lisibilité des impacts sur fond sombre.

### Rejouer la démonstration du Hall

Depuis `apps/game-desktop`, après compilation du projet avec Godot .NET, lancer séparément les deux entraînements.

```sh
godot --path . -- --training --battle-preset=lavis-arts
godot --path . -- --training --battle-preset=lavis-talents
```

La formation de comparaison du Hall conserve ses quatre héros et ses trois adversaires. Les deux entraînements utilisent leurs propres données, avec les Arts déjà débloqués et le Porteur à 60 PV sur 95. Dans le premier, lancer le Voile, repousser le Porteur de Plateau avec Télékinésie, utiliser Analyse puis dissiper la Cécité du Porteur avec Apaisement. Dans le second, utiliser les talents innés Perce-nuit, Rémanence, Analyste et Compassion. Choisir le Porteur blessé pour les soins. Le combat reste jouable après cette séquence. La sauvegarde du scénario n’intervient pas.

La frise suit les impacts résolus par le moteur. La confirmation collective du Voile apparaît une seule fois et sa durée s’affiche en tours pour chaque allié. Le traitement au lavis respecte les cellules des planches originales et met en cache les textures traitées à leur première utilisation. Pour vérifier le mode à mouvements réduits, ajouter `--reduced-motion` après les arguments de l’entraînement.

### Vie et mana des ennemis (27 décembre 2026)

La frise de SideBattle affiche un arc corail de 4,5 px sous le portrait de chaque ennemi vivant et un arc bleu de 2,5 px si sa capacité de mana est positive. Une réserve épuisée conserve une piste vide. Le duel aux PV masqués conserve le secret, y compris en vue tactique. Le losange du tour ennemi passe au-dessus du portrait.

Le survol de la figurine, de son étiquette ou du portrait révèle son nom et deux traits de même longueur (114 px, épaisseurs 7 et 3 px). Les valeurs et effets se lisent sous la frise. Pendant la sélection, les flèches gauche et droite parcourent les cibles légales et Entrée valide. Le clic et les chiffres restent disponibles. Maintenir Maj dans le menu principal du tour ou pendant le ciblage compare les réserves et les effets.

Après un impact, le trait de vie apparaît pendant 1,4 s. Une garde active ajoute un filet doré et maintient la jauge. À 25 % des PV ou moins, un losange distingue le seuil critique même sans couleur. Le mana apparaît aussi après la dépense confirmée. Faute de delta de PM par impact, la vue attend le contact de la dernière compétence du lanceur dans la séquence avant d’afficher son solde confirmé. Les jauges suivent le rejeu sans modifier la simulation. Le mouvement réduit supprime les traînées et le fondu.

**Recette du 31 décembre 2026.** Les jauges ennemies sont limitées à la sélection d’une cible offensive ; le cadre flottant de prévision des dégâts au-dessus de l’ennemi reste masqué. En revanche, au contact réellement résolu, les valeurs signées de PV retirés (corail) et rendus (vert), la garde absorbée ou accordée (or), les critiques et états apparaissent près de leur destinataire et restent dans le journal. Ce retour utilise les impacts du moteur, y compris les applications périodiques, et ne transforme pas un raté, une esquive, une immunité ou une variation de capacité en dégâts.

Le contrôle natif de l’entraînement vérifie le ciblage, ces retours d’impact et le clavier par le marqueur `ENEMY_GAUGES_OK`.

### Fiches d’états et visibilité des effets au temple

Pendant le choix du joueur, chaque état affiché auprès des alliés est cliquable. Les portraits de la frise portent également un badge du nombre d’états pour les deux camps, sans afficher les PV hors ciblage offensif. Un badge de regroupement ouvre la liste des états, avec pagination si nécessaire. La fiche de chaque état lit la projection du moteur : durée restante, cumuls, modificateurs, description, montant périodique avant garde ou plafond du soin, cadence et origine lorsqu'elles sont renseignées. Elle ne modifie aucun état et fermer la fiche (bouton, clic droit ou Échap) préserve le choix d'action.

Les arènes annexes supérieures et les salles souterraines rejouent les mêmes atlas de sorts et le même point de contact. Pour une petite cible, la hauteur du lanceur fournit un plancher borné de lisibilité à l'effet transitoire, sans agrandir la figurine ni modifier les effets persistants et de scène. Les ombres de contact des annexes sont dessinées sous les figurines et les effets, comme dans les salles inférieures ; les poussières et lumières additives restent en place. Les contrôles natifs attendent `BATTLE_STATUS_DETAIL_OK`, `TEMPLE_EFFECT_SCALE_OK` et, lorsqu'une vraie rencontre utilise Perce-nuit, `TEMPLE_EFFECT_REPLAY_OK` avec l'arène concernée.
 Le Hall au lavis permet le contrôle visuel des portraits, du survol et de la garde.


### Mina : les frappes de l’ourson sont physiques

L’attaque de base de Mina, Rémanence (puissance 15) et Recomposition (puissance 20)
opposent son attaque physique à la défense physique de la cible. La réplique de
l’Écho sentinelle est calculée comme son attaque de base ; les bombes dérivent du
dégât initial sans appliquer une deuxième fois la défense. Les frappes de l’ourson
gardent leur animation d’invocation sur place et leur registre de Folie. La portée,
le mana, les recharges et les effets de contrôle ne changent pas.

Mina commence avec 12 d’attaque physique et 8 d’attaque magique. Le premier talent
de Raccommodage augmente l’attaque physique ; le bonus de vitesse est inchangé.
Le soin de Rémanence conserve ses 10 % des PV max de l’allié. Les Arts et les
effets proportionnels fixes de Sillage d’or restent distincts des frappes.
