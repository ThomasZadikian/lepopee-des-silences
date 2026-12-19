# SFD-010 · Joueur, session et traversée

> **État de la branche :** le lanceur local publie la boucle du Hall et ouvre les traversées normales. Avec le Catalogue vide en configuration brouillon, elles restent suspendues. Voir le [statut du Catalogue](../reference/reconstruction-catalogue.md).

**Périmètre :** parcours Web PC de la connexion à la reprise d’une traversée dans *Le tome des silences - Infinite way*.

## Entrer dans le Palais

| Point d’entrée | Comportement |
| --- | --- |
| `/` | Ouvre le Seuil si une session et un personnage sont déjà sélectionnés ; sinon, ouvre la connexion ou le choix du personnage. |
| `/connexion`, `/inscription`, `/verification-email` | Accès au compte et étapes d’inscription ou de vérification. |
| `/securite/mfa/configuration`, `/securite/mfa` | Configuration ou vérification MFA suivant l’état renvoyé par Player. Le parcours de connexion distingue la session finale du défi intermédiaire. |
| `/mot-de-passe-oublie`, `/reinitialisation-mot-de-passe` | Demande puis utilisation du lien de réinitialisation. La disponibilité d’un courriel dépend de la configuration de l’environnement. |
| `/personnages` | Sélection ou création d’un personnage. On donne un nom au nouveau Porteur sans choisir de classe. Tous les rôles sont envoyés au Seuil, y compris Developer et Administrator. |
| `/compte` | Page de compte, distincte du carnet de jeu. |
| `/palais`, `/run/:runId?` | Seuil, puis traversée. Une route exigeant un personnage renvoie à la sélection si aucun n’est sélectionné. |

Player est propriétaire du compte, des personnages et de leur état permanent. Le serveur fixe la classe du personnage créé ; le menu ne propose ni classes verrouillées ni changement de classe au départ. Voir [le Porteur](060-porteur-et-talents.md). Le nom public étiquette les courriels et les nouvelles inscriptions MFA par défaut ; un émetteur TOTP explicitement configuré est prioritaire. Ce libellé ne change ni les secrets ni la vérification des codes. Le jeton d’accès est tenu en mémoire par le client ; une nouvelle navigation peut restaurer la session via le rafraîchissement et le cookie de session, sans stocker le jeton d’accès dans le stockage local. Le personnage sélectionné est conservé dans le stockage de session de l’onglet. L’Île des développeurs n’est plus l’écran de départ : elle est accessible depuis le Hall via les DevTools. À la fin de l’essai, **Retour au Hall** réouvre la traversée qui l’a lancé.

## Démarrer, suspendre, reprendre

1. Au Seuil, démarrer une traversée pour le personnage sélectionné ou reprendre une traversée ouverte. Le Game Engine possède la traversée, ses PV/PM, ses événements et son état courant, et relit le profil de départ côté serveur.
2. En exploration, **Pause → Sauvegarder et quitter** suspend la traversée à son état courant. Le point sûr exige une traversée active, une salle en exploration libre, aucun combat actif et aucune récompense en attente. Aucun boss n’est exigé pour sauvegarder.
3. **Quitter la salle**, quand l’option est présentée, n’est pas une sauvegarde de la position courante : le serveur revient à l’instantané d’entrée et suspend la traversée. Le serveur refuse notamment cette opération en combat ou avec une offre de récompense en attente.
4. **Abandonner la traversée…** est une action destructrice distincte, protégée par une confirmation dans l’interface. Ne pas la présenter comme une suspension ou une déconnexion.
5. Les sauvegardes des anciens modes ne constituent pas une exigence de compatibilité. Ne pas promettre la reprise d’une sauvegarde TRPG ni recommander une remise à zéro pour un problème de connexion.

Une fois la **nouvelle traversée normale** créée par le moteur, le Seuil joue **L’Ouverture du Palais** (V3, 1080p à 60 images/s, 13,95 s hors dialogue), y compris après confirmation de l’abandon d’une ancienne traversée. Une reprise, un rechargement, l’Île des développeurs ou une création refusée ne déclenchent pas le film. Sa fin naturelle, **Passer l’introduction** ou Échap ouvrent la salle d’entrée ; l’annonce de loi et météo ne se montre qu’ensuite. À 6,45 s, sur l’écran des quatre portraits, la vidéo se met en pause pour un échange de test `PLACEHOLDER` entre les quatre protagonistes, puis reprend à la même image. La première réplique n’affiche aucun rappel ; les suivantes montrent seulement la réplique précédente. Si le média est indisponible, l’échange reste lisible sur fond fixe. Échap permet toujours de passer la scène, dialogue compris. Sans animations ou avec une préférence de mouvements réduits, le Seuil ouvre directement la traversée. Le [passage entre deux salles](020-exploration-et-evenements.md) reste une vidéo distincte.

