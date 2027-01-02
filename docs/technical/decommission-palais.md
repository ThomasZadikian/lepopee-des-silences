# Décommissionnement de l'ancien Palais — branche candidate

Base : `feature/noooluth-exploration`, commit `cbcd6c1`. Le Palais de l'acte III, son lore et ses futurs personnages ne sont pas supprimés. Les anciennes cartes Hall, Palier et couloirs historiques ne sont plus accessibles ; les couloirs du temple restent actifs.

- Les référentiels des héros sont devenus des référentiels de campagne, sans changement des identifiants.
- Le bestiaire, les ateliers, les portraits, les animations et les ressources exclusifs à l'ancien Palais ont été retirés du client. Onze ennemis de campagne et leurs fiches demeurent actifs. Les 30 chemins face/plein pied de 15 identités sont contrôlés par la recette.
- Les règles génériques de combat, d'états, d'équipement, de récompenses, de dialogues scriptés et de sauvegarde sont conservées.
- Les scripts d'ennemis historiques ne sont plus enregistrés dans le runtime natif ni dans le service normal. Le harnais d'archive des tests peut encore les exercer explicitement.
- L'API refuse les nouvelles traversées historiques même si les anciens drapeaux de publication sont configurés. Les données existantes ne sont pas supprimées ; les lectures d'archive authentifiées restent possibles. Le catalogue ne republie pas l'ancien Hall et exclut ses définitions des listes actives.
- Aucun changement de schéma/aucune migration destructive. Les anciennes définitions, les tests historiques et les lecteurs restent disponibles pour compatibilité, pas comme contenu jouable.

## Contrôles de livraison

- Tests moteur, catalogue et Player, contrats API, recette native complète et export Windows.
- Exécuter aussi le test PostgreSQL `RetiredHallRowsAreArchivedButNeverListedAsPlayable` dans CI.
- Avant fusion ultérieure : exiger CI et export Windows verts sur le même commit, tester l'exécutable puis rebaser sur la branche commune sans écraser d'autres travaux. **Retirer les deux réglages `use_custom_user_dir` / `custom_user_dir_name` de la candidate pour la fusion**, en testant la compatibilité des sauvegardes. Ils isolent volontairement les essais Windows de la branche candidate des véritables parties.
