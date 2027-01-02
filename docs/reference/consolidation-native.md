# Infinite Way — consolidation progressive des systèmes natifs

Base d’audit : a598eea (30 décembre 2026). Objectif : produire le contenu à partir de contrats réutilisables, sans réécrire les règles du moteur ni modifier les menus actuellement étudiés par ASTRA.

## Contraintes

- Garder le domaine TacticalCombat, les commandes, les événements de rejeu, les affinités et les règles de progression existants. Un événement scénarisé peut orchestrer le domaine commun, mais ne doit pas le réimplémenter.
- Préserver les IDs et les anciennes sauvegardes, tous les textes validés, les montants, les restrictions de découverte, les coordonnées, le rendu des cartes et les passages.
- Ne pas promouvoir dans develop ; ne pas relier le travail à un ancien client web ou réintroduire des appels HTTP dans le jeu natif.
- Chaque lot doit être réversible, testé dans Godot par l'entrée normale du joueur et documenté. Aucun gain de FPS ou de mémoire ne sera affirmé sans mesure.
- Conserver le travail ASTRA par resynchronisation avant publication ; l'interface reste consommatrice des contrats existants.

## Lots et critères de sortie

| Lot | Périmètre | Contrôles de parité |
| --- | --- | --- |
| 1 — Contenu et récompenses | Catalogue unique des items de campagne, sites de collecte déclaratifs (origine, conditions, type), lots de récompenses avec attribution unique, même source pour affichage et XP | Tous les IDs existants ; collecte et coffre, inventaire et commerce, XP individuel, sauvegarde/reprise, absence de doublons et de récompense gratuite |
| 2 — Rencontres | Introduire un modèle de rencontre d'exploration commun (population, formation, seuil, tirage et accès) ; centraliser le cycle checkpoint → combat → victoire/défaite → reprise ; conserver les exceptions narratives explicites | Loup, Folie, six annexes, fantôme, salamandre, Guette-vase, rêve ; aucune modification d'équilibrage silencieuse |
| 3 — Bestiaire et compétences | Contrats de définition et de validation : stats de base, raretés, niveau, talents, effets, visuels, récompenses. Migrer les entrées réellement jouables vers le référentiel utilisé par l'exécutable ; conserver les comportements complexes dans le domaine, référencés par clé | Inventaire exhaustif des combattants, comparer statistiques, effets, descriptions et replays ; traiter séparément la généralisation ±1 et la rareté |
| 4 — Quêtes et événements | Extraire les descriptions et objectifs ordinaires dans des définitions, règles d'éligibilité/conditions/progression/fin ; registre commun, récompenses du lot 1. Adaptateurs de faits existants plutôt que seconde progression. Identifiants de sauvegarde inchangés | Toutes les quêtes du prologue et de No’Ooluth, états manqués/attente saisonnière, filtres, compteur, carte et historique, rechargement |
| 5 — Interactions et scénettes | Généraliser les interactions ordinaires (dialogue, collecte, coffre, observation, Art, passage et bataille événementielle) et les actions de scénette (attendre, mouvement, portrait, transition). Récupérer les composants de locomotion et rendu actuels | Réel clavier/souris, distance, occlusion, dialogues, verrouillage des entrées, cinématiques, mouvements réduits et reprise |
| 6 — Cartes et performance | Contrats de carte et décor homogènes, validation des données et des raccords. Mesurer RAM, chargement, allocation et temps de frame avant optimisations ciblées ; aucune duplication des visuels/climats | Toutes les transitions, profondeur, collisions et états météo ; comparaison des mesures sur même scène et configuration |

Le découpage est un ordre de migration et non une annonce de livraison. Les tests de parité précèdent la substitution ; aucune interface générique n'est déclarée terminée tant que les contenus jouables ne la consomment pas.

## Lot 1 — implémentation

Les classes `CampaignItemCatalog`, `CampaignPickupCatalog` et `CampaignRewards` sont les points d'entrée natifs. Les 14 définitions d'objets ordinaires utilisent les fabriques de domaine déjà présentes (les objets spéciaux du scénario gardent leur fabrique native). Le catalogue des 39 sites encode leur objet, provenance, accès, consommation et attribution de découverte ; un site inconnu ne reçoit plus une babiole par défaut. La création d'instance et sa reconstitution sont communes aux trouvailles et au commerce. Les 9 lots de quête/chapitre et 3 coffres utilisent une transaction unique, avec reçus existants et définition commune de l'affichage. Les équipements existants restent définis dans `NoOoluthEquipment`.

