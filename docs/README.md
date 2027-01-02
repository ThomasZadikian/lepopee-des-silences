# Documentation de référence

> **Candidate de décommissionnement :** voir [le périmètre et les contrôles](technical/decommission-palais.md). Les documents Hall/Palier de l’ancien Palais sont historiques ; ne pas les réutiliser comme catalogue de contenu actif.

**Le tome des silences - Infinite way** est le jeu ; le livre *Le Regard d’Élise* demeure un projet distinct. Ce corpus décrit les sources, pas un environnement déployé. Les SFD documentent aussi les comportements du client historique conservés comme référence : leur présence ne certifie pas qu’ils sont tous raccordés à l’exécutable.

## Point d’entrée

- Pour lancer l’exécutable Windows : [README racine](../README.md).
- Pour intervenir sur le dépôt : [AGENTS.md](../AGENTS.md).
- Pour retrouver le code ou les ressources de l’ancien client : [Retrait du client web](reference/decommission-web.md).
- Pour voir ce qui change à chaque version : [notes de version d’Infinite Way](patch-notes/README.md).
- Pour vérifier une règle : ouvre la SFD concernée et suis ses liens vers le code et les tests. Les références transverses expliquent les contraintes de production et de livraison.

## SFD du jeu

| SFD | Ce qu’elle couvre |
| --- | --- |
| [010 · Compte et traversée](sfd/010-compte-et-traversee.md) | Accès, personnage, seuil, états d’une traversée, progression de compte et sandbox. |
| [020 · Exploration et événements](sfd/020-exploration-et-evenements.md) | Graphe, Hall, portes, choix, PNJ, lois et interactions du décor. |
| [030 · Combat](sfd/030-combat.md) | Rencontres, initiative, rangs, cibles, actions, effets et issues. |
| [040 · Progression et équipement](sfd/040-progression-et-equipement.md) | Butin, commerce, sac, équipement, sorts et progression. |
| [050 · Interface](sfd/050-interface.md) | Carnet, chapitres, menus de traversée et de combat, écran de test et priorités d’interaction. |
| [060 · Porteur et talents](sfd/060-porteur-et-talents.md) | Classe fixe, Contre-garde, cinq rangs, Frénésie et Dernier serment en traversée ou dans l’atelier. |
| [070 · Talents ennemis](sfd/070-talents-ennemis.md) | Niveaux, branches et talent final du Mannequin d’essai. |
| [080 · Grand mannequin](sfd/080-grand-mannequin.md) | Boss d’essai, aura, phases, renfort et Rotation mortelle. |
| [090 · Le Veilleur](sfd/090-veilleur-du-hall.md) | Profil du Veilleur, branches, escorte et activation Catalog. |
| [100 · Adversaires du Hall et atelier](sfd/100-adversaires-atelier-du-hall.md) | Porteur de Plateau et Sentinelle du Seuil : campagne, essais locaux et talents. |
| [110 · Talents en traversée](sfd/110-talents-en-traversee.md) | Équipe de départ du Hall, talents du Porteur, de Mina et de Mané, sélection et reprise. |
| [120 · Le Majordome](sfd/120-majordome-du-hall.md) | Rencontre rare du Hall, talents, renforts et butin. |
| [125 · Him’Lit au seuil](sfd/125-himlit-au-seuil.md) | Duel scénarisé du premier Hall, dialogues, conclusion et franchissement sans victoire. |

## Références techniques et de design

