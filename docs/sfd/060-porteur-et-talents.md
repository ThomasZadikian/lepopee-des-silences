# SFD-060 · Le Porteur et ses talents

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

**Périmètre :** le Porteur uniquement. La classe est liée au personnage, et n'est pas choisie au départ. Les arbres des autres héros et la distribution de leurs rôles ne sont pas définis ici. La suspension publique des traversées depuis la reconstruction du Catalogue reste en place.

**Anneaux classiques du Porteur :** Effroi (placement et Bond), Rupture (ripostes) et Déni (protection) identifient les familles de talents historiques, pas des chemins imposés. Les affinités des frappes ne changent pas. L’inné reste Contre-garde. Un talent actif par anneau, avec les prérequis indiqués lorsque l’effet ne pourrait pas fonctionner seul.

| Anneau | Talents existants |
| --- | --- |
| 1 | Interposition · Garde ferme · Repli couvert |
| 2 | Bond · Seconde ouverture · Protection arrière |
| 3 | Hyper attentif (Bond) · Double riposte · Partage des dégâts (Protection arrière) |
| 4 | Déplacement défensif · Garde collective (Seconde ouverture) · Garde solidaire (Protection arrière) |
| 5 | Bond de rang · Rafale · Dernier rempart |

L’anneau 4 conserve un choix sans prérequis, Déplacement défensif. Bond passe au 2 pour permettre Hyper attentif au 3. Les anneaux 6 à 10 sont réservés et n’entrent pas dans la progression réelle. Après cinq talents classiques, Frénésie reste le final : niveau 7, **+60 %** aux caractéristiques de base. Le panneau précise **+10 % par talent actif** en exploration comme en combat. Le configurateur autonome historique de l’Île garde ses préréglages de démonstration ; l’Île ouverte depuis le Hall utilise les talents de la traversée, y compris les mélanges.

## Contre-garde

Sort signature inné du Porteur, de type **Protection réactive**, sans registre offensif propre. La riposte qui peut en résulter reste une attaque physique. Il ne demande pas d’objet et n’occupe pas un emplacement de sort à apprendre. Il dépense **une action**, sans choix de cible. Jusqu’au début de sa prochaine activation, le Porteur couvre **tous les autres alliés vivants** et détourne vers lui le **premier coup admissible** qui touche l’un d’entre eux.

| Attaque adverse contre un autre allié | Interception | Riposte |
| --- | --- | --- |
| Physique directe, monocible, au corps à corps, touche | Oui | Oui si le Porteur reste debout et peut agir |
| Physique directe, monocible, à distance, touche | Oui | Non |
| Magique directe, monocible, touche | Oui | Non |
| Balayage physique de mêlée du mannequin d’essai | Un seul allié éligible ; le reste du rang est résolu normalement | Oui si le Porteur peut agir |
| Toute autre attaque de zone | Non | Non |
| Coup manqué ou dégâts sur la durée | Non | Non |

Le rang de l'allié protégé n'est pas une condition. Le type et la portée déclarés de l'attaque gouvernent le résultat, pas le rang de l'attaquant. Une zone ordinaire ne devient pas monocible parce que les autres cibles sont absentes ou K.-O. Le Balayage du mannequin d’essai est une exception propre à cette technique ; le Balayage de bois du boss conserve la règle générale. L'interception consomme la préparation ; les événements exclus ne la consomment pas. L'impact utilise les défenses et la garde du Porteur. La riposte est une frappe séparée, pas un renvoi des dégâts encaissés. Elle ne coûte pas une seconde action, ne change pas elle-même le rang et ne déclenche pas une chaîne de contre-attaques.

Le menu **Sorts** présente une seule Contre-garde, toujours sans choix de cible. Les trois talents modifient ce même sort et ne prennent aucun emplacement. Le journal distingue préparation, expiration, attaque détournée, cible initiale et riposte. Partage des dégâts n’est pas une interception : le journal indique au nom de quel allié le Porteur a encaissé une part. Le serveur décide et enregistre le résultat ; le client rejoue ces étapes.

### Élan de garde

Une interception sans riposte et sans **Seconde ouverture** donne **+5 %** à la fin de la résolution du coup. Si la préparation reste inutilisée ou qu’une Seconde ouverture ne donne aucune riposte, le bonus est acquis à la prochaine activation du Porteur. Les gains sont cumulatifs sans plafond et persistent jusqu’à leur consommation ou la fin du combat. Le bonus s’applique au premier impact direct réussi du Porteur, **Attaque de base et ripostes comprises**, pas à toute une séquence de frappes. Un coup manqué, un soin ou des dégâts sur la durée ne le dépensent pas. Une attaque immunisée ne dépense aucune charge.

