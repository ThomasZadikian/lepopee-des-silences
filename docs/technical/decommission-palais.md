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

## Inventaire de décrochement backend (lot 6)

La candidate combinée ne contient plus de carte ni de transport jouable de l'ancien Palais. Le dernier adaptateur du client, `SpatialBattleSession`, était référencé uniquement par le constructeur d'écran, les branches conditionnelles d'interface et une preuve de transport sur doublure. Il est retiré ; `IBattleSession` reste le contrat commun. Le contrôle `SIDE_BATTLE_RETRY_OK` est transféré à la vraie recette `NativeCampaignSmoke`, qui reprend la sauvegarde, rejoue le même identifiant sans double récompense et refuse son réemploi avec une commande différente.

### Dépendances encore à traiter ; ne pas supprimer en bloc

Inventaire des références aux symboles historiques (grep sur les sources, hors fichiers de données) : 9 fichiers API, 33 Application, 6 Domain, 15 Infrastructure ; 19 fichiers de tests d'intégration et 12 unitaires. Les nombres sont des fichiers référents, pas un nombre de fichiers à supprimer : certains hébergent des mécanismes communs.

| Famille | Consommateurs/contrats vérifiés | Stratégie |
|---|---|---|
| `Palace.v2.json` | `PalaceLife.ReadEntries/Select/Initialize/Project`, `RunDto.FromDomain` (projection d'archive), `StartRunCommandHandler`, `PalaceChoicePolicy`, `SpatialPatrol`, `SpatialRunPalaceChoices/Discovery` ; inclusion Application et Dockerfile | Découpler d'abord la projection d'archive du contenu jouable. Confirmer quelles données dérivées doivent encore être lisibles ; conserver les fragments historiques et le DTO compatible. Ne pas supprimer le JSON tant que la lecture d'archive le consomme. |
| `hall.spatial.1.json`, `palier.spatial.1.json` | `SpatialHallProfile.Load`, `SpatialPalierLayout`, `SpatialPalaceLayout`, `SpatialHallCacheAnchors` ; injection Infrastructure, inclusion Resource et Dockerfile | Retirer les générations et commandes exclusivement historiques après preuve du refus 410 et remplacement des tests d'infrastructure génériques par des fixtures synthétiques. Conserver les lecteurs et la persistance nécessaires aux anciennes lignes. |
| Quatre profils d'ennemis historiques | `Program` les enregistre seulement quand `LegacyPalaceArchiveExecution.Enabled` (valeur vraie uniquement dans les fixtures `RequestContractTests`), `DeveloperCombatTraining` rejette ces identités sur la configuration normale ; `CombatSkillEffectResolver.HallButler` appelle encore `DeveloperPlateauTraining.Create` | Découpler le harness, supprimer profils/spawns/effets historiques avec assertion explicite d'absence, préserver le routage générique et l'atelier non historique. |
| API / DI / stockage | `TraversalAvailability` ferme traversée et preview, autorise uniquement GET archivés authentifiés et atelier générique ; `LegacyPalaceArchiveExecution` n'est pas un drapeau de configuration. Les repositories sont encore employés par les lecteurs/migrations et la fixture legacy des contrats. | Conserver le contrat d'archive, les vérifications d'identité et les migrations ; retirer les entrées d'exécution uniquement après remplacement des tests de socle. Ne jamais effacer les lignes des bases déployées. |

Le lot suivant doit séparer les lecteurs historiques des commandes de jeu, puis supprimer les sources anciennes devenues réellement orphelines, sans reconstituer les futures cartes de l'acte III.
