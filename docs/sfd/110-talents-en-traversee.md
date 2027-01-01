# 110 · Talents en traversée

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

## Équipe du Hall et sélection

Une nouvelle traversée normale du Hall démarre avec le Porteur, Mina, Thomas et Mané lorsque les définitions de départ du Hall sont publiées par le lanceur local. Les membres empruntés appartiennent à cette traversée, pas à la collection permanente du compte. Un compagnon permanent du même nom est réutilisé s’il appartient déjà au groupe ; un autre compagnon permanent ne remplace pas un des quatre départs. Les sauvegardes déjà créées ne sont pas recomposées.

Depuis la carte, **Équipe → Talents** ouvre l’Atlas en plein écran. Talents figure uniquement dans la sous-navigation d’Équipe. Les portraits permettent de choisir le Porteur, Mina, Thomas ou Mané. **L’Atlas des Veilles** montre cinq voies et dix rangs classiques. L’inné reste actif. Les voies organisent le contenu : elles ne limitent pas le mélange des familles. On peut sélectionner **un talent par rang classique**, du rang 1 vers le suivant. Seuls les prérequis nécessaires à l’effet sont imposés et nommés dans le panneau. Le fil doré suit la sélection. Les talents non équipés sont grisés sans masquer leurs noms. Remplacer un talent conserve les choix ultérieurs encore valides ; retirer un talent laisse un rang vide et retranche la suite. Équiper le rang 5 débloque automatiquement le final lorsqu’il existe, sans astre ni liaison supplémentaire dans la carte. Son descriptif se consulte en haut de l’Atlas. Il reste actif si le rang 5 est remplacé et disparaît si un rang classique manque. La présentation distingue les colonnes 5 et 10 ; aucun déblocage de technique n’est imposé par la mise en page. Les ronds vides des rangs 6 à 10 et des voies supplémentaires sont visibles sans être sélectionnables : ils ne sont ni des prérequis ni des points. Aucun nouveau talent n’est créé par la carte. Le détail s’ouvre au clic sur un astre et peut être refermé pour retrouver toute la largeur. Le zoom, les portraits et les astres sont utilisables au clavier. **Retour à la traversée** ou Échap revient directement à l’exploration. Le fond animé suit le réglage de la traversée et reste statique avec la préférence système de mouvement réduit.