## Effets des trois talents initiaux

Les trois talents ci-dessous figurent au premier anneau classique. La section repliable **Talents** du configurateur d’essai de l’Île représente les trois branches reliées au sort inné, sur le même écran que le choix des ennemis. Elle permet de tester Contre-garde seule ou un talent avec ses prérequis, dans une seule branche, sans équipement et sans modifier la progression du compte. Tous les rangs et résultats sont calculés par le moteur et persistent dans le combat d’essai.

| Nœud | Effet |
| --- | --- |
| Gauche · **Interposition** | Sur une interception, le Porteur prend le rang réel qu’occupait l’allié protégé avant le coup. |
| Centre · **Garde ferme** | Le Porteur subit **10 %** de dégâts en moins sur le coup intercepté. Aucun choix de cible ni bonus propre de dégâts de riposte. |
| Droite · **Repli couvert** | Après le coup détourné, **l’allié effectivement sauvé** recule d’un rang, sans dépenser son action. Déjà à l’Arrière, il y reste. |

Les trois branches sont mutuellement exclusives. Elles ne changent pas en elles-mêmes les critères d’interception de Contre-garde ni les cas donnant droit à une riposte immédiate.

## Autres effets classiques : placement, riposte et protection

Le **?** en haut de chaque case ouvre les règles dans cette case sans changer le talent sélectionné. Choisir un talent de deuxième ligne inclut son prérequis, directement au-dessus. Ces talents restent des modifications de Contre-garde, pas des sorts ou des actions de plus.

| Nœud | Effet |
| --- | --- |
| Gauche · **Déplacement défensif** | Tout changement réel de rang du Porteur, manuel ou provoqué, ajoute **10 % à sa vitesse de base** et réduit les dégâts subis de **5 %** jusqu’à la fin de sa prochaine activation. Un nouveau changement renouvelle l’effet sans le cumuler. L’initiative est recalculée au round suivant, pas au milieu du round en cours. |
| Centre · **Seconde ouverture** | Une interception **sans riposte immédiate** ouvre une fenêtre à partir de l’activation suivante dans l’initiative et jusqu’avant le prochain tour du Porteur. La **première attaque physique directe de mêlée réussie** contre **n’importe quel autre allié** déclenche une riposte à **50 %** contre son auteur. Le coup reçu par l’allié n’est pas intercepté par cette réaction. Pas de réaction sur la magie, la distance, les coups manqués, les dégâts périodiques ou les renvois. Le Porteur doit être debout et pouvoir agir. La réaction est automatique et ne dépense aucune action. |
| Droite · **Protection arrière** | Tant que le Porteur est debout, les alliés vivants placés sur un rang strictement plus en arrière que le sien subissent **10 %** de dégâts en moins. Même rang, devant lui ou Porteur K.O. : pas de réduction. Les deux réductions de placement s’appliquent avant la garde, y compris sur les dégâts périodiques. |

L’interface distingue la protection de **Contre-garde**, la réduction de **Protection arrière** et la fenêtre de **Seconde ouverture**. Cette dernière annonce une réaction du Porteur, pas un blocage du coup ni un effet attaché à l’allié sauvé. Les durées et la consommation de ces effets sont indépendantes.

## Autres effets classiques : Bond, double riposte et partage

Chaque talent d’essai inclut les deux talents au-dessus de lui. Ces passifs n’ajoutent aucun bouton au menu de combat.

| Nœud | Effet |
| --- | --- |
| Gauche · **Bond** | Une attaque de base au corps à corps du Porteur depuis le Milieu ou l’Arrière peut viser un ennemi vivant hors de portée. Il saute vers cet ennemi, frappe à **75 %** de la puissance normale et retrouve sa place sans changer de rang. Dès qu’il bondit, même s’il rate, il devient **Exposé** : **+10 % de dégâts physiques subis**, directs ou périodiques, jusqu’à la fin de sa prochaine activation. |
| Centre · **Double riposte** | Après une riposte immédiate ou différée, si le Porteur et sa cible sont encore debout, le Porteur tente une seconde frappe à **25 %** des dégâts d’une riposte normale. C’est un impact séparé, sans nouvelle action ni autre riposte en chaîne. |
| Droite · **Partage des dégâts** | Sur une attaque adverse physique directe contre un allié situé strictement derrière le Porteur, l’allié reçoit **75 %** des dégâts, le Porteur **15 %**, et **10 %** sont annulés. Les parts sont calculées avant la garde de chacun. Ce partage remplace la réduction de Protection arrière sur ce coup : pas de deuxième réduction de 10 %. Il inclut les coups physiques à distance et de zone, mais pas les dégâts magiques ou périodiques, qui conservent la Protection arrière habituelle. Si le coup a été entièrement détourné par Contre-garde, on applique le partage seulement au destinataire effectif s’il est couvert. |

