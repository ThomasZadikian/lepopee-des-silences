# Équipements et consommables — échelle de campagne V3

Décision du 2 janvier 2027 : la puissance d'un équipement dépend du moment où il peut être obtenu ET de sa rareté. Les deux axes sont indépendants. Une pièce possède une fiche fixe à son palier, elle ne grandit pas automatiquement quand on dépense un talent. Ne pas appliquer de multiplicateur de rareté à ce premier lot sans décision ultérieure : la Breloque conserve son effet particulier.

## Budget de progression

Cinq attributs principaux, 500 points nus au niveau 1 ; +10 % par talent investi. Les PV, PM, Focus, garde et esquive sont hors du total. On ajoute le bonus de la pièce à la fiche **après** la progression des talents, jamais avant puis une seconde fois en combat.

Un protocole pour les futures régions : sélectionner le nombre de talents investi attendu à l'entrée de la région, définir un budget de tenue complète par rapport à la fiche nue de référence, le répartir par emplacement et rôle. Fixer la valeur au palier d'obtention (pas de niveau dynamique de l'objet), puis déterminer ultérieurement un multiplicateur de rareté. Exemple de référence initiale : 152/500 = 30,4 % de cinq attributs ; à 10 talents investis, 500 × 2 = 1 000, une nouvelle tenue à 30 % apporterait environ 300 points. Ce ratio est un outil de conception et non une formule automatique imposée aux équipements futurs.

## Premier lot

- Prologue : six pièces communes et une arme personnelle, 152 points au total, 100 PV et 45 PM ; distribution et rôle stables. Un personnage commence équipé et avec les nouvelles réserves pleines au démarrage d'une nouvelle partie. L'échange d'une pièce ne soigne jamais gratuitement.
- Temple : cape orientée protection (20 défense magique, 8 physique, 40 PV), vieille bague spécialisée +180 PV (coffre de la faille), Breloque non commune sans nouveau bonus brut : Perce-nuit +5 % dégâts et −10 % soins.
- No'Ooluth : pièces du cadeau d'explorateur plus puissantes à rareté commune, puis marché et récompenses locales. Les emplacements supplémentaires augmentent la puissance totale : une tenue optimisée complète, dont le porteur est niveau 1, atteint environ 777 points au cadeau et 861 au marché. À valider avec les futures rencontres de jungle ; ne pas auto-remplacer les pièces déjà portées.
- 48 définitions préexistantes recalibrées ; aucun objet fictif, icônes, identifiants, restrictions, conditions de quête, doublons et prix conservés. Les armes et protections sont multi-statistiques.

La source de vérité est EquipmentBalanceV3, liée au catalogue commun. Le modèle expose un palier distinct de Rarity. Le prix des anneaux et reliques de la boutique reste celui d'avant le changement d'échelle ; il ne découle plus d'un seuil de bonus numérique devenu obsolète.

## Consommables

| Objet | Ancien effet | V3 |
|---|---|---|
| Herbe médicinale | 20 PV | 180 PV |
| Herbe de mana | 15 PM | 75 PM |
| Pierre gravée verte | 15 PV par allié vivant | 120 PV par allié vivant |
| Pomme | 20 PV + 5 PM | 200 PV + 35 PM |
| Pierre rouge | +10 % attaque, 3 tours | Inchangé |
| Pierre bleue | −5 % dégâts magiques, 3 tours | Inchangé |
| Ciguë / fragment / champignon | États déjà définis | Inchangés |

Les soins sont absolus, plafonnés au maximum, sans résurrection ni consommation quand aucun effet n'est possible. Un consommable retrouve sa définition à partir de sa clé stable. Aucun changement de récompense, stock, prix ou acquisition.

Apaisement hors combat : 100 PV à la place de 10, coût 35 PM à la place de 7. Le soin est indépendant de Prière. La démonstration scénarisée reste gratuite ; utilisation réelle et cible contextuelle (rat) suivent le même coût, prévisualisation et contrôle d'accès. Les autres Arts et leur effet en combat ne sont pas modifiés.

## Migration et vérification

V3 : préserve la proportion de blessures et mana des sauvegardes V0 et V2, les K.O., les identifiants, l'équipement porté, les enregistrements d'expérience et les quêtes. Les anciens bonus sont conservés dans le catalogue seulement pour retrouver les plafonds de l'ancienne échelle et éviter une double conversion. Recharger une V3 ne rescale rien.

Tests : comparer les mêmes situations au niveau 1 sans et avec équipement, et vérifier que les ensembles futurs ne rendent pas les premières rencontres à nouveau dangereuses. Les valeurs de jungle sont provisoires, la rareté et l'économie de long terme restent à définir.

## Résultats de vérification

144 simulations de base (12 répétitions sur chacune des 12 combinaisons de rencontre/équipement) et 12 essais de Salamandre avec groupe partiellement blessé, soit **156 combats simulés**, sans objets ni talents, au niveau 1. Les répétitions ne constituent pas une estimation de difficulté humaine.

| Rencontre | Nu | Tenue de départ |
|---|---|---|
| Salamandre | 6–9 manches, jusqu'à 3 KO | 4 manches, aucun KO |
| Trois annexes | 7–8 manches | 5–6 manches |
| Fantôme | 5–6 manches | 4 manches |
| Loup (non tutoriel, Porteur seul) | 5–7 manches | 3–5 manches |

Salamandre avec tenue de départ, PV à 70 % et PM à 75 % : 12/12 victoires en 4–5 manches, parfois un allié termine à 70 PV sur 900. C'est une bonne zone de difficulté de test. Les sets de jungle battent la Salamandre en 3–4 manches ; le Guette-vase réel à trois héros se joue en 2–3 manches en simulation, à revoir lors de son propre équilibrage.

- 2 868 tests moteur et 475 tests catalogue réussis.
- Compilation Godot .NET locale réussie. Vérifications natives réussies : jeu depuis le titre jusqu'au camp/temple et retour, loup, carnet et utilisation des objets, sauvegardes anciennes, Arts des lentilles y compris le rat, hôtel et pomme, commerce et équipements réels de No'Ooluth.
- Salamandre avec les quatre héros réellement équipés en jeu hors écran : victoire en 13 commandes, retour scénarisé, gains et sauvegarde conservés. Le parcours de test vérifie l'entrée dans la grotte, la rencontre et les conséquences.
- Aucun export Windows ni publication dans ce candidat local.
- Les quatre rencontres d'annexes, la quête du Fantôme et sa cinématique de sortie, le laboratoire/Guette-vase réel et le rêve de Mina ont aussi été revérifiés sans erreur.
