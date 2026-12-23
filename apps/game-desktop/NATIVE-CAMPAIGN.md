# Session de campagne native (contrat local)

`NativeCampaignSession` accepte seulement une traversée `Normal` déjà construite par le propriétaire de la carte. Elle n'active ni le Hall ni le Palier, ne change pas la rencontre du loup, et ne lit aucune sauvegarde historique.
`BeginNextEncounterAsync` préserve les anciens reçus, offres et événements si le propriétaire de la carte ouvre un nouveau combat après résolution du précédent. Le propriétaire fournit les ports Catalog/Profile locaux et les événements d’ouverture déjà résolus par le moteur. `Create` n’écrase jamais un fichier existant ; `Resume` recharge l’état courant sans rejouer l’IA, les impacts ni l’ouverture. `SendAsync(requestId, order)` et `SelectRewardAsync(requestId, choiceId)` appellent les mêmes handlers C# que l’ancien client.

La sauvegarde atomique comprend le Run du mapper existant, les offres (y compris les choix sélectionnés), les événements d’intégration en attente, la révision et le reçu de la dernière commande. Une commande différente avec le même ID ou une session périmée est refusée ; le dernier reçu peut être rejoué sans nouveau calcul. Aucun appel de crédit Player n’est effectué depuis la transaction : le propriétaire futur du profil local doit traiter durablement les événements en attente avec déduplication par CombatId. La somme calculée par le moteur figure dans l’offre ; ne pas prétendre avoir crédité un compte global sur cette base.

Test isolé (dossier temporaire supprimé après exécution) :
```
godot --headless --path . res://NativeCampaignSmoke.tscn
```
Il utilise un Catalogue fixture pour un seul objet et le vrai moteur pour les tours, la fin de combat, le butin et la consommation de l’offre. Il ne valide pas les contenus de campagne, les scripts de boss, ni les profils/comptes Player.