Les préconditions narratives restent dans leurs propriétaires actuels : une récompense ne peut pas être déclenchée par le carnet. Le coffre de la Faille (échange clé contre bague), la bénédiction, les récompenses spécifiques aux expéditions No’Ooluth et les règles de consommation complexes conservent leurs traitements jusqu'à leur migration dédiée. Le moteur de combat n'a pas été modifié.

## Lot 2 — implémentation

`CampaignBattleTransaction` et les cinq définitions de `CampaignEncounters` utilisent le même cycle de combat pour la Folie, les annexes, la Salamandre, le Fantôme et le Guette-vase. La transaction valide et copie le checkpoint, démarre SideBattle par le moteur existant, utilise un même reçu d'expérience pour l'aperçu et le paiement final, puis applique la conséquence spécifique. Les quatre rencontres du temple renvoient à l'écran titre sur échec ; le Guette-vase reprend le checkpoint intact. Le loup tutoriel, les ateliers, la campagne historique et le rêve de Mina conservent leurs entrées dédiées, pas de régression de leurs règles.

`EncounterDistance.Standard` est consommé par les deux compteurs de rencontre (Folie et annexes) pour le tirage de 45–65 pas, le déplacement physique, le seuil et la validation. Le format de sauvegarde et le choix des populations restent inchangés. Les tests natifs incluent un verdict prématuré rejeté, un checkpoint divergent rejeté, de vraies victoires et défaites, les trois annexes, le fantôme, le marais et les reprises.

## Lot 3 — implémentation

`CampaignEnemyCatalog` est le point d'entrée de création des onze espèces de combat réellement jouables dans le prologue et No’Ooluth (y compris les deux adversaires narratifs et les renforts). Il contient la politique XP (scalable, fixe, scénarisée), la possibilité de variante et la fabrique de domaine ; `ExperienceRules.Introduction` lit directement ces valeurs. Les onze identités gardent leurs statistiques et leurs talents existants. Les fabriques de compétences complexes restent propriétaires de leurs comportements. Le loup blessé est construit dans le domaine avec exactement ses conditions de tutoriel. `CampaignStatusCatalog` centralise Poison (7 %, 5 tours), Ralentissement (−30 %, 5 tours), Malédiction (7 % des PV max par cumul en dégâts de ténèbres, −10 % vitesse, 5 tours) et Aveuglement (prochaine attaque pendant une activation) ; les sorts et la ciguë partagent le même contrat de statut. Aucun ancien identifiant de statut ni formule de dégâts n'est modifié.

Les quatre formations pondérées de la Folie (40/25/25/10) et les populations des trois annexes sont déclarées dans `CampaignEncounterPopulation`. Les anciens snapshots restent lisibles et le tirage de rareté conserve la distribution du domaine. Le plafond de sélection de niveau des annexes 1–2 est maintenu intentionnellement durant ce refactoring : sa généralisation nécessite une passe de règles et d'équilibrage distincte. Les quatre nouveaux tests unitaires et l'ensemble des 2 816 tests moteur sont verts ; contrôles natifs sur les formations et les six parcours concernés.

## Lot 4 — implémentation

