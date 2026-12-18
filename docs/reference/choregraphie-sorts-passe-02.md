# Chorégraphie des techniques — passe 2

Suite du [pilote de chorégraphie](pilote-choregraphie-sorts.md). La version jouable reste
une couche de présentation des événements du combat : pas de modification des actions,
leurs cibles, les dégâts, les dates de révélation ou leurs dialogues.

## Porteur

- **Rafale** : préparation brève ancrée à la silhouette, ouverture, retour et
  dernière entaille. L'éclat et les étincelles de lame ne suivent que le
  résultat confirmé sur leur destinataire. Une esquive ne joue pas un faux
  coup. Une absorption intégrale s'annonce comme une parade.
- **Bond et Bond de rang** : appui au sol, ruban dans le mouvement de saut existant,
  réception sur les cibles effectivement entamées ; l'écho de groupe suit la
  révélation séquentielle. Pas de déplacement ajouté à celui du moteur.
- **Ripostes de Contre-garde** : reflet le long de la lame depuis le Porteur,
  puis entaille distincte pour la première, la seconde et l'ouverture différée.
  Le déplacement de protection et le moment de la riposte restent ceux du replay.

## Mina

- **Temps dérobé** : les aiguilles s'arrêtent au lancement et une onde fine traverse
  le sol. Le repère et l'arrêt du mouvement d'attente ne concernent que les unités
  vivantes dont le replay confirme l'état *Temps figé*. La portée temporaire de Mina
  n'est pas un gel. La reprise n'apparaît qu'à la disparition réelle de cet état
  sur une unité vivante. Les dégâts, les changements de rang et leurs signaux
  continuent normalement. Le cadran et les repères statiques ne dépendent pas de l'atlas.

## Mina

- **Écho sentinelle** : la miniature rejoint l’épaule de la vraie cible, puis
  reste comme repère. La détonation différée est distincte du marquage. Les
  explosions principales, propagées et de miniature ont des silhouettes et des
  couleurs différentes, et ne partent que sur les événements correspondants.
- **Recomposition** : l’écho prend son élan ; les fragments et les coutures au
  sol forment une cage uniquement sur une immobilisation confirmée.
- **Sillage d’or** : l’apparition rejoint le destinataire confirmé. Trois
  sorties se lisent séparément : montée dorée du soin, chute de braises et
  ailes défensives sur Mina. Aucune protection n’est déduite des PV affichés.

Les ajouts se replient vers le rendu précédent si l'atlas d'appui est absent.
Le mode mouvement réduit conserve les signaux statiques. Les GIFs de validation
sont capturés dans le client à partir de scénarios à réponses HTTP contrôlées :
la preuve couvre le rendu et le respect du journal, pas une campagne connectée.
