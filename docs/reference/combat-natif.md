# Combat natif unique — SideBattle

**Décision de référence, 23 décembre 2026.** SideBattle (Godot .NET) est le système graphique et interactif par défaut et le seul système de combat du jeu. Tous les combats au tour par tour utilisent le domaine C# TacticalCombat, ses commandes et ses événements. Cette décision s'applique à toutes les salles, tous les modes, tutoriels, entraînements et boss futurs. Aucun second moteur, prototype de combat jouable ni rendu web de secours ne doit être introduit.

## Contrat d’intégration

- **Présentation** : `apps/game-desktop/SideBattle.tscn` et `SideBattle.cs` (charsets, atlases d’effets, replay, ciblage, progression des rangs, interface, annonces, verdicts). Les variantes de décor et les scripts de boss sont des configurations du même système.
- **Création** : passer exclusivement par `BattleScreen`. Les aperçus jetables utilisent `OpenPreview` ou `CreatePreview`. Une traversée utilise `CreateForSession` avec une session persistante autoritaire, un contexte de décor et un titre. La même scène est instanciée dans tous les cas. Une salle de campagne ne peut jamais substituer une rencontre d’atelier en cas d’erreur.
- **Simulation** : `services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/TacticalCombat.cs`, les gestionnaires existants de `Runs/TacticalCombat` et les résolutions du GameEngine. `BattleCommandRouter` mutualise l'exécution native entre entraînement et campagne. La vue ne calcule pas les dégâts et ne décide pas de la légalité des cibles.
- **Persistance** : `NativeCampaignSession` conserve les combats et récompenses ; `SpatialBattleSession` adapte les commandes spatiales du même moteur. Ce sont des transports, pas des moteurs alternatifs. `SideBattleSession` sert uniquement aux essais jetables sans gains de campagne. La création de roster et de géométrie reste indépendante de la simulation.
- **Historique** : l’ancien client web a été retiré du dépôt actif. Ses sources et planches conservées dans Git et le paquet artistique servent d’archives et de références ; ni navigateur, ni WebGL/SVG alternatif, ni prototype actif. L’ancienne scène intermédiaire `ClearingEncounter.tscn` est également retirée. Aucune suppression de données ou de sauvegardes.

## Ciblage et indications visuelles

Les seuls repères tactiques autour des figurines sont les halos de silhouette : or pour le survol, rouge pour une cible ennemie légale, vert pour une cible alliée légale. Une cible annoncée par un ennemi reçoit un halo rouge uniquement pendant la confirmation de son choix, puis les repères disparaissent au lancement de l’action. L’initiative est indiquée par les portraits. Aucun cercle d’initiative, de menace ou disque de sélection au sol n’est autorisé ; seules les ombres d’ancrage douces et les véritables animations de sort sont conservées.

### Manifestation d’un Art magique — sceau stellaire

La manifestation du sceau est un effet de lancement et non un indicateur tactique. La vue s’appuie exclusivement sur la catégorie `Magic` de la technique réelle du lanceur (DTO du moteur). Un geste, une animation, la consommation de mana ou une conséquence automatique ne constituent pas une invocation. Les coups de base, objets, déplacements, garde de base et ticks ne produisent aucun sceau.

Le motif aquarelle stellaire est projeté en ellipse sur le sol, au point d’appui du lanceur, dessiné avant toutes les figurines et dimensionné selon leur hauteur. Deux arcs se tracent, restent lumineux au lancement, puis s’effacent à la résolution. Les quatre pages d’atlas WebP lossless sont chargées une fois par scène et les temps se calent sur le replay existant, sans ajouter de pause, de nouvelle résolution ni de logique métier. Le mouvement réduit conserve un fondu et un motif fixe. Les contrôles natifs et l’exécutable Windows exigent `BATTLE_ART_SEAL_OK`.

### Arts et Talents (24 décembre 2026)

