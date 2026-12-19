# Équilibrage du Hall · Palais vivant · 19 décembre 2026

## Méthode

Quatre séries de 18 traversées, deux par état dans chacune. Les commandes HTTP passent par Player, Catalog et Game Engine avec trois bases PostgreSQL 16.16 isolées. Le moteur choisit les graines. Les tirages supplémentaires d’un état déjà testé deux fois sont abandonnés avant le premier nœud et exclus. Une tentative s’arrête à la défaite ou au retour dans le Hall après le Palier. Le duel scénarisé de Him’Lit ne compte pas comme une défaite de campagne.

Comptes locaux avec inscription, courriel validé en base, authentification multifacteur et personnage neuf. Aucune modification des statistiques, de la carte, des rencontres ou de l’issue des combats. Les instantanés initiaux des quatre héros donnent respectivement 110, 95, 120 et 90 PV pour le Porteur, Mina, Thomas et Mané. Aucun achat, dépense de talents, changement d’équipement ou consommation manuelle d’objet. Les comptes de test sont distincts pour les deux versions modifiées. Les parcours privilégient le repos et la sortie principale. La stratégie choisit la première option narrative disponible hors musique et buffet.

- **Exploration**. Utiliser les techniques natives, concentrer les attaques sur les adversaires affaiblis, soigner avec Mané et avancer en cas de portée insuffisante. Mina peut gaspiller Rémanence sur une immunité.
- **Référence**. Même moteur, choix entre attaque et technique selon les affinités, la possibilité d’achever la cible et la menace des Porteurs de Plateau. Cette stratégie est conservée pour les deux séries suivantes.
- **Groupes**. Appliquer les coefficients de la [SFD combat](../sfd/030-combat.md#groupes-de-campagne-du-hall) aux ennemis du Hall utilisant un profil de campagne. Ils ignoraient les ajustements historiques réservés aux profils sans talents. Les trios cumulaient trois réserves de PV et trois actions par tour.
- **Finale**. Conserver ces coefficients et réduire la puissance magique de Révérence d’effroi de 16 à 8. Son effet de zone s’ajoute à une guérison et à un bonus de dégâts. La mise à jour du Catalogue ne renouvelle que la version de cette technique. Sa publication est nécessaire sur un environnement existant.

## Résultats

Les colonnes du Majordome indiquent les victoires sur les rencontres observées à chaque niveau. Une équipe peut tomber avant de le rencontrer. La médiane porte sur les victoires de combat hors duel, Hall et Palier confondus. Les étapes de repos ne sont pas des victoires.

| Série | Essais | Médiane des victoires | Majordome niv. 1 | Majordome niv. 2 | Palier atteint | Retour au Hall |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Exploration | 18 | 1,0 | 1/6 | 0/6 | 0 | 0 |
| Référence | 18 | 2,0 | 2/10 | 0/7 | 0 | 0 |
| Groupes | 18 | 3,0 | 11/11 | 1/7 | 3 | 2 |
| Finale | 18 | 3,5 | 10/12 | 4/6 | 5 | 5 |

Les PV perdus lors de la première Révérence avant toute décision sont relevés dans le compteur de dégâts de la première projection. Les combats où la technique ne figure pas encore dans ce compteur sont exclus de cette mesure.

- Groupes · 7 impacts de groupe observés, médiane 199 PV, maximum 242 PV.
- Finale · 5 impacts de groupe observés, médiane 96 PV, maximum 102 PV.

## Détail par ambiance

Nombre de victoires hors duel pour chaque essai. P indique une arrivée au Palier et R un retour au Hall après les cinq étapes du Palier. Les identifiants abrégés permettent de distinguer les essais de la dernière série dans les traces locales.

| Ambiance | Exploration | Référence | Groupes | Finale | Traversées finales |
| --- | --- | --- | --- | --- | --- |
| Ordinaire | 1 et 2 | 2 et 2 | 2 et 1 | 4 et 2 | b793c3ba · 7a6690cb |
| Deuil | 1 et 2 | 2 et 2 | 10 P et 6 | 11 R et 11 R | 01bd866b · a35ee7b6 |
| Fête | 1 et 1 | 2 et 2 | 4 et 1 | 2 et 11 R | b8dab0ef · 1256340b |
| Mélancolique | 4 et 2 | 1 et 2 | 5 et 4 | 4 et 11 R | c19eec76 · 18858eea |
| Hostile | 1 et 0 | 2 et 2 | 1 et 3 | 3 et 2 | 05e53841 · 60871df5 |
| Assoupi | 1 et 0 | 2 et 2 | 2 et 2 | 3 et 5 | e8edeea9 · 66f25a4c |
| Curieux | 1 et 1 | 1 et 3 | 2 et 11 R | 3 et 2 | 8dd8f1ff · 8707da7d |
| Bienveillant | 1 et 2 | 1 et 1 | 6 et 11 R | 5 et 3 | 39f4f0e4 · 5332776d |
| Oublié | 1 et 1 | 1 et 1 | 3 et 3 | 1 et 11 R | 2419fd4e · e89d57fb |

## Limites

Les tirages diffèrent entre les séries. Les niveaux du Majordome, les raretés, le climat, les lois, la composition et l’ordre des adversaires varient. Deux observations par version et par ambiance ne permettent pas de classer les états par difficulté. La stratégie privilégie le combat direct et ne reproduit pas toutes les décisions d’un joueur humain. Ces résultats ne fixent pas un taux de réussite cible.
