# Prototype : Atlas classique du Porteur

Expérience locale sur la branche de travail Infinite Way. Ni fusion, ni déploiement. Les autres héros et leurs prérequis, ainsi que l’ordre des paliers héroïques, ne changent pas.

- Une sélection par rang classique jouable, sans prérequis de colonne. Les rangs 1 à 4 sont des modificateurs ; le rang 5 ouvre une technique. Les emplacements réservés sont toujours consultables sans modifier la progression.
- Contre-garde reste innée. Frénésie demande les cinq rangs classiques ; Dernier serment conserve son rang héroïque. Chaque point conserve le bonus à toutes les caractéristiques, aussi hors combat.
- Hyper attentif dépend d’un vrai changement de rang, pas du déplacement visuel de Bond. Garde collective accorde 3 points de garde aux autres alliés survivants sur l’interception normale (pas la riposte, pas Dernier serment). Partage et Garde solidaire lisent les rangs réels, quelle que soit la sélection du rang 2. Un coup absorbé uniquement par la garde n’active pas Garde solidaire.
- Les coups de Rafale accordent chacun un cumul Déchaîné si des PV ou de la garde sont effectivement retirés, sans dépasser cinq cumuls ; la prévision applique la même progression si les impacts réussissent.
- Les aides d’écran présentent séparément le coût de progression des paliers et les synergies facultatives.

Validation technique : `PorteurAtlasPrototypeTests` énumère 243 combinaisons complètes, incluant la voie vers Frénésie et Dernier serment. Les scénarios du moteur et du navigateur servent à vérifier les interactions ; ils ne suffisent pas à établir un équilibrage statistique.
