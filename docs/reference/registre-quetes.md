# Registre RPG — lot de suivi des quêtes

Direction validée par Thomas le 29 décembre 2026 : registre repliable sous la minicarte, toutes les quêtes suivies automatiquement à la première découverte, une sélection prioritaire ; journal double page, filtres et objectifs sur l’atlas.

## Contrats

- `QuestRegistry` et `NoOoluthQuestRegistry` projettent les faits déjà acquis par le jeu (inventaire, `GrottoProgress`, `NoOoluthProgress`). Le registre ne déclenche aucun butin, combat ou progression d’énigme.
- `QuestTracking` conserve uniquement la sélection, les épingles facultatives sans plafond, le repli et les découvertes de mise en route. Le champ facultatif `Quests` de la sauvegarde d'inventaire accepte les archives antérieures.
- Les acceptations, validations, acquisitions et informations de recrutement utilisent une seule file persistante pendant la partie : jusqu’à trois cartes en même temps dans le rail inférieur gauche, la plus récente légèrement plus grande. Chaque carte conserve 5,5 secondes de visibilité, indépendamment des autres ; les excédents attendent sans éviction, en ordre d’arrivée. La file est suspendue lorsque les cartes sont masquées (dialogue, menu, cinématique) et une reprise de sauvegarde ne rejoue pas l’historique. Les alertes de refus ou d’erreur et les animations d’XP près du personnage restent distinctes. Les tutoriels du Camp et de No’Ooluth mettent en évidence le même registre en lecture seule, sans prendre la main sur les dialogues ; la Clairière libre utilise également ce registre.
- Le carnet possède un onglet Quêtes distinct de Pistes et Découvertes. Les descriptions indiquent une action compréhensible et le contexte, sans livrer la solution. Les états sont calculés ; une quête terminée n'apparaît plus dans le HUD et reste consultable.
- La carte conserve le brouillard de guerre, les routes existantes et les observations. Les repères ne s'affichent que dans les cellules déjà révélées ; le point d’objectif provient de l’ancre réelle de l’interaction. Le tracé, lorsqu’une destination proche et connue est praticable, est issu du vrai pathfinder ; aucun tracé inventé vers une zone encore inaccessible. Les quêtes sans destination connue affichent leur texte dans le journal.
- La principale reste ouverte après le briefing de Moteno : aucun indice ou dénouement d’Hizumi n’est inventé. Les descriptions de l’ensemble des quêtes restent progressivement révisables par Thomas.

## Vérification

Les preuves natives du crayon, des Vannes et du convoi incluent désormais les états du registre (à rendre, terminé, attente saisonnière), ainsi que la persistance du suivi. Le contrôle cartographique reste indépendant du brouillard et des repères de pistes.

## Calligraphie de l’atlas

La vue par défaut inscrit uniquement les noms des régions découvertes, en Cormorant Garamond italique doré et sans cartouches. La localisation connue de la quête active est le seul nom de lieu supplémentaire. Le bouton « Noms » permet de consulter à la demande les lieux découverts ou de masquer toutes les inscriptions. Les codes techniques G4, T4, I3 ne sont plus imprimés sur l’atlas ; les lieux nommés dans les quêtes reprennent leur appellation narrative (Premier toit, Les Vannes, Les Pilotis…). Les informations de repère sont affichées hors de la peinture, au survol ou dans le panneau latéral. La carte et ses marqueurs conservent leurs coordonnées, leur filtre par quête et le masque d’exploration.

Les cinématiques suspendent la file réelle et les animations d’expérience jusqu’au retour du contrôle. La leçon peut surligner l’emplacement du registre sans afficher de notification. La cueillette scénarisée de la clairière transmet son objet au duel sans créer de notification, ni immédiatement ni après la scène. Les autres récompenses conservent leurs reçus et leur valeur, présentés seulement en exploration libre.

## Repères communs en exploration (1er janvier 2027)

`QuestUi.CreateMarker` et `CreateMarkerButton` fournissent les repères de quête de 36 × 36 en coordonnées écran, y compris au Camp, au vestibule et dans les annexes. Les interactions, loupes et Arts utilisent la même projection (`NativeUi.TryWorldMarkerBounds`), sans afficher de repère sur un objet hors écran ; les réactions de la clairière et du Camp utilisent aussi le repère commun. Les informations du Camp entrent dans la file de notifications standard ; les refus contextuels restent des bulles immédiates communes. L’interface de combat reste inchangée.

## Horizon — cartes individuelles (2 janvier 2027)

La proposition A validée par Thomas remplace les anciennes lignes du suivi en exploration (pas le carnet complet). Chaque quête suivie possède une carte sélectionnable de 55 unités logiques de hauteur, séparée des autres par 4 unités, avec titre et objectif sur fond d’encre translucide. La principale porte un liseré doré distinct de la sélection courante. Une quête en attente indique la condition ; les objectifs complets et les catégories restent consultables au survol et dans le journal ouvert par le titre du suivi ou le raccourci. Quatre cartes rentrent sous la minicarte, les suivantes restent accessibles par défilement et focus clavier. Le bouton de repli, les repères et la file de notifications conservent leurs contrats.

Les compteurs existants (temple, livres, Arts) proviennent de la projection structurée de `QuestCounterGoal`, pas d’un second calcul visuel ni d’une donnée sauvegardée. L’exploration du temple reste un simple nombre (par exemple 1/11), sans révéler d’accès. Les objectifs longs sont tronqués avec […] et leur valeur intégrale est disponible dans l’infobulle. Les preuves natives `HORIZON_QUEST_CARDS_OK` et `HORIZON_QUEST_COUNTER_CARDS_OK` vérifient les cartes, le défilement, la sélection, le repli et les compteurs issus du jeu.

## Repères d’étapes (2 janvier 2027)

Une quête disponible affiche !, une quête engagée affiche ? sur ses interactions et sa destination. Les étapes ne sont jamais numérotées sur le décor : les nombres appartiennent au journal. Le prochain livre de la bibliothèque porte un seul repère cliquable, la loupe reste réservée aux observations et aux relectures. Dans la chambre des lentilles et les mécanismes de No’Ooluth, la même convention s’applique sans préciser l’Art requis. La salle de prière conserve uniquement sa loupe. Les dialogues et la portée des interactions, y compris les conditions et le coût de l’Analyse, conservent leurs règles. Aucun repère ne révèle une cache du Voile ou une cellule inconnue.