| Document | Usage |
| --- | --- |
| [Reconstruction du Catalogue](reference/reconstruction-catalogue.md) | État du catalogue vide et contrôles pour rouvrir les traversées. |
| [Le Gothique des Veilles](reference/gothique-des-veilles.md) | Charte artistique commune et [référence des pièces peintes](reference/gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). |
| [No’Ooluth](reference/noooluth.md) | Territoire continu de l’Acte II, peintures, reliefs, cartographie et méthodes de production. |
| [Registre RPG des quêtes](reference/registre-quetes.md) | Journal, suivi, atlas et règles de persistance. |
| [No’Ooluth — Les douze traversées](reference/noooluth-douze-traversees.md) | Référentiel validé de la géographie, des 34 secteurs, des 12 passages, de l’écologie et des contrats à construire. |
| [No’Ooluth — Faune et écosystèmes](reference/noooluth-ecologie.md) | Catalogue, habitats, comportements, effets et simulation écologique. |
| [Ouverture de No’Ooluth](reference/noooluth-intentions-narratives.md) | Trame de Thomas pour la cinématique d’arrivée, non raccordée. |
| [Bibliothèque des cartes peintes](reference/bibliotheque-cartes.md) | Camp V2, catalogue, découpage et réglage des passages devant ou derrière le décor. |
| [Équilibrage combat v2](reference/equilibrage-combat-v2.md) | Échelle de campagne, budgets de rareté, formule centrale et ressources. |
| [Équilibrage équipements et consommables V3](reference/equilibrage-equipement-v3.md) | Paliers d’obtention, consommables et reprise des sauvegardes. |
| [Règles de design](reference/regles-de-design.md) | Principes et critères à vérifier avant de dessiner une pièce, un événement, un menu ou un combat. |
| [Sprites — Pixel expressif A](reference/sprites-pixel-expressif.md) | Référentiel graphique, appuis, cycles et poses communs de la DA native. |
| [Génération d’unités](reference/generation-unites.md) | Comment raccorder une unité réelle du Catalogue à la simulation et à son rendu procédural. |
| [Ajouter une pièce ou un événement](reference/ajouter-une-piece.md) | Recette de conception, raccordement et vérification, de la définition au retour au graphe. |
| [Hall suspendu](reference/hall-suspendu.md) | Hall peint en exploration libre, décor de combat et héritage du diorama. |
| [Horizons du Palais](reference/horizons-du-palais.md) | Référence historique du ciel et des vues de salles en diorama. |
| [Le Palier V2](reference/palier-v2.md) | Sources approuvées, calques, explorations et décor de combat. |
| [Combat illustré](reference/combat-illustre.md) | Figurines de combat, proportions, poses et ciblage du Hall et du Palier. |
| [Animations des techniques](reference/animations-techniques-palais.md) | Inventaire vérifié et brief de production pour les effets de combat. |
| [Atlas peints des effets de combat](reference/atlas-effets-combat.md) | Ancrages, signaux du replay et retour au rendu de secours. |
| [Ambiance sonore](reference/ambiance-sonore.md) | Banque de bruitages, surfaces du sol et sources spatialisées des cartes. |
| [Clairière et ambiance des cartes](reference/clairiere-ambiance.md) | Revoir la cinématique, ajuster les occlusions et réemployer les effets dans Godot. |
| [Motivations du prologue](reference/prologue-intentions-narratives.md) | Repères narratifs validés pour écrire les dialogues de l’expédition. |
| [Client natif Windows](reference/client-natif-windows.md) | Périmètre du portage et contrôles de l’exécutable Godot .NET. |
| [Sauvegardes natives](reference/sauvegardes-natives.md) | Sauvegardes manuelles libres, auto distincte, migration, reprise et protections d’écriture. |
| [Consolidation native](reference/consolidation-native.md) | Migration des contenus vers des contrats communs et tests de parité. |
| [Faille des fougères — observations et prolongement nord](reference/faille-observations.md) | Découvertes à 0,5 %, annexe facultative et rencontres. |
| [Architecture](reference/architecture.md) | Responsabilités, frontières et contrats entre client, Game Engine, Catalog et Player. |
| [Vérification et livraison](reference/verification-et-livraison.md) | Lancement, tests, coverage, CI/CD et gestion des branches. |
| [Migrations locales](quality/migrations-locales.md) | Fabriques EF, configuration locale et précautions. |
| [Générateur de salles](quality/generateur-de-salles.md) | Déterminisme et raison du PRNG non cryptographique. |

## Garder ce corpus exact

- Une SFD décrit **ce que fait le jeu**. N’écris pas comme acquis une règle seulement proposée ou du contenu encore non raccordé.
- Une référence décrit **comment travailler** : points d’entrée, invariants, propriétaire de la donnée et test utile. Quand un contrat change, corrige sa documentation dans le même lot.
- Si une ancienne note mélangeait décisions, tâches et hypothèses, conserve seulement ce qui est vérifiable ici. Les documents retirés restent consultables dans [l’historique avant la remise à plat](https://github.com/ThomasZadikian/lepopee-des-silences/tree/8c6eff42c355b1f625042d143b6b3cc676267407/docs), sans être une référence pour l’implémentation actuelle.
