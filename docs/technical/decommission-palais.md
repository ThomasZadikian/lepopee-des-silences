# Décommissionnement de l'ancien Palais — branche candidate

Base : `feature/noooluth-exploration`, commit `cbcd6c1`. Le Palais de l'acte III, son lore et ses futurs personnages ne sont pas supprimés. Les anciennes cartes Hall, Palier et couloirs historiques ne sont plus accessibles ; les couloirs du temple restent actifs.

- Les référentiels des héros sont devenus des référentiels de campagne, sans changement des identifiants.
- Le bestiaire, les ateliers, les portraits, les animations et les ressources exclusifs à l'ancien Palais ont été retirés du client. Onze ennemis de campagne et leurs fiches demeurent actifs. Les 30 chemins face/plein pied de 15 identités sont contrôlés par la recette.
- Les règles génériques de combat, d'états, d'équipement, de récompenses, de dialogues scriptés et de sauvegarde sont conservées.
- Les 37 politiques de boss historiques et leurs tests de contenu ont été supprimés ; le socle générique de ciblage et de décisions des boss est conservé. Les copies sources exclusives du Hall/Palier, leurs cinématiques et le catalogue d'amorçage ont été retirés. Les anciens profils techniques de quelques enceintes backend restent à découpler de leurs contrats de persistance et tests génériques avant suppression définitive.
- L'API refuse les nouvelles traversées historiques même si les anciens drapeaux de publication sont configurés. Les données existantes ne sont pas supprimées ; les lectures d'archive authentifiées restent possibles. Le catalogue ne republie pas l'ancien Hall et exclut ses définitions des listes actives.
- Aucun changement de schéma/aucune migration destructive. Les données des bases déjà déployées ne sont pas modifiées par cette branche ; seules les sources versionnées obsolètes et leurs usages actifs sont retirés. Les lecteurs et champs historiques nécessaires à la compatibilité des sauvegardes restent conservés jusqu'à preuve de leur inutilité.

## Candidat combiné Horizon (02/01/2027)

Les correctifs d95073e de No’Ooluth ont été repris dans la candidate : dialogues compacts, sélection directe des rangs, textes d’impact flottants, états visibles distincts de la connaissance Analyse et armes de départ. Le seul conflit touchait un test de présentation ; les contrôles historiques retirés ne sont pas réintroduits. Les anciennes règles et données backend encore nécessaires aux lectures d’archive restent à auditer et à retirer progressivement, sans migration destructive.

## Contrôles de livraison

- Tests moteur, catalogue et Player, contrats API, recette native complète et export Windows.
- Exécuter aussi le test PostgreSQL `RetiredHallRowsAreArchivedButNeverListedAsPlayable` dans CI.
- Avant fusion ultérieure : exiger CI et export Windows verts sur le même commit (la seule exception acceptée par Thomas pour les candidats est la limitation SonarCloud des branches non principales), tester l'exécutable puis rebaser sur la branche commune sans écraser d'autres travaux. **Retirer les deux réglages `use_custom_user_dir` / `custom_user_dir_name` de la candidate pour la fusion**, en testant la compatibilité des sauvegardes. Ils isolent volontairement les essais Windows de la branche candidate des véritables parties.

Le 02/01, le jeton SonarCloud a été renouvelé. L’analyse peut démarrer ; le statut Quality Gate sur la branche non principale est toutefois refusé par l’organisation. Ce contrôle reste configuré et son résultat est reporté séparément ; Thomas a confirmé que cette limitation externe ne bloque pas la préparation ni les tests des candidats jouables.

## Intégration dans No'Ooluth

Thomas a autorisé l'intégration le 02/01 à 11 h 58. L'arbre de la candidate combinée 18730e1 est repris ; les deux réglages d'isolation sont retirés, ce qui restaure exactement le `project.godot` de No'Ooluth d95073e. Les sauvegardes candidates restent dans leur dossier distinct ; aucune donnée existante n'est déplacée ni écrasée. Les lectures d'archive backend restent à découpler dans un chantier ultérieur.
