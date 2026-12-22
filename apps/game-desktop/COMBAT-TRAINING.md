# Atelier tactique natif : tranche d'intégration

Cette scène séparée n'est ni un combat du Scénario ni le remplacement complet de l'atelier Web. Elle reprend quatre dispositions déjà définies dans l'atelier : mêlée, distance, magie et zone. Les gestes disponibles sont l'attaque de base, la garde de base (bouton « Se protéger »), le changement de rang et le passage du tour.

La partie d'exécution n'invente aucune formule de dégâts. Le combat est instancié par `DeveloperCombatTraining.Create`; les cibles viennent de `SideBattleTargeting`; les effets, l'initiative et l'IA sont résolus par `CombatSkillEffectResolver`, `SideBattleTurn` et `TacticalEnemyTurnDriver`. Le modèle d'entraînement ne déclenche ni persistance serveur, ni récompense. Les règles générales des autres commandes, armes, techniques et objets ne sont pas exposées ici.

Illustrations : figurines WebP de l'atelier et décor PNG/SVG de secours de l'Île (côté combat), reproduit depuis la palette et le SVG web ; il ne remplace pas le plateau Three.js en production. La présentation instantanée, sans séquençage de coups ni VFX, est volontairement limitée.

## Intégration dans le dépôt
Placer les fichiers CombatTraining.cs, CombatTrainingModel.cs, CombatTraining.tscn et CombatTrainingSources.props à la racine de apps/game-desktop, les décors générés dans assets/training, et les scripts dans scripts. Importer le fichier CombatTrainingSources.props dans InfiniteWay.csproj (sans recopier CanonicalCombat dans le dépôt). Il lie les sources de simulation au dépôt d'origine. Le dossier CanonicalCombat de la preuve autonome n'a besoin d'être généré que si le projet est détaché du dépôt.

Entrée de dev proposée : --training ; entrée test : --training-smoke. Le nom de scène est res://CombatTraining.tscn. Le bouton retour retourne à res://MainMenu.tscn si présent (sinon Camp.tscn).
