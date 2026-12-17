# Prototype : Atlas classique du Porteur

Expérience locale sur la branche de travail Infinite Way. Ni fusion, ni déploiement. Les autres héros et leurs prérequis, ainsi que l’ordre des paliers héroïques, ne changent pas.

- L’Atlas classique affiche cinq voies par dix rangs. Les deux futures voies et les rangs 6 à 10 sont visibles sous forme de cercles vides non interactifs. Les colonnes 5 et 10 se distinguent par des cercles plus grands et un contour doré, sans libellé de catégorie. Seuls les cinq premiers rangs sont jouables, à raison d’une sélection par rang sans prérequis de colonne.
- Contre-garde reste innée. Frénésie demande les cinq rangs classiques ; Dernier serment conserve son rang héroïque. Chaque point conserve le bonus à toutes les caractéristiques, aussi hors combat.
- Hyper attentif dépend d’un vrai changement de rang, pas du déplacement visuel de Bond. Garde collective accorde 3 points de garde aux autres alliés survivants sur l’interception normale (pas la riposte, pas Dernier serment). Partage et Garde solidaire lisent les rangs réels, quelle que soit la sélection du rang 2. Un coup absorbé uniquement par la garde n’active pas Garde solidaire.
- Les coups de Rafale accordent chacun un cumul Déchaîné si des PV ou de la garde sont effectivement retirés, sans dépasser cinq cumuls ; la prévision applique la même progression si les impacts réussissent.
- Les aides d’écran présentent séparément le coût de progression des paliers et les synergies facultatives.

Validation technique : `PorteurAtlasPrototypeTests` énumère 243 combinaisons complètes, incluant la voie vers Frénésie et Dernier serment. Les scénarios du moteur et du navigateur servent à vérifier les interactions ; ils ne suffisent pas à établir un équilibrage statistique.