La sélection reste gratuite et propre à la traversée. Fermer l’Atlas conserve le brouillon de chaque héros tant que la même traversée reste ouverte sur cette page, sans l’appliquer. Appliquer enregistre le choix pour la reprise, uniquement en exploration. Chaque talent appliqué ajoute **+10 % aux caractéristiques de base** en exploration et au combat, final et héroïques inclus ; ni l’inné ni les emplacements vides ne comptent. Les jauges hors combat et la fiche Statistiques indiquent les ressources effectives ; les caractéristiques permanentes du compte ne changent pas. Le bouton **Héroïque** sépare la progression héroïque : pour le Porteur, après Frénésie, [Dernier serment](060-porteur-et-talents.md#héroïque--dernier-serment-et-sa-progression) ouvre le niveau 8 et les neuf talents existants suivent jusqu’au niveau 17. Aucun nouveau talent n’a été ajouté aux autres héros.

La validation appartient au Game Engine. Les clés des talents sont stables et indépendantes de leur place dans les anneaux. Une ancienne sélection Effroi partielle du Porteur reste active avec ses anciennes clés en reprise ; il faut la compléter ou la recomposer selon le nouvel ordre au prochain changement.

## Mané — descripteurs historiques

La refonte active de Hizumi est documentée dans « Hizumi — Maîtrise de la lumière » ci-dessous ; les anciens descripteurs ne sont conservés que pour la compatibilité des combats sérialisés et des voies encore en cours de refonte.

**Compassion** : 14 mana de base, soigne la cible de 15 % de ses PV max ou inflige des dégâts magiques de Rupture (puissance 16). Les quatre premiers rangs sont des modificateurs autonomes, sans dépendance de voie. Le rang 5 débloque Vengeance, Pitié ou Amour fraternel ; après les cinq rangs, **Jugement** est le final. Aucun héroïque de Mané.

- **R1** : Réconfort porte le soin ciblé à 20 % ; Onde de rang inflige 25 % des dégâts de l’impact aux autres ennemis du rang ; Soin partagé remplace le soin ciblé par 6 % des PV max de chaque allié vivant.
- **R2** : Soin sur la durée ajoute à la cible choisie la moitié du soin calculé sur cinq de ses tours (+3 mana, soin seulement) ; Blessure persistante inflige 10 % des PV réellement retirés par impact pendant trois tours de chaque cible ; Protection du groupe réduit de 5 % les dégâts subis pendant deux tours pour les alliés ayant effectivement récupéré des PV.
- **R3** : Restauration de mana rend 10 % de mana à l’autre allié choisi et effectivement soigné s’il a moins de la moitié de son mana ; Compassion amplifiée augmente les dégâts de 15 % (+3 mana, attaque seulement) ; Sursis donne 5 garde à la cible principale effectivement soignée si elle avait moins de 35 % de ses PV avant le soin. Les coûts par cible figurent à la visée : seules les cibles dont le coût complet en mana est disponible sont sélectionnables. Les PV ne remplacent jamais le mana manquant.
- **R4** : Apaisement réduit le prochain dégât périodique de la cible principale effectivement soignée de 25 %, dans ses deux prochains tours. Miséricorde rend 5 % de ses PV max à l’allié vivant au plus faible pourcentage de PV si Compassion met un ennemi K.-O., une fois par lancer. Confiance donne +25 % de focus pendant deux tours à la cible choisie si le soin lui rend des PV.
- **R5** : Vengeance (18 mana, recharge 3) dure trois tours de Mané. Une fois entre deux de ses tours, le premier coup direct retirant des PV à un allié déclenche des dégâts égaux à 3 % des PV max de cet allié ou à ses soins prévus au prochain tour si le total est supérieur, sans les consommer. Un coup entièrement absorbé et les dégâts périodiques ne déclenchent pas Vengeance. Pitié (puissance 34, 20 mana, recharge 2) cible le plus faible en PV restants absolus ; sur son propre K.-O., elle rend 10 mana à Mané et 5 % de PV aux alliés vivants. Amour fraternel (25 mana, recharge 3) soigne un allié de 25 % de ses PV max et lui donne −10 % de dégâts subis et +10 % infligés pour deux tours.
- **Final** : Jugement rend 25 % des PV et du mana max au groupe et touche les ennemis (puissance 30, 25 mana, recharge 4).

## Mina

**Rémanence** coûte 12 mana : dégâts physiques neutres, puissance 15, tous rangs par défaut. L’ourson frappe avec l’attaque physique de Mina contre la défense physique de la cible. Mina reste en place ; l’ourson n’a pas de tour autonome et n’occupe un rang que pendant Golem de terre. Les trois familles sont **Renforcement** (Terre, voir la section ci-dessous), **Pattes tranchantes** (Vent et Saignement), **Obscurité** (Ténèbres, sacrifices et sceau). **Sillage d’or** est le final commun. Sous 10 % de PV, il remplace son effet ordinaire par la protection de Mina ; l’annulation de zone ne concerne que sa part.

Compatibilité des anciens instantanés Échos enfouis : Écho sentinelle coûte 16 mana, recharge 3 tours ; sa détonation utilise la formule de l’attaque de base physique de Mina. Les bombes se propagent sur le même rang et les rangs adjacents. Le ralentissement de Rémanence avec le talent de Contretemps dure 2 tours ; le cumul ne prolonge pas l’étourdissement. Recomposition inflige des dégâts physiques (puissance 20) pour une recharge de 3 tours ; l’immobilisation interdit le déplacement volontaire, pas les actions. Sillage d’or coûte 25 mana et se recharge en 4 tours ; sa version offensive prélève 2 % des PV max par tour, et les effets normaux se cumulent jusqu’à la fin du combat.

## Satyr Omoncul — refonte élémentaire, lots Feu et Foudre (31 décembre 2026)

Le kit actif de campagne utilise la clé de personnage technique inchangée `character.thomas`. L'ancien Analyste et ses trois voies ne sont plus proposés aux nouvelles rencontres. Les points des anciennes sélections sont restitués à la reprise de la sauvegarde native, sans affecter l'XP ni les reçus de récompense. Les descripteurs historiques restent lisibles pour les anciens combats sérialisés. La voie Eau et le final attendent leur conception : aucun talent provisoire n’est sélectionnable.

- **Art Analyse** (10 PM, une utilisation par personnage et combat) : consigne toutes les espèces ennemies vivantes analysables, connues ou non, et confère exactement 5 garde à Satyr. Aucun changement de son Art d'exploration.
- **Souffle de mana** : magie neutre, 12 PM, puissance de base 7, recharge 0, tous les ennemis vivants uniquement.
- **Maîtrise des flammes** : Brûlure (8 PM, puissance 12, Feu, un ennemi, recharge 0) ; Absorption des flammes (les attaques directes de Feu qui touchent Satyr le soignent plutôt que d'endommager sa garde ou ses PV, hors interdiction des soins) ; Embrasement (Brûlure applique 7 % des PV max par tour, −5 % attaque physique de base, 5 tours ; les deux valeurs se cumulent sans rafraîchir la durée) ; Souffle de flamme (talent, non renommage du sort : puissance 10 de Souffle de mana, élément toujours Neutre, 10 % par ennemi touché d'appliquer Embrasement) ; Embrasement supérieur (+10 % dégâts directs des attaques de Satyr contre les cibles en Embrasement).
- **Maîtrise de la foudre** : Foudre (8 PM, puissance 12, magie Foudre, un ennemi, recharge 0) ; Friction (+2 % de dégâts sur la prochaine attaque de Foudre par attaque adverse reçue, même absorbée par la garde, cumul sans plafond de cinq, consommé par l'attaque de Foudre et non par Souffle de mana) ; Paralysie (10 % par Foudre réussie, prochain tour sauté sans renouvellement par cumul) ; Souffle de foudre (puissance 10, Neutre, 5 % par ennemi touché, tirage indépendant) ; Éclair (marque placée pour les 2 prochains tours de la cible, la prochaine Foudre touchant cette cible la consume et applique une décharge magique de Foudre de puissance 4, sans second jet de précision ni création d'une nouvelle marque). Les deux améliorations de Souffle sont alternatives du même anneau 4 : aucune addition de puissance.
- Les états Friction, Paralysie et Marque Éclair sont de type Foudre. Les éclairs de Paralysie sont jaune doré, la Foudre s'écoule en serpent d'orage bleu argenté. Le front de mana neutre renforcé par Souffle de foudre présente des filaments électriques. Pour plusieurs états visuels actifs, le rendu sélectionne un effet par combattant toutes les deux secondes, sans masquer les marqueurs d'état ni altérer les durées ; l'immobilité de la Paralysie reste active pendant tout l'état.

- Effets peintures : front de mana lavande et version chaude, braise arquée, éclat peint par cible touchée, absorption convergente et soin, particules persistantes d'Embrasement. Le replay pilote les contacts et les deltas.

## Effets visuels des techniques

- **Échos enfouis (instantanés historiques)** : le serveur annonce les détonations réelles sur les cibles concernées, y compris les bombes propagées et Écho sentinelle. La pose d’une bombe et les dégâts périodiques de la trace ne déclenchent pas une nouvelle explosion.
- **Jugement** : une onde verte part de Mané et traverse l’arène. Les soins et dégâts restent ceux confirmés par le moteur.
- **Temps dérobé** : la distorsion de l’arène signale l’arrêt du temps, sans modifier sa durée.
- **Recomposition** : les fragments reconstruisent un objet autour de la cible lorsque l’immobilisation s’applique. Le familier reste une apparition visuelle, pas un combattant.

## Sources

- [Validation et descriptifs du Carnet](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ChangeRunTalents/HeroTalentTrees.cs)
- [Autorisation et enregistrement dans la traversée](../../services/game-engine/src/Leds.GameEngine.Application/Runs/ChangeRunTalents/ChangeRunTalentsCommand.cs)
- [Compétences de Mané](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/ManeTalents.cs) et [compétences de Mina](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/MinaCombatKit.cs)
- [Contenu de l’Atlas](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/runs/components/RunPartyTalents.vue)

### Maîtrise de la glace (validée le 31 décembre 2026)

- **Stalactite** : 8 PM, puissance 14, Glace, une cible, recharge 0. Le premier lancer suspend la lance cristalline au-dessus de la cible (proposition 01). Au début du prochain tour de Satyr, elle tombe et l'impact est résolu par le moteur de dégâts commun. Pas de second coût ni d'action supplémentaire ; la réservation est portée par un état persistant, supprimé si le lanceur ou la cible est K.-O.
- **Terrain de glace** : 7 PM, recharge 3 tours. Applique le Ralentissement existant (−30 % de vitesse, 5 tours) à tous les ennemis vivants, sans toucher les alliés. Le givre est ancré au sol des cibles.
- **Armure de givre** : 5 PM, recharge 5 tours. +5 % aux deux défenses de base pendant cinq tours de Satyr ; entretien de 1 % des PM maximum par tour (arrondi au PM supérieur, minimum 1). Si l'entretien ne peut être payé, l'armure disparaît. Aura bleutée.
- **Souffle de givre** : amélioration alternative de l'anneau 4, comme Feu/Foudre. Souffle de mana demeure Neutre, puissance 10 ; +10 % de dégâts sur chaque ennemi déjà ralenti, indépendamment de l'origine du Ralentissement. Front lavande parsemé de cristaux.
- **Colosse de glace** : 8 PM, recharge 2 tours. Satyr rejoint le premier rang et attire les attaques ciblées légalement accessibles pendant deux de ses tours. Cinq plaques réduisent les dégâts de 75/60/45/30/15 % ; chaque impact positif réellement encaissé (garde ou PV, y compris périodique) consomme une plaque. Somme des dégâts effectivement encaissés × 50 %, arrondie une seule fois à la rupture de la dernière plaque ; répartition entière équitable entre ennemis vivants, protections et garde applicables, sans recalcul d'une puissance de sort. Aucune explosion à la simple expiration. Le ciblage reste actif jusqu'à l'expiration des deux tours, même si les plaques ont toutes été brisées. Les marques de statut, plaques et chute suivent le replay et non une horloge graphique.

Le troisième chemin complète les quinze talents de Satyr ; les règles de sélection par anneau, les animations sur deux secondes et les Arts restent communs à tous les combats.

### Porteur — Maîtrise du feu (branche 1)
Perce-nuit reste le talent inné : 8 PM, puissance 18, Feu, dégâts magiques, une cible, recharge nulle, soin de 50 % des PV effectivement retirés. Les branches Terre et Vent sont décrites ci-dessous ; le final reste historique jusqu’à sa refonte validée. Les clés Effroi retirées ne sont pas transformées en Feu : les choix antérieurs valides restent sélectionnés, les rangs devenus invalides et le final/héroïque associé sont remboursés, sans toucher à l’XP ni aux reçus.

1. Gerbes de flammes (11 PM, puissance 10, Feu, magique, tous les ennemis vivants, recharge 0) : une gerbe issue de la lanterne se sépare au-dessus de tous les destinataires puis retombe lors de l’action.
2. Perce-défense : Perce-nuit contourne jusqu’à 10 garde. La garde ignorée reste disponible après l’impact ; calcul et prévision utilisent la même séparation garde/PV. La fracture visuelle n’ajoute pas de texte ni de destruction supplémentaire.
3. Lumière de l’aube : Perce-nuit applique le même état Embrasement que Satyr, avec cumul et durée initiale conservée.
4. Lumière éclatante : nécessite Gerbes de flammes ; 10 % par ennemi qui perd des PV sur ce lancer, sans proc sur un raté ou une garde seule. Avec ce talent, explosion unique au-dessus des cibles ; appliquer l’animation commune d’Ébloui uniquement à une cible affectée.
5. Veille du porteur (15 PM, puissance 0, Feu, tous les alliés vivants, recharge 0) : Galvanisé, +10 % attaque physique et magique de base pendant cinq tours du bénéficiaire. Un seul état, une icône, réapplication renouvelant la durée sans cumuler. Lavis au sol pendant la technique, aura carmin persistante dans le relais commun des états.

### Porteur — Maîtrise de la terre (branche 2)
Remplace Rupture ; Feu reste intact ; Déni est remplacé par Vent ci-dessous, final et héroïques restent historiques. Une ancienne sélection contenant Rupture conserve le préfixe valide (y compris les talents Feu), et rembourse le rang retiré et les suivants ; ni l’XP ni les reçus de découvertes ne changent.

1. **Mur de terre** : 15 PM, puissance de base 0, Terre, tous les alliés vivants, recharge 2 tours. Rempart de six dalles stratifiées entre les camps (variante 01A), applique Protection.
2. **Perce-sol** : Perce-nuit devient Terre ; conserve son coût, sa puissance, sa portée et son soin sur PV réellement retirés, ainsi que tout autre talent compatible. Applique Faiblesse sur une cible touchée.
3. **Mur détonnant** (prérequis : Mur de terre) : la paroi explose vers tous les ennemis vivants, dégâts magiques Terre de puissance 7 ; Protection est appliquée indépendamment du résultat de l'attaque.
4. **Marque terrestre** : un sort de Terre qui touche un ennemi vivant confère une charge. Puissance périodique de base 3 par charge et par tour de la cible. Compteur propre au talent, conservé par le planificateur périodique commun sans échéance fixe ; à la dixième charge, consomme immédiatement le compteur et déclenche un impact magique Terre de puissance 16, sans coût ni nouvelle charge. Les ticks et l'explosion ne déclenchent jamais eux-mêmes le talent, et le compteur n'est pas une altération dissipable. Le HUD le présente comme un DoT avec le chiffre de charges sur l'icône ; aucun texte de compteur flottant.
5. **Croûte terrestre** : 12 PM, puissance 0, Terre, un allié vivant, recharge 0. Applique deux charges du même état Protection et de la même aura.

Protection augmente la défense physique de base de 20 % par charge ; Faiblesse la réduit de 10 % par charge. Tous deux durent cinq tours complets, cumul additif plafonné à cinq charges par le contrat commun, sans remise à zéro de l'échéance initiale. Un seul visuel par clé, relais de deux secondes avec les autres états.

### Porteur — Maîtrise du vent (branche 3)
Remplace Déni, sans changer Feu et Terre. Le final et les talents héroïques historiques restent en place, en attente de leur propre refonte. Les anciennes sélections Déni suivent la même migration que Rupture/Effroi : conservation du préfixe valide, remboursement des choix invalides et de leur suite, XP et reçus inchangés.

1. **Taillade** (8 PM, puissance 12, magique Vent, un ennemi, recharge 1 tour) : bourrasque enveloppante et trois lames peintes (variante 01A), un seul impact de combat.
2. **Célérité** (6 PM, un allié, recharge 3 tours) : +10 % de vitesse de base pendant cinq tours complets. Cumul additif conforme au plafond commun de cinq charges, durée initiale conservée.
3. **Taillade profonde** (prérequis : Taillade) : applique Saignement sur un coup réellement réussi ; 7 % des PV maximum par tour et par charge, type Neutre, cinq tours, cumul sans renouvellement de l'échéance.
4. **Vent embrasé** : conserve le nom Perce-nuit, son coût, sa puissance et son élément (Feu, ou Terre via Perce-sol) ; frappe tous les ennemis vivants et ne soigne plus le lanceur. La résolution et la prévision utilisent la même règle de suppression du soin. Les autres talents d'anneaux compatibles restent actifs.
5. **Vent arrière** (17 PM, puissance de soin de base 2, Vent, tous les alliés vivants, recharge 3 tours) : soigne via le calcul commun et applique Célérité même si le soin est bloqué ou si les PV sont au maximum. Le petit déplacement vers l'avant n'est qu'une animation ; aucun changement de rang ou de position logique.

Célérité et Saignement ont chacune un seul visuel de catalogue. Les rafales de Célérité restent aux pieds quelle que soit la source ; les gerbes rouges de Saignement ne se superposent pas aux autres états. Les animations alternent toutes les deux secondes, les nombres de charges restent sur les icônes de DoT/HoT. Le mode mouvements réduits conserve les impacts, les règles et la lisibilité sans déplacement d'apparat.

### Mina — Renforcement (Terre, 1 janvier 2027)

La première voie remplace Échos enfouis ; Sillage d’or reste inchangé ; Pattes tranchantes remplace Contretemps et Obscurité remplace Raccommodage (voir ci-dessous). Rémanence est physique et neutre par défaut ; Couperets le fait passer au Vent. Les choix retraités d'une sauvegarde sont remboursés à partir du premier anneau incompatible, sans perte d'XP ou de découvertes ; les anciens instantanés de combat restent lisibles.

| Anneau | Talent |
| --- | --- |
| 1 | Rengorgement : 12 PM, puissance 7, Terre physique, mono-cible, recharge 2. Galvanisé est appliqué à Mina avant la frappe, même si elle rate. |
| 2 | Brise-garde : +4 de puissance à Rémanence contre une cible qui possède de la garde. Ne contourne pas cette garde ; réutilise la fracture visuelle existante. |
| 3 | Frappe terrestre : 14 PM, puissance 7, Terre physique, tous les ennemis, recharge 2. 10 % de chances indépendantes de Saignement par ennemi touché. |
| 4 | Matérialisation : Ourson visible près de Mina. Les sorts de Terre d'un autre allié gagnent une charge additionnelle d'un buff cumulable ou +10 % aux dégâts directs, sans créer de seconde frappe ; la durée et les limites globales du buff ne changent pas. |
| 5 | Golem de terre : 20 PM, recharge 5, aucun choix de cible. Ourson 05A (100 PV, 20 garde) rejoint l'avant pendant deux tours de Mina, sans initiative ni place de personnage jouable. Tous les coups directs hostiles le ciblent ; les attaques de zone conservent leurs cibles et peuvent aussi toucher Ourson. Il reçoit des dégâts normaux, les états périodiques avancent avec Mina. À sa destruction : explosion Terre physique puissance 7 sur tous les ennemis puis Affaiblie sur Mina (-10 % des deux attaques pendant cinq tours). À son retour vivant : +15 garde aux alliés vivants. |

Galvanisé, Protection, Saignement et fracture de garde reprennent les effets partagés. Affaiblie est un nouvel état composé réutilisable, distinct de Faiblesse, soumis à la rotation d'animations de deux secondes. Le golem ne donne pas de tour au joueur, ne compte pas pour la victoire/défaite ou les récompenses de groupe et n'est pas réanimable.


### Mina — Pattes tranchantes (Vent, 1 janvier 2027)

| Anneau | Talent |
| --- | --- |
| 1 | Couperets : Rémanence reste physique, devient Vent et a 15 % de chances d’infliger Saignement après un contact réussi. L’animation de Rémanence est inchangée ; seules des lames de vent ponctuelles s’ajoutent au contact. |
| 2 | Tourbillon (02A) : 12 PM, puissance 8, Vent physique, tous les ennemis, recharge 2. 10 % par ennemi touché, à chaque impact. |
| 3 | Blessures profondes : +10 % aux dégâts directs de Mina sur une cible déjà sous Saignement, quel qu’en soit le lanceur. |
| 4 | Prison de vent (nécessite Tourbillon) : 2 à 4 impacts indépendants, puissance 8 par frappe et par ennemi vivant. Coût et recharge appliqués une seule fois ; les frappes cessent quand tous les adversaires ou Mina sont K.O. |
| 5 | Plaies bénies : 35 % des PV réellement perdus à cause des charges de Saignement de Mina récupérés en PV et autant en PM, arrondis et plafonnés aux réserves. Les charges des autres lanceurs n'entrent jamais dans la récupération. Les dégâts absorbés par la garde et l'excès au-delà des PV restants ne sont pas payés. Une loi bloquant les soins bloque le retour de PV, pas celui de PM ; aucun retour si Mina est K.O. |

Le Saignement demeure un état commun neutre cumulable, 7 % des PV maximum par charge pendant cinq tours sans remise à zéro de l'échéance. Le tick conserve ses jets critiques par charge et partage le dommage réellement appliqué, après mitigation et garde, entre ses sources proportionnellement à leur contribution. Le replay applique et affiche les retours PV/PM au même tick sans nouveau tour, aucune étiquette « impact 3/3 » ni texte explicatif de la maquette. Les anciennes sélections Contretemps sont remboursées à partir du premier anneau incompatible et les sauvegardes déjà en combat conservent leurs instantanés historiques.

### Mina — Obscurité (Ténèbres, 1 janvier 2027)

| Rang | Talent |
|---|---|
| 1 | Ombre d’Ourson : Rémanence conserve son geste et sa nature physique, passe Ténèbres ; une copie frappe la même cible encore vivante pour 25 % des PV réellement perdus au contact initial, sans coût ou application récursive. |
| 2 | Marque des ombres : 14 PM, puissance 2, recharge 4, un ennemi. Le sceau 02A mémorise les pertes effectives de PV sans les annuler, y compris les DoT et les alliés ; au bout de deux tours de Mina, 125 % répartis entre les ennemis vivants, avec affinité du nouveau contact Ténèbres. Le sceau reste à sa place si son porteur tombe. |
| 3 | Vœux sombres : 19 PM, recharge 3, Mina seule. Sacrifie directement 15 % des PV max ; +25 % de dégâts pendant cinq tours complets, y compris les DoT propres à Mina (jamais ceux d’un autre lanceur). Les échos et le sceau ne remultiplient pas un total déjà enregistré. Un nouveau vœu renouvelle le délai sans cumuler le bonus ; le total sacrifié reste mémorisé. Pas de lancement si le coût initial serait fatal. |
| 4 | Prière du dernier souffle (requiert 3) : à expiration, soigne 50 % des PV réellement sacrifiés pendant Vœux sombres, plafonnés aux PV manquants ; aucun soin si Mina est K.O. ou sous une loi de soins bloqués. |
| 5 | Sombrer dans la folie (requiert 3) : sous Vœux sombres, chaque attaque lancée coûte 3 % des PV max une fois, même si elle rate. Poison canonique sur chaque ennemi touché, une application par attaque et cible même en multi-impact. Aucun nouveau coût ni application sur un écho automatique ou un tick. |

Le sceau et la dette de PV sont des compteurs sauvegardés par le moteur, non des horloges visuelles. Les animations restent des lavis et réutilisent les effets communs Poison et soins. Une seule aura de Vœux sombres participe à la rotation d’état de deux secondes, sans texte explicatif sur le terrain. L’ancienne voie Raccommodage est remboursée à partir du premier talent incompatible ; le final Sillage d’or reste inchangé.

### Hizumi — Maîtrise de la lumière (1 janvier 2027)

| Rang | Talent |
|---|---|
| Inné | Prière : 14 PM, puissance de base 10, Lumière magique, un allié (soin selon la formule commune) ou un ennemi (dégâts), recharge 0. |
| 1 | Prière renforcée : retire une charge d’une altération négative de l’allié ciblé (contrôle, dégâts périodiques, autres malus ; exclusions communes des Arts). |
| 2 | Lumière brûlante : 10 % par Prière réussie sur un ennemi d’appliquer Embrasement canonique. |
| 3 | Halo de lumière : 17 PM, puissance de soin 8, recharge 3 tours, tous les alliés vivants. Halo doré 03A au sol. |
| 4 | Prière latente : Prière applique Récupération à l’allié, 5 % des PV max par charge pendant cinq tours du bénéficiaire, cumul sans reset. |
| 5 | Lumière de l’aube (requiert 3) : le même Halo frappe tous les ennemis, puissance 5, Lumière magique, un seul coût de mana. |

L’ancienne voie Réconfort est remboursée à partir du premier choix devenu incompatible. Les deux autres voies historiques restent accessibles en attendant leur refonte ; Jugement demeure inchangé.

### Règle générale — restitution de ressources

Un soin effectif (sort, Art, objet, passif, absorption, drain, tick de HoT, restitution de PV) affiche une seule grappe de petites étoiles vertes au destinataire. Une restitution réelle de PM utilise exactement les mêmes silhouettes en bleu. Si les deux existent, les deux couleurs sont décalées. Le moteur mesure les gains plafonnés réels, y compris si une dépense de mana a lieu dans la même action, sans confondre variation de capacité ni régénération de début de tour. Les préparations et effets propres aux sorts restent distincts ; les anciens impacts de soin sont remplacés, non superposés. Récupération conserve les particules périodiques communes et les étoiles à chaque tick réellement soignant. Le menu d’inventaire réutilise le même atlas sur les portraits des bénéficiaires, exclusivement en cas de consommation utile.

### Hizumi — Maîtrise de l’eau (validée le 01/01/2027)
- Bouclier aqueux (8 PM, puissance 12, Eau, allié, recharge 1) convertit le soin théorique non plafonné en garde, à raison de 1 pour 1. Aucun gain de PV/PM, même lorsque le bénéficiaire est à pleine vie ; la garde n'est pas empêchée par une loi bloquant les soins.
- Reflet : garde ordinaire consommée avant la contribution aqueuse. La part réellement absorbée par la garde offerte par Hizumi renvoie 50 % (arrondi habituel) au responsable adverse ; le retour subit ses protections et sa garde, sans redéclencher Reflet. Les attaques de zone se résolvent sur toutes leurs cibles avant les retours. La contribution aqueuse persiste dans les sauvegardes en combat, disparaît lorsqu'elle est consommée et ne peut pas être dissipée comme une altération. Le bouclier 01B réutilise la même enveloppe pour Vague.
- Sérénité (17 PM, Eau, soi, recharge 5) : Concentré, 3 tours complets du lanceur après l'activation d'application. À la fin de chacun, après le décompte ordinaire, les recharges restantes sont multipliées par 0,65 ; fractions conservées en combat et en sauvegarde, affichage arrondi au supérieur.
- Sérénité renforcée (prérequis Sérénité) : Prière bénéficie de +20 % aux soins et dégâts directs lorsque Concentré est actif ; même formule et prévision, Lumière inchangé, mêmes étoiles de soin.
- Vague (17 PM, puissance 10, Eau, tous ennemis, recharge 4) : applique le calcul de Bouclier aqueux à tous les alliés vivants (y compris Hizumi) et les dégâts magiques d'Eau à tous les ennemis vivants. Une action, un coût, une recharge ; l'aveuglement n'empêche pas la garde. Animation validée 05A, vague basse en lavis ; les remous de Concentré et l'enveloppe aqueuse participent à la rotation commune des animations d'état toutes les deux secondes.

### Hizumi — Voie des dieux (scellée)
La troisième branche conserve cinq emplacements visibles, un par anneau. Leur sélection ouvre « Hizumi ne peut pas encore embrasser cette voie. » sans modifier le brouillon, dépenser de point, ni construire de sort. La validation moteur interdit aussi le choix direct ; les anciennes sélections Union sont remboursées à partir du premier talent incompatible, les choix précédents, l'expérience et les reçus restent inchangés. Lumière et Eau restent utilisables et le final conserve sa règle existante.

### Retrait des anciens talents finaux et héroïques (1er janvier 2027)

Les quatre arbres jouables s'arrêtent aux cinq anneaux classiques : niveau de combat 6 et bonus statistique de 50 % pour cinq choix. Le final gratuit n'est plus attribué, et aucun talent héroïque n'est actuellement sélectionnable. La Voie des dieux de Hizumi reste scellée. Les modèles `Capstone`, `Heroic`, la progression, les résolveurs et les animations historiques sont conservés pour une future conception et la lecture des combats historiques. Les sauvegardes de progression conservent leurs XP, reçus et choix classiques valides ; les points héroïques dépensés sont restitués, sans créer de point pour l'ancien final gratuit. Les anciens talents finaux ne sont pas installés dans un nouveau combat.

Les étoiles peintes de restauration des PV (vertes) et des PM (bleues) sont également communes aux soins d'Apaisement en exploration, à la démonstration du temple et aux objets. Elles indiquent uniquement une restauration effective.
