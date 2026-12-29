# Registre RPG — lot de suivi des quêtes

Direction validée par Thomas le 29 décembre 2026 : registre repliable en bas à droite, quête principale et au maximum deux quêtes facultatives suivies, une sélection prioritaire ; journal double page, filtres et objectifs sur l’atlas.

## Contrats

- `QuestRegistry` et `NoOoluthQuestRegistry` projettent les faits déjà acquis par le jeu (inventaire, `GrottoProgress`, `NoOoluthProgress`). Le registre ne déclenche aucun butin, combat ou progression d’énigme.
- `QuestTracking` conserve uniquement la sélection, les deux épingles facultatives, le repli et les découvertes de mise en route. Le champ facultatif `Quests` de la sauvegarde d'inventaire accepte les archives antérieures.
- Le carnet possède un onglet Quêtes distinct de Pistes et Découvertes. Les descriptions indiquent une action compréhensible et le contexte, sans livrer la solution. Les états sont calculés ; une quête terminée n'apparaît plus dans le HUD et reste consultable.
- La carte conserve le brouillard de guerre, les routes existantes et les observations. Les repères ne s'affichent que dans les cellules déjà révélées ; le point d’objectif provient de l’ancre réelle de l’interaction. Le tracé, lorsqu’une destination proche et connue est praticable, est issu du vrai pathfinder ; aucun tracé inventé vers une zone encore inaccessible. Les quêtes sans destination connue affichent leur texte dans le journal.
- La principale reste ouverte après le briefing de Moteno : aucun indice ou dénouement d’Hizumi n’est inventé. Les descriptions de l’ensemble des quêtes restent progressivement révisables par Thomas.

## Vérification

Les preuves natives du crayon, des Vannes et du convoi incluent désormais les états du registre (à rendre, terminé, attente saisonnière), ainsi que la persistance du suivi. Le contrôle cartographique reste indépendant du brouillard et des repères de pistes.

## Calligraphie de l’atlas

La vue par défaut inscrit uniquement les noms des régions découvertes, en Cormorant Garamond italique doré et sans cartouches. La localisation connue de la quête active est le seul nom de lieu supplémentaire. Le bouton « Noms » permet de consulter à la demande les lieux découverts ou de masquer toutes les inscriptions. Les codes techniques G4, T4, I3 ne sont plus imprimés sur l’atlas ; les lieux nommés dans les quêtes reprennent leur appellation narrative (Premier toit, Les Vannes, Les Pilotis…). Les informations de repère sont affichées hors de la peinture, au survol ou dans le panneau latéral. La carte et ses marqueurs conservent leurs coordonnées, leur filtre par quête et le masque d’exploration.
