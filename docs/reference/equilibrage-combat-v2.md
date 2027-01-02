# Équilibrage combat — échelle de campagne v2

Décision Thomas du 2 janvier 2027 : fiche nue 500 points sur cinq attributs, budget commun ennemi 600. Rareté 600/800/950/1100/1250/1500 ; niveau des héros +10 % par talent ; courbe ennemie distincte (voir ci-dessous), arrondis par plus grands restes ; Focus indépendant. Les PV/PM suivent provisoirement le même coefficient ennemi, hors budget. Les deux mini-boss sont non communs niveau 2. La zone de campagne est activée de manière explicite via CombatRoster.CampaignBalance. L'ancien profil n'est conservé que pour les contrats historiques, entraînements techniques et relecture : ne pas mélanger leurs combattants avec une rencontre jouable.

## Autorité

CampaignCombatBalance (domaine) possède le tableau des fiches ennemies, la calibration des compétences et les fonctions de dégâts/soins/garde de campagne. Catalog fournit la définition ; TacticalCombatFactory installe les compétences ; le résolveur et les projections utilisent les mêmes calculs. Pour les effets fixes générés dynamiquement (jet de pierre, stalactite), recalibrer aussi la technique générée. Le profil actif est persisté comme marqueur typé ; aucune migration de base de données. Le compte historique n'est pas modifié ; le jeu natif restaure les anciens PV/PM proportionnellement et versionne ses nouveaux instantanés d'inventaire. Les talents investis augmentent les statistiques nues avant équipement et les plafonds de ressources ; ne pas appliquer un second bonus dans le combat.

Dégâts avant modificateurs = puissance × attaque/10 × 100/max(50,défense) au niveau 1 (plancher d'essai, à valider avant réglage final des niveaux). Soins/garde de sort = puissance × attaque magique/10, pourcentage inchangé. Attaque de base toujours physique quel que soit le personnage, y compris Hizumi (stabilité 200 en campagne). Les coûts PM sont fixes, 4 % de récupération par tour.

| Inné | Puissance | PM |
|---|---:|---:|
| Perce-nuit | 10 | 63 |
| Rémanence | 12 | 57 |
| Souffle de mana | 8 | 67 |
| Prière | 10 | 47 |

Autonomie niveau 1 : 4, 6, 6, 12 utilisations consécutives, respectivement, sans objet/recharge externe. La Salamandre utilise Aura brûlante de puissance 2 ; le Fantôme invoque un soldat à 35 % des statistiques effectives, sans second multiplicateur.

La totalité des autres coûts est exprimée dans CampaignCombatBalance.Skill, proportionnellement aux coûts innés révisés. Les équipements existants n'ont **pas** été recalibrés ; objets/Arts d'exploration et nouveaux bonus d'équipement sont le chantier suivant. Le Guette-vase est une fiche d'essai, non une nouvelle décision de bestiaire. Les rencontres de la campagne doivent toutes utiliser les nouvelles fiches avant publication. Le rêve reste scénarisé.

Le tutoriel conserve ses cinq étapes mais la victoire peut désormais survenir après la dernière leçon, en jouant de vraies actions et sans modification artificielle de la vitalité du loup.

## Vérification du candidat

- 2 868 tests unitaires moteur réussis, dont le contrat d'échelle, les six raretés, le mana inné, les attaques physiques et la persistance du profil.
- 54 simulations de combats au niveau 1, sans équipements, six graines par formation ; toutes gagnées par une stratégie de test orientée vers la survie. Salamandre : 6 à 9 manches, 0 à 3 KO selon la graine. Les simulations ne prouvent pas à elles seules la difficulté pour un joueur humain.
- 132 activations de compétences héroïques et 17 activations ennemies vérifiées dans la matrice de tests, y compris les rangs de talents. Les effets conditionnels gardent leurs tests dédiés.
- Parcours Godot natifs de formation, tutoriel du loup, quatre annexes, Salamandre et retour narratif, quête du Fantôme, titre/sauvegarde et expérience vérifiés localement. Pas de nouveau build Windows dans ce candidat local.
- Parcours du Guette-vase réel (victoire en 7 commandes, butin, sauvegarde) et rêve de Mina (défaite scénarisée, aucune altération de progression, retour hôtel) également vérifiés. Les anciens tests comparant des valeurs absolues ont été alignés sur la nouvelle échelle, sans supprimer les assertions de comportement.


## Courbe ennemie validée le 2 janvier à 18 h 06

| Talents acquis | Niveau | Bonus ennemi | Coefficient sur le budget de rareté |
|---:|---:|---:|---:|
| 0 | 1 | 0 % | 1,00 |
| 1 | 2 | 10 % | 1,10 |
| 2 | 3 | 40 % | 1,40 |
| 3 | 4 | 80 % | 1,80 |
| 4 | 5 | 120 % | 2,20 |
| 5 | 6 | 160 % | 2,60 |

La rareté et le coefficient de niveau se multiplient une seule fois. La courbe s'applique aux statistiques et aux PV/PM de la fiche commune, pas aux points de Focus ni à la garde initiale. À partir du cinquième talent, le dernier palier est conservé jusqu'à définition d'une progression supérieure ; aucune extrapolation inventée. L'Œil du rêve reste une fiche scénarisée, hors courbe. Les héros gardent +10 % par talent ; l'équipement reste additif et l'XP inchangée. Les rencontres du prologue (niveau 1–2) ne changent pas.

Exemple : budget épique niveau 4 : 1 100 × 1,8 = 1 980 ; Salamandre hypothétique 900 × 3,3 = 2 970 PV. Le véritable boss de la jungle reste à concevoir. Les cinq pièces rares des simulations étaient une hypothèse non implémentée. Les bases sont figées dans l'attente de tests manuels de Thomas.