## Autres effets classiques : attention et gardes

Chaque talent d’essai inclut les trois prérequis de sa branche. Les effets sont calculés avant la garde, sauf le déclenchement de Garde solidaire qui intervient après l’application du coup reçu.

| Nœud | Effet |
| --- | --- |
| Gauche · **Hyper attentif** | Dès que le Porteur devient Exposé en utilisant Bond, il gagne **10 points d’esquive** selon le calcul habituel de la précision. Il conserve le malus Exposé et le bonus prend fin en même temps que celui-ci. Un nouveau Bond renouvelle les effets sans les cumuler. |
| Centre · **Garde collective** | Quand la riposte de **Seconde ouverture** part, tous les membres vivants du groupe, Porteur compris, gagnent **Protection arrière** : **−10 % de dégâts subis** quel que soit leur rang jusqu’à la fin de leur deuxième activation à venir. Une unité déjà protégée par son placement ne reçoit pas une seconde réduction de 10 %. Une riposte immédiate seule ne donne pas cet effet. |
| Droite · **Garde solidaire** | Quand le Porteur reçoit des dégâts et qu’au moins **deux autres alliés vivants** ont Protection arrière, il gagne **−25 % de dégâts subis** jusqu’à la fin de sa deuxième activation à venir. Une perte de PV ou de garde permet de déclencher l’effet, y compris via Partage des dégâts. Le coup qui active l’effet n’est pas réduit par ce nouveau bonus. Un nouveau déclenchement renouvelle la durée sans cumuler le bonus. |

Les statuts et leurs durées sont visibles dans les cadres ; Garde collective utilise le badge et l’aura de Protection arrière sans les doubler. L’atelier permet de tester ces branches sans matériel ni progression permanente. En traversée normale, les talents se règlent depuis le Carnet hors combat.

## Cinquième ligne et talent final

Les trois choix de l’anneau 5 donnent chacun une **technique sous Sorts**. Elles dépensent l’action du Porteur, sans coût en mana ou en charge. Frénésie est le final commun, accessible une fois **les cinq anneaux jouables équipés**, quelle que soit la combinaison valide. Le cadre de combat indique le niveau effectif : 1 avec l’inné seul, +1 par talent classique, niveau 7 avec Frénésie, avant l’Héroïque.

| Nœud | Effet |
| --- | --- |
| Gauche · **Bond de rang** | **Bond** devient une technique distincte de l’attaque de base : depuis n’importe quel rang allié, cible n’importe quel rang ennemi et frappe chaque ennemi vivant de ce rang à **75 %** des dégâts normaux. Le Porteur reprend sa place, devient Exposé et ne reçoit Hyper attentif que si ce talent est équipé. L’attaque de base retrouve sa portée normale. |
| Centre · **Rafale** | Jusqu’à **trois frappes rapides** au corps à corps contre le même ennemi, avec un résultat séparé par frappe. Chacune part de **75 % du haut de la plage de dégâts normale**, avant critique et autres modificateurs habituels. La séquence s’arrête si la cible ou le Porteur est K.O., sans changer de cible. Chaque lancement applique une charge de **Déchaîné** (**+2 %** de dégâts infligés et **+2 %** de vitesse de base par charge, maximum cinq selon la règle des statuts). Les charges durent deux activations du Porteur et un nouveau lancement renouvelle leur durée. **Un tour entier de recharge.** |
| Droite · **Dernier rempart** | **+25 %** aux PV maximum et aux défenses physique et magique de base ; **−20 %** de dégâts subis, pendant cinq activations du Porteur. Au premier lancement, les PV actuels augmentent du même montant que le maximum. Relancer pendant l’effet renouvelle sa durée sans rendre ces PV à nouveau. À la fin, les PV excédant le maximum normal sont retirés sans être affichés comme une attaque. |
| Commun · **Frénésie** | **+25 %** de dégâts infligés et **+12,5 %** de dégâts subis pendant deux activations du Porteur. Tant que l’effet est actif, **le coup physique intercepté est annulé** : ni l’allié ni le Porteur ne l’encaissent, et ses dégâts ne sont pas renvoyés. En mêlée, la riposte immédiate est **doublée**, ainsi que sa seconde frappe si Double riposte est active. À distance, le coup physique admissible est annulé sans riposte immédiate. Un coup **magique** intercepté reste encaissé normalement par le Porteur et ne donne pas de riposte immédiate. Les coups manqués, les dégâts périodiques et les zones autres que le Balayage du mannequin restent exclus. **Cinq tours entiers de recharge.** |

