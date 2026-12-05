# SFD-010 · Joueur, session et traversée

**Périmètre :** parcours Web PC de la connexion à la reprise d’une traversée dans *Le tome des silences - Infinite way*.

## Entrer dans le Palais

| Point d’entrée | Comportement |
| --- | --- |
| `/` | Redirige vers le choix du personnage ; sans session, redirige vers la connexion. |
| `/connexion`, `/inscription`, `/verification-email` | Accès au compte et étapes d’inscription ou de vérification. |
| `/securite/mfa/configuration`, `/securite/mfa` | Configuration ou vérification MFA suivant l’état renvoyé par Player. Le parcours de connexion distingue la session finale du défi intermédiaire. |
| `/mot-de-passe-oublie`, `/reinitialisation-mot-de-passe` | Demande puis utilisation du lien de réinitialisation. La disponibilité d’un courriel dépend de la configuration de l’environnement. |
| `/personnages` | Sélection ou création d’un personnage. Un joueur est envoyé au Seuil ; les rôles Developer et Administrator sont envoyés à l’Île des développeurs. |
| `/compte` | Page de compte, distincte du carnet de jeu. |
| `/palais`, `/run/:runId?` | Seuil, puis traversée. Une route exigeant un personnage renvoie à la sélection si aucun n’est sélectionné. |

Player est propriétaire du compte, des personnages et de leur état permanent. Le nom public étiquette les courriels et les nouvelles inscriptions MFA par défaut ; un émetteur TOTP explicitement configuré est prioritaire. Ce libellé ne change ni les secrets ni la vérification des codes. Le jeton d’accès est tenu en mémoire par le client ; une nouvelle navigation peut restaurer la session via le rafraîchissement et le cookie de session, sans stocker le jeton d’accès dans le stockage local. Le personnage sélectionné est conservé dans le stockage de session de l’onglet. Une sandbox développeur ne correspond pas à la traversée normale du Seuil ; tester la progression réelle depuis `/palais`.

## Démarrer, suspendre, reprendre

1. Au Seuil, démarrer une traversée pour le personnage sélectionné ou reprendre une traversée ouverte. Le Game Engine possède la traversée, ses PV/PM, ses événements et son état courant, et relit le profil de départ côté serveur.
2. En exploration, **Pause → Sauvegarder et quitter** suspend la traversée à son état courant. Le point sûr exige une traversée active, une salle en exploration libre, aucun combat actif et aucune récompense en attente. Aucun boss n’est exigé pour sauvegarder.
3. **Quitter la salle**, quand l’option est présentée, n’est pas une sauvegarde de la position courante : le serveur revient à l’instantané d’entrée et suspend la traversée. Le serveur refuse notamment cette opération en combat ou avec une offre de récompense en attente.
4. **Abandonner la traversée…** est une action destructrice distincte, protégée par une confirmation dans l’interface. Ne pas la présenter comme une suspension ou une déconnexion.
5. Les sauvegardes des anciens modes ne constituent pas une exigence de compatibilité. Ne pas promettre la reprise d’une sauvegarde TRPG ni recommander une remise à zéro pour un problème de connexion.

## Vérification fonctionnelle

- Sans session, ouvrir directement `/run` : connexion obligatoire ; avec session sans personnage, retour au choix du personnage.
- Choisir un personnage, ouvrir le Seuil, démarrer une traversée normale, choisir un nœud, résoudre l’événement, puis sauvegarder à un point sûr. Reprendre et confirmer que la progression est conservée.
- Ouvrir Pause hors résolution et vérifier le comportement de la confirmation d’abandon : annuler ne doit ni suspendre ni terminer la traversée.
- Depuis un événement, vérifier séparément que la poursuite du parcours n’est pas remplacée par une sortie silencieuse. Les cas de refus de sauvegarde sont aussi vérifiables côté domaine.

## Sources de vérité

- [Navigation et garde de session](../../apps/game-client/src/app/router/index.ts), [session](../../apps/game-client/src/features/account/authSession.ts), [choix du personnage](../../apps/game-client/src/pages/CharacterSelectionPage.vue), [Seuil](../../apps/game-client/src/pages/ThresholdPage.vue).
- [Commandes de traversée](../../services/game-engine/src/Leds.GameEngine.Api/Controllers/RunsController.cs), [agrégat Run](../../services/game-engine/src/Leds.GameEngine.Domain/Runs/Run.cs), [lecture du profil de départ](../../services/player/src/Leds.Player.Application/Players/GetPlayerRunSnapshotQueryHandler.cs).
- [Test de garde d’accès](../../apps/game-client/src/app/router/authRoutes.test.ts), [contrôles de traversée](../../apps/game-client/src/pages/RunPage.controls.test.ts), [SFD-050 · Carnet](050-interface.md).
