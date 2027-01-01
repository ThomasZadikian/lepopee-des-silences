# Horizon — présentation d’exploration

Cette déclinaison applique la maquette approuvée le 1er janvier 2027 : radar haut droit, temps accolé, icônes de climat de part et d’autre après déverrouillage, suivi rétractable sous le radar, action au centre bas et seul bouton Menu en bas droit. Les visuels conceptuels ne sont pas des captures du renderer.

## Contrat commun

- `HorizonExplorationLayout` centralise les ancrages logiques (1672 × 941, convertis vers la fenêtre Full HD), l’horloge et les pictogrammes météo. La source horaire reste `WorldClock`. Les saisons actuelles et suivantes ne sont affichées qu’après le briefing Moteno ; elles utilisent les prévisions existantes.
- `HorizonLocalRadar` affiche un voisinage centré sur les pieds du joueur à partir du masque `CampGrid` de la carte. Il ne révèle pas l’atlas régional ni des objectifs cachés. Le relevé s’actualise avec les déplacements et les changements de masque, sans nouvelle simulation. Le canal d’eau conserve son filtre de navigabilité. Le radar intérieur hôtel/laboratoire est distinct de l’atlas régional. La cartographie No’Ooluth existante reste la source de vérité extérieure.
- `NativeUi` mutualise les fonds teintés, titres, dialogues, choix, notifications ponctuelles et navigation. Les anciens boutons logiques Carnet, Arts et Carte restent hors viewport pour conserver les signaux, états des tutoriels, raccourcis et contrats de sauvegarde. Menu demeure visible ; la palette Arts reste accessible à la souris depuis la pause lorsque déverrouillée. Le carnet et les pages existants conservent leurs données.
- `QuestRegisterHud` demeure la source de vérité du suivi. Trois lignes visibles avec défilement natif, texte tronqué si nécessaire, bouton rétractable persistant ; pas de limite sur les quêtes suivies. La file de trois notifications conserve sa durée et sa suppression en cinématique ; elle est maintenant ancrée en bas à gauche indépendamment du registre.
- `NativeConversationOverlay` utilise le même cadre et les mêmes choix pour les dialogues, et le mode de lecture central pour les livres/inscriptions. Les commandes et la pagination restent natives. `ExplorerNotebook.RenderQuests` et `NativeTownShopOverlay` gardent leur fonctionnement et utilisent des fenêtres indigo translucides. Les autres pages du carnet ne sont pas reconstruites ; les composants communs s’appliquent là où ils sont utilisés.

## Vérification

- `HORIZON_EXPLORATION_LAYOUT_OK` : ancrages calendrier/registre/minicarte/menu.
- `HORIZON_QUEST_COLLAPSE_OK` : réduction/réouverture effective, retour à tous les suivis et position stable.
- `WORLD_CLOCK_PRESENTATION_OK` : seize scènes, présence du radar local et conservation de l’horloge.
- Scénarios du prologue, collecte, bibliothèque, annexes, marché, ville, hôtel, laboratoire, journal et cartographie : vérifier les marqueurs historiques avant publication.
- L’acceptation graphique en 1920 × 1080 nécessite une exécution avec affichage réel. Les tests headless ne prétendent pas attester la fidélité des pixels.

La branche candidate utilise un répertoire de sauvegarde isolé. Ne jamais embarquer ce réglage dans la branche commune sans décision explicite.
