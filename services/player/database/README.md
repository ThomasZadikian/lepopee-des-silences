# Base Player

[`player-db-v1.0.0.sql`](player-db-v1.0.0.sql) représente la **baseline historique** `InitialV1_0_0`, pas le schéma complet de la branche actuelle. Le démarrage local et la livraison utilisent les [migrations EF Core versionnées](../src/Leds.Player.Infrastructure/Persistence/Migrations), pas l’application manuelle de ce fichier sur une base existante.

Les prochaines évolutions se font avec une nouvelle migration et son snapshot cohérent. L’absence d’objectif rétrocompatible n’autorise pas à supprimer une base ou des profils. Voir [migrations locales](../../../docs/quality/migrations-locales.md) et [vérification et livraison](../../../docs/reference/verification-et-livraison.md).