Les délais de recharge de Rafale et Frénésie bloquent les activations suivantes du Porteur, pas les tours des autres combattants. Les techniques conférées par les talents ne peuvent pas être empruntées par la copie de sorts ni reproduites par le Miroir.

## Héroïque : Dernier serment et sa progression

Dans **Carnet → Équipe → Talents**, équiper les cinq anneaux classiques, sélectionner **Frénésie**, puis ouvrir **Héroïque** pour équiper **Dernier serment**. Retirer Frénésie, ou rendre la sélection classique incomplète, retire la sélection héroïque. Remplacer une option classique tout en conservant une sélection valide ne la retire pas. Le premier point porte le Porteur au **niveau 8**. Chaque point héroïque suivant ajoute un niveau, jusqu’au **niveau 17**. Chaque rang héroïque ajoute **+10 % aux caractéristiques de base** en plus de son effet propre : **+70 %** au niveau 8 et **+160 %** au niveau 17, en comptant les six points standard. Ils se prennent dans l’ordre ; retirer un rang retire les rangs après lui. Dans l’atelier, le niveau de 8 à 17 se choisit une fois Dernier serment activé.

**Dernier serment** figure dans les Sorts. Il dépense une action sans choix de cible et demande que **Frénésie soit déjà active**. La préparation dure jusqu’au début du prochain tour du Porteur. Elle attend le premier coup physique direct, monocible, réussi contre un autre allié vivant. Le Porteur détourne et annule ce coup. S’il peut agir, il frappe tous les ennemis vivants du rang de l’attaquant, même si le coup initial venait de loin. La riposte suit la puissance doublée de la riposte de Frénésie et conserve les jets et protections habituels. **Double riposte**, lorsqu’elle est équipée, ajoute sa frappe de suivi habituelle sur l’attaquant, pas une deuxième entaille de rang.

Tous les impacts directs réussis de cette unique entaille bénéficient du même Élan de garde. Les charges ne sont dépensées qu’une fois, si au moins un impact inflige des dégâts, même absorbés par la garde. Une magie, une zone, un raté et un dégât sur la durée ne consomment pas la préparation. La préparation utilise les règles habituelles d’expiration de Contre-garde. Le journal sépare le coup annulé et la riposte ; une vignette assombrit la scène et une entaille dorée traverse le rang visé. Sans animations, l’effet n’est pas animé.

| Niveau | Talent héroïque | Règle et signal |
| --- | --- | --- |
| 9 | Garde mobile | Contre-garde propose de rester ou d’aller vers un autre rang, sans désigner d’allié. Le déplacement et la préparation prennent ensemble une action. Immobilisé : Contre-garde reste disponible sur place. Une traînée indique le changement de rang. |
| 10 | Garde du dernier souffle | Le premier coup intercepté qui mettrait le Porteur K.-O. le laisse à 1 PV. Ne s’applique pas à un coup reçu directement, au partage ou aux dégâts périodiques. Une fois par combat, y compris après reprise. Bouclier fendu et mention « Sauvé à 1 PV ». |
| 11 | Reprise | Une riposte qui inflige des dégâts, même absorbés par la garde, rend 5 garde au Porteur. Une fois par réaction, y compris Double riposte et Dernier serment. Éclat de retour sur le Porteur. |
| 12 | Maîtrise de technique | Bond de rang : si Bond met une cible K.-O., il ne rend pas Exposé. Rafale : le troisième impact retire jusqu’à 5 points de garde restants, sans dégâts supplémentaires aux PV. Dernier rempart : la technique bloque le premier déplacement forcé, sans bloquer les mouvements choisis. Le renouveler pendant le même effet ne restaure pas l’ancrage. |
| 13 | Frénésie maîtrisée | Le malus de Frénésie passe de +12,5 % à +5 % tant que Contre-garde ou Dernier serment est préparé, y compris pour le coup qui consomme la protection. Les attaques de base gardent leur règle distincte. Un halo bordé d’or signale l’état. |
| 14 | Second souffle | Si le Porteur intercepte le coup destiné à un autre allié sous 25 % de ses PV max, Frénésie active dure un tour du Porteur de plus. Une fois par Frénésie. Le compteur se met à jour ; un anneau marque le gain. |
| 15 | Onde de rempart | Les ennemis vivants qui ont subi des dégâts de l’entaille, garde comprise, reculent d’un rang après l’impact. Ceux déjà à l’Arrière ne bougent pas. L’onde au sol suit le déplacement. |
| 16 | Serment intact | Dernier serment qui expire sans avoir intercepté de coup donne +10 % d’Élan au lieu de +5 %. Une Contre-garde ordinaire qui expire reste à +5 %. |
| 17 | Le rang ne cède pas | Un K.-O. causé par l’entaille donne 8 garde à chacun des autres alliés vivants. Un seul gain par entaille, même si plusieurs ennemis tombent. Un retour de lumière relie le rang aux alliés. |