Le menu **Talents** reprend toutes les techniques existantes et leurs règles. **Arts** est une catégorie distincte, commune à l’exploration et au combat, dont les définitions appartiennent à un personnage précis originaire du monde du *Pèlerin*. Les habitants propres au Palais n’y ont pas accès. La catégorie ne dépend ni de la magie des dégâts ni des talents. Le registre `CharacterArts` associe un Art personnel initial à chaque protagoniste ; aucune commande de combat n’est attribuée et aucun Art n’est déduit du sceau stellaire. Le Carnet possède deux pages distinctes (fiche de référence des talents et Arts individuels) et le Camp/Temple offrent un accès direct aux Arts. L’action Perce-nuit reste un talent. Un personnage peut posséder plusieurs Arts individuels, chacun avec son usage en combat et en exploration. En combat, l’utilisation consomme du mana ; chaque Art ne peut être utilisé qu’une seule fois, et la limite initiale est d’une seule invocation réussie par personnage par combat, tous Arts confondus. Cette limite pourra évoluer. En exploration, le nombre d’utilisations n’est pas limité. Les règles de coût et de compteur restent un contrat à raccorder au moteur lors du premier effet de combat validé. Jusqu’à un événement d’introduction autorisé par l’auteur, le menu Arts est grisé et inaccessible (bouton, onglet, raccourci et ouverture directe). `NativeProfile.ArtsIntroduced` reste faux tant que le déblocage scénaristique et sa persistance ne sont pas définis. La distinction conserve les clés existantes et le tutoriel, sans modifier les actions de combat existantes.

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

### Fiche de combat — référence web restaurée
- Port natif des composants historiques `EnemyBattleDossier.vue`, `EnemyTalentRings.vue` et de leur positionnement dans `HallSideBattle.vue` au commit `85f0aa289`. La fiche latérale reste à côté du combattant sans masquer la scène : portrait, nom coloré selon rareté, niveau, ressources organisées en grille, talents actifs, profil, affinités et techniques. Le corps défile indépendamment de l'en-tête. La fiche du héros reste compacte.
- « Voir les talents » ouvre l'Atlas des Veilles : portrait central, anneaux numérotés et pointillés, constellation et détails du talent actif, liste consultable et retour au dossier. Le loup n'a qu'un talent inné : seul son portrait central est actif. Les anneaux du dossier sont des éléments d'interface de l'Atlas, jamais des marqueurs du sol de combat.
- Le tutoriel utilise exactement les contrôles du dossier et de l'Atlas ordinaires, surligne chaque ligne réelle et défile vers elle ; la leçon des talents demande d'ouvrir l'Atlas, de sélectionner Morsure puis de revenir. Les ennemis non analysés ne donnent pas accès à la fiche détaillée ; Him'Lit conserve ses « ??? » et les connaissances acquises gardent leur fonctionnement.

### Leçons détaillées du dossier
- Chaque champ réel de la fiche du loup possède sa propre étape et son explication, notamment le niveau distingué de la rareté ; les ressources, les deux attaques/défenses, vitesse, focus, registre, affinités, techniques et coûts sont expliqués à partir des valeurs affichées. Les statistiques inconnues ne doivent jamais être révélées par une explication.
- L'Atlas comporte quatre temps interactifs : ouvrir Morsure, comprendre le caractère inné, lire l'effet concret de Morsure et interpréter les anneaux / bonus de talents. Le retour est disponible seulement à la dernière étape. Chaque indication éclaire la vraie région correspondante.
- Les textes distinguent l'attaque de base des techniques : l'attaque classique n'est pas directement réduite par la défense et ne critique pas ; les techniques peuvent utiliser les registres et le focus. Les constantes de focus et le bonus de talents viennent du domaine. Les textes d'explication s'affichent au-dessus du HUD avec validation manuelle.


### Bénédiction de la prêtresse

Récompense d'une énigme facultative du vestibule, distincte des Arts et des Talents. La sauvegarde native mémorise la lecture de la stèle, l'obtention unique et la charge en attente. L'entrée d'un combat scénaristique `SideBattleSession.StartScenario` transfère la charge au Porteur avant les initiatives ; les ateliers et campagnes indépendants ne la consomment pas. Il n'existe pas encore de combat raccordé après le vestibule. Le statut durable `status.priestess.blessing` est porté par le combattant et sauvegardable par le checkpoint natif. Le premier dégât positif passant par `Combatant.ApplyDamage` est divisé par deux (arrondi à l'entier supérieur), puis résolu sur la garde et les PV ; la charge disparaît. Ni dégât nul, ni esquive, ni coût de PV direct ni aperçu de cible ne la consomment. Un impact déjà annulé ne la consomme pas. La fiche de statut décrit explicitement cette réduction unique. Une seconde frappe ou un futur combat n'est pas protégé par cette même récompense.

Contrôles `PRIESTESS_EVENT_OK` et `PRIESTESS_BLESSING_COMBAT_OK` : lecture, refus, pose et lumière, charge persistante, transfert unique, sauvegarde/reprise de la rencontre, attaque réelle réduite puis normale, garde et coût PV. Le combat de vérification est un scénario de test moteur, pas une nouvelle rencontre accessible.
