# Travailler dans ce dépôt

Le jeu s’appelle **Le tome des silences - Infinite way**. Ce n’est pas le livre *Le Regard d’Élise*. Ne renomme pas les identifiants techniques, le dépôt, les services, les ports, les bases ou les routes pour refléter le nom public sans demande distincte.

## Avant de changer quoi que ce soit

1. Vérifie la branche réellement demandée, le statut du worktree et la tête distante. Pour Infinite Way, le point de départ normal est `origin/develop`, pas `main`. Ne travaille pas sur un worktree utilisateur sale et ne réinitialise pas son contenu.
2. Ouvre le [portail documentaire](docs/README.md), puis la SFD et les sources citées. Le code et les tests établissent l’existant. Une maquette, un brouillon narratif ou une ancienne version ne suffisent pas à déclarer une fonctionnalité livrée.
3. Isole le travail dans un worktree propre. Évite les branches en parallèle pour le même livrable ; si nécessaire, crée une branche dérivée directement de la branche de travail. Ne force pas de push et ne supprime pas de développement pour résoudre un conflit.
4. Si le besoin change une règle, documente la décision et adapte le code et les tests ensemble. Marque clairement ce qui est proposé, vérifié statiquement ou testé en exécution.

## Invariants de travail

- Pour tout nouveau visuel ou toute refonte, appliquer la [charte du Gothique des Veilles](docs/reference/gothique-des-veilles.md) et vérifier le rendu en contexte avant intégration. Une dérogation visuelle doit être validée par Thomas et documentée.
- Voir les [règles de design](docs/reference/regles-de-design.md) avant de toucher à l’exploration, à l’UI ou à la DA. Ne pas réintroduire la grille, l’ancien Atelier ou un moteur TRPG.
- Le Catalog possède les définitions ; le Game Engine tranche les actions en cours de run ; Player possède le compte et la progression durable. Le client présente et rejoue les résultats. Ne duplique pas une règle d’autorité pour alléger un écran.
- Le [client natif Godot .NET](docs/reference/client-natif-windows.md) et son exécutable Windows x64 sont la seule cible joueur et la seule distribution active. Le client web retiré est consultable dans l’historique ; ne le réintroduis pas comme dépendance ou point d’entrée du jeu. Ne retire pas une donnée ou un environnement serveur actif en modifiant la distribution. Garde des contrôles lisibles à la souris et au clavier. Pas de chantier mobile sans demande.
- Les assets issus de maquettes ne sont intégrés que lorsque leur lot est validé. Pour toute nouvelle identité de combat, fournir une figurine WebP dédiée conforme aux [Figures du Palais](docs/reference/combat-illustre.md). Les règles des atlas de carte et des autres ressources restent distinctes : voir [génération d’unités](docs/reference/generation-unites.md).
- Ne présume pas une exigence de rétrocompatibilité tant qu’elle n’est pas demandée. Cela n’autorise pas à supprimer ou réinitialiser une base, des sauvegardes, ni des données utilisateur.
- Ajoute des tests pour le code destiné à rester. Garde les expériences temporaires isolées et ne maquille pas la couverture en excluant du code de production. Vérifie le chemin réellement emprunté par le joueur et précise ce qui repose sur des fixtures.

## Versions et livraison

Pas de PR, fusion ou déploiement vers `develop`, `integration` ou `main` sans l’autorisation explicite requise pour l’action et la cible. Un push sur la branche de travail n’est pas une fusion ni une preuve de CI verte. Lis [les workflows et les règles de livraison](docs/reference/verification-et-livraison.md) avant toute promotion.

Après une PR **effectivement fusionnée dans `develop`**, supprime sa branche source seulement si elle appartient à `ThomasZadikian/lepopee-des-silences`, pointe toujours sur le commit source fusionné et n’est utilisée par aucune autre PR ouverte. Ne supprime jamais `develop`, `main` ni une branche d’archive.

Dans le bilan, donne la branche et le commit vérifiés, les tests réellement exécutés et les limites. Distingue clairement push, résultat de CI, fusion et déploiement.