Aucun de ces neuf rangs n’ajoute d’action. Les quatre techniques de talent restent Contre-garde, la technique du cinquième anneau, Frénésie et Dernier serment, distinctes d’Attaque et de Garde. Le journal et les repères statiques restent disponibles en mode sans animation.

## Lecture des dégâts

- **Attaque** : ses dégâts bruts non critiques sont l’Attaque physique effective × 20 / (20 + Défense physique effective), arrondis à l’entier (minimum 1 pour une attaque positive). Pas de jet de précision ordinaire ni d’affinité ; un critique à ×1,6 selon le Focus est désormais possible. La garde et les protections du destinataire peuvent absorber ou rediriger le coup. Frénésie et Déchaîné n’ajoutent pas de multiplicateur direct à cette action de base ; **Élan de garde** peut en revanche renforcer son premier impact réussi.
- **Bond** (bouton du rang 5), **Rafale** et les **ripostes** : ce sont des techniques physiques. La puissance provient de la technique : 10 pour les ripostes ; Bond et Rafale reprennent la puissance de la Frappe interne s’il y en a une, sinon 7. Le moteur multiplie cette puissance par l’avantage offensif (ou son inverse quand la défense est supérieure), puis applique la précision, les affinités, le critique éventuel, les modificateurs propres à chaque technique et les protections. Les contre-attaques ne reprennent pas la puissance du coup qu’elles viennent d’intercepter.
- **Avantage de statistiques** : `1 + 4 × |Attaque − Défense| / (max(Attaque, Défense) + 20)`. À égalité les stats ne modifient pas la puissance. Rafale applique 75 % par impact, sans variation de montant ; la garde n’est pas remise à zéro entre les trois frappes.
- **Exemple sans équipement ni statut** : le Porteur de départ passe de 12 à 19 d’Attaque avec ses six points. Contre une Sentinelle commune de niveau 7 au premier Hall (10 de garde, 24 de Défense), sa première Attaque non critique inflige **0 PV** et retire **9 de garde** (19 × 20 / 44 ≈ 9). Le niveau augmente la statistique, pas la puissance intrinsèque de chaque technique.

## Acceptation

- Intercepter des coups directs de mêlée, de distance et de magie contre des alliés différents, dont un à l’Arrière. Contrôler les PV, la garde, les rangs et l’unicité de l’interception.
- Vérifier l’exclusion des ratés, des dégâts périodiques et d’une zone ordinaire avec une seule cible vivante ; vérifier séparément l’exception du Balayage du mannequin.
- Contrôler les deux bornes de **Seconde ouverture**, la riposte à 50 % sur un autre allié que le premier sauvé, l’absence d’interception sur ce deuxième coup et la **Garde collective**. Vérifier qu’une riposte immédiate ne crée pas cette fenêtre.
- Vérifier la réduction de **Garde ferme**, **Repli couvert** sur la bonne cible et le cas d’une interception qui met le Porteur K.O. Sous **Frénésie**, comparer un coup physique annulé et un coup magique encaissé.
- Accumuler **Élan de garde** par expiration ; vérifier qu’un seul impact direct réussi en bénéficie et qu’un raté, un soin ou un dégât périodique ne le dépense pas. Vérifier l’Attaque de base, une riposte et le cas d’une immunité.
- Vérifier séparément que la classe reste fixe lors de la création du personnage. Sur un Porteur niveau 8, préparer Dernier serment sous Frénésie et vérifier le coup annulé, les impacts du rang réel et la dépense unique de l’Élan, y compris après reprise.

Sources : [règles du Porteur](../../services/game-engine/src/Leds.GameEngine.Domain/Combats/Tactical/TacticalCombat.CounterGuard.cs), [ordre des impacts](../../services/game-engine/src/Leds.GameEngine.Application/Combats/Effects/CombatSkillEffectResolver.cs), [relecture côté client](https://github.com/ThomasZadikian/lepopee-des-silences/blob/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/features/side-battle/liveBattle.ts).