## Accès de développement

- Les **DevTools** accompagnent la traversée active en exploration et en combat, qu’elle parte du Seuil (mode normal) ou de l’Île. Il faut une compilation de développement avec les outils activés et un compte Developer ou Administrator. Chaque commande serveur vérifie aussi l’environnement Development, le jeton local et le propriétaire de la traversée. Une mutation est refusée si la traversée est suspendue ou résolue.
- L’ajout d’un sort ou d’un objet via le panneau modifie l’instantané ou la Besace de la traversée, pas directement le profil permanent. Si les outils sont utilisés dans une traversée normale, les conséquences de ses actions et les règles usuelles de progression peuvent s’appliquer à la base locale.
- **Réinitialiser** depuis l’Île ne remplace que la traversée de test concernée ; le Seuil ne réinitialise pas la sandbox ni la traversée normale.

### Combat d’essai sans catalogue

Si la campagne est suspendue, le développement local permet au propriétaire
Developer ou Administrator d’ouvrir le configurateur d’essai depuis l’Île.
Le même écran regroupe les talents du Porteur et un à trois adversaires, avec
leur type, niveau et rareté. Au niveau 2 ou plus, un mannequin ordinaire reçoit
une branche choisie ; un seul Grand mannequin (boss) est autorisé et conserve
sa propre branche. Mina et Élise complètent l’équipe, sans équipement ni objet.
L’option **Équipe renforcée** sélectionne le banc à 220 PV de base pour le Porteur
au lieu de 100, avant les talents ; elle ne dépend pas du choix d’ennemis.
Le serveur valide l’ensemble avant de remplacer un combat d’essai. Ce mode ne
remplace ni la sauvegarde normale ni la sandbox de l’Île ; il ne modifie ni le
butin ni la progression du compte.

## Vérification fonctionnelle

- Sans session, ouvrir directement `/run` : connexion obligatoire ; avec session sans personnage, retour au choix du personnage.
- Choisir un personnage, ouvrir le Seuil, démarrer une traversée normale, choisir un nœud, résoudre l’événement, puis sauvegarder à un point sûr. Reprendre et confirmer que la progression est conservée.
- En développement, contrôler le bouton DevTools sur le plateau et en combat pour les deux modes, puis vérifier son absence avec un compte Player et le refus serveur sur une traversée d’un autre compte.
- Ouvrir Pause hors résolution et vérifier le comportement de la confirmation d’abandon : annuler ne doit ni suspendre ni terminer la traversée.
- Depuis un événement, vérifier séparément que la poursuite du parcours n’est pas remplacée par une sortie silencieuse. Les cas de refus de sauvegarde sont aussi vérifiables côté domaine.

## Sources de vérité

- [Navigation et garde de session](../../apps/game-client/src/app/router/index.ts), [session](../../apps/game-client/src/features/account/authSession.ts), [choix du personnage](../../apps/game-client/src/pages/CharacterSelectionPage.vue), [Seuil](../../apps/game-client/src/pages/ThresholdPage.vue).
- [Commandes de traversée](../../services/game-engine/src/Leds.GameEngine.Api/Controllers/RunsController.cs), [agrégat Run](../../services/game-engine/src/Leds.GameEngine.Domain/Runs/Run.cs), [lecture du profil de départ](../../services/player/src/Leds.Player.Application/Players/GetPlayerRunSnapshotQueryHandler.cs).
- [Test de garde d’accès](../../apps/game-client/src/app/router/authRoutes.test.ts), [contrôles de traversée](../../apps/game-client/src/pages/RunPage.controls.test.ts), [SFD-050 · Carnet](050-interface.md).

## Préparer une nouvelle traversée au Portail

L’écran **Au seuil du Palais** distingue **Reprendre la traversée** d’un nouveau départ. Il n’offre plus de préparation de Lanterne du seuil depuis le retrait des paliers de danger. La reprise conserve l’état déjà enregistré et ne modifie ni les compétences ni la tenue.