`CampaignQuestCatalog` contient 25 définitions actives : titres, catégories, contexte, lieu, récompense et projection. Le journal, le suivi (23 clés dont le principal et l'ancienne clé conservée) et les marqueurs d'objectifs de la carte utilisent ces définitions. `CampaignQuestGoals` fournit un objectif-compteur réutilisable et les conditions réelles de ses trois usages (temple, livres, quatre Arts) ; la logique de validation et d'attribution consomme les mêmes objectifs. La progression des Arts utilise une table commune de quatre faits, partagée par lecture en jeu et validation de la sauvegarde. Les états terminé, manqué, attente et à rendre utilisent une priorité unique ; les quêtes de la forêt continuent de projeter les faits de leur écosystème, des saisons et des passages, sans nouveaux compteurs ni duplication de leur état. Les cinématiques déclenchent encore leurs événements narratifs spécifiques. Les cinq parcours natifs expérience, lentilles, bibliothèque, Faille et laboratoire passent.

## Lot 5 — implémentation

`DialogueCursor<T>` fournit une séquence paginée unique et signale une seule fin de dialogue. Les interactions de ville, d'hôtel, la classe commune d'arrivée cinématique, les livres, la découverte de la prière et la scène post-combat du Fantôme l'utilisent. Chaque scène conserve son propre contexte, portraits, gestes, choix, rythme de révélation et conséquences ; aucune récompense n'est déclenchée par le simple rendu. Les autres séquences spécifiques (combat scripté, scène complexe de l'Œil, déplacement des personnages) réutilisent déjà leurs moteurs et restent orchestrées par leurs scripts narratifs, qui ne sont pas réécrits en masse. `InteractionApproach` centralise les candidats d'approche circulaire du camp, de la ville et de l'hôtel, avec les mêmes rayons, échantillonnages et pathfinders. Les six salles, les neuf parcours ciblés, les dialogues rejouables, l'hôtel, la capitale et les commandes joueur restent vérifiés.

## Lot 6 — contrats cartographiques et optimisation mesurée

`MapContentContract` fournit les validations communes des dimensions, des identifiants uniques et des indices de calque ; les chargeurs du temple et de No’Ooluth les consomment. Les validations des décors du temple utilisent un index d'identifiants plutôt qu'une recherche linéaire par élément. Aucun masque ni raccord graphique n'est modifié. `NoOoluthTerrain` conserve sa liste régionale en lecture seule et permet une recherche directe par identifiant : pas de copie des régions à chaque affichage. Le suivi des quêtes calcule la priorité active une seule fois ; l'atlas, le marqueur du monde et son trajet partagent désormais la projection rafraîchie aux points d'actualisation existants (checkpoint, changement de saison et sélection), avec les mêmes restrictions de révélation et d'accès.

Mesure dans Godot Linux headless, code natif C# compilé, réchauffement initial identique, 2 000 appels par opération, compteur d'allocations managées sur le même thread :
- Projection du suivi de quêtes : **1 376 000 → 384 000 octets** (−72,1 %), ordre comparé à l'existant.
- Recherche du libellé de région : **288 000 → 0 octet**, identité des régions vérifiée.
- L'actualisation du marqueur de quête et l'inaccessibilité d'une quête en attente sont exercées par la preuve du registre et de la carte.

Ce ne sont pas des mesures de GPU, de mémoire vidéo ou de fréquence d'images Windows. Un essai visuel/performance sur exécutable Windows est nécessaire avant d'affirmer un gain de fluidité.

## Contrat de reprise des menus (ASTRA)

La présentation peut consommer `QuestRegistry`, `NativePrologueInventory`, `EffectiveStatsFor`, `GearBonuses`, `ForestGearItems` et les commandes de commerce/équipement existantes. Ne pas recopier une formule de combat ni décider un équipement dans le rendu.
Pour une future prévisualisation d'équipement, préparer un seul calcul sans mutation des sauvegardes qui emprunte exactement les règles réelles de `EquipForest` / `UnequipForest` (par exemple à partir d'une copie du snapshot). La clé d'une pièce équipée est le GUID d'instance, pas la définition. Tester un transfert de bague entre deux personnages dont le receveur porte encore l'anneau de la Faille, comparer les deux plafonds et ressources, annuler puis confirmer, sauvegarder/recharger et contrôler que la Breloque de l'empereur ne peut pas être transférée à Mina. Ce contrat n'implémente pas une proposition de menu ou un nouveau design.

## Bilan de vérification

Les six lots sont testés localement ; 2 816 tests unitaires du domaine/application moteur réussis (dont quatre tests nouveaux sur catalogue, variantes et statuts). Les neuf scénarios natifs de la version finale ont réussi : expérience, registre de quêtes, six annexes, 34 secteurs et 38 raccords de la forêt, douze traversées exclusives, parcours complet du camp et retour, laboratoire/Guette-vase, cartographie et sauvegardes. Les autres preuves ont été exécutées sur chaque lot avant le commit suivant. Ne pas confondre ce bilan Linux headless avec une compilation Windows ni une validation graphique. Les menus, la DA et la géométrie des cartes sont inchangés. La branche de travail doit être réconciliée avec la dernière version validée d'ASTRA avant publication.
