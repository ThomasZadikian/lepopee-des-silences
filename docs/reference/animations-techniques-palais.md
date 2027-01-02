# Infinite Way · Catalogue de production des animations de combat

> **Archive de l’ancien Palais.** Le contenu spécifique Hall/Palier de ce document est retiré de la campagne active. Les principes génériques réutilisables restent valides lorsqu’ils ne sont pas remplacés par la DA actuelle. Voir [le décommissionnement](../technical/decommission-palais.md).

**À transmettre à ASTRA.** Ce document sépare le répertoire jouable relevé sur `feature/room-2` au commit `ab34f793` et les demandes de fabrication. La cible visuelle est **Figures du Palais** : silhouettes illustrées et peintes, traînées à la matière visible, lumière locale maîtrisée, ancrages cohérents avec la perspective du Hall et du Palier. Les joueurs gardent leurs poses de combat et leurs rangs. Les cinématiques de salle, d’introduction et de fin de rencontre ne font pas partie de cette commande.

**Lecture.** **D** = signature ou chorégraphie dédiée dans le client ; **C** = effet partagé/rendu de secours ; **E** = événement, parenthèse ou déclinaison, pas une nouvelle commande. Les lignes **Dev** sont testables dans les scénarios de l’Île et ne sont pas des rencontres supplémentaires de la traversée. Les descriptions précisent le geste et la cible, pas l’équilibrage. Le moteur, ses événements et ses cibles demeurent l’autorité.

## 1. Contrat de livraison et d’intégration

- Pour chaque ID : indiquer `cast` (préparation facultative), `travel` (projectile ou lien facultatif), `impact` (un modèle rejouable par cible), `hold` (boucle d’état facultative), `release` (sortie facultative). Pour une technique au sol, livrer une couche distincte `ground` ; pour un projectile, détacher la tête et la traînée, sans imposer leur trajet.
- Donner la source éditable à calques et une prévisualisation MP4 ou GIF par action. Pour le jeu, livrer séparément un atlas d’images transparentes PNG RGBA (les sources peuvent rester en PNG, les WebP d’exécution seront générés côté client) ou un ensemble d’images RGBA ordonnées. Un MP4 en plein écran ne remplace pas un effet à instancier. Pas de décor, de personnage existant, de réplique, de HUD, de chiffres, de nom, de halo de ciblage permanent ni de caméra intégrés aux images. Les apparitions propres à une technique sont un calque autonome.
- Joindre `manifest.json` : `skillKey`, `variant`, dimensions de cellule, ordre des images, nombre d’images, cadence, pivot normalisé, `contactFrame`, `loopStart/loopEnd` si nécessaire, emprise et couche (`ground`, `mid`, `foreground`). Aplatir une version de lecture, mais garder le maître. Exemple de convention : `skill.mane.compassion/heal/impact.webp` (chemin indicatif), `contactFrame: 9` sur 24 images à 30 i/s.
- Travailler en perspective de combat de profil : sol et anneaux en ellipse, trajectoires aux ancrages du lanceur/du destinataire, attaches poitrine ou pieds selon le dessin ; pour les figurines le pivot reste au centre bas. La même animation doit lire dans les deux sens et se placer sur les trois rangs. Fournir un masque/module de contact sobre pour les attaques simples, pas une cinématique à chaque action. Éviter les grands aplats, les stroboscopes et les noyaux blancs opaques.
- Le contact, sonore ou visuel, reste piloté par le moteur. Une attaque de zone prépare une fois puis joue ses retours **cible par cible dans l’ordre réel**, sans fusionner les dégâts. Même règle pour les coups successifs, ricochets et réactions. Pour un raté/esquive/immunité, on peut montrer la préparation, jamais le contact réussi ; une garde absorbante utilise son propre contact. Ne jamais fabriquer une cible par le nom d’un sort, un halo d’état ou une déduction visuelle.
- La formation, les dégâts et le HUD ne sont pas déplacés par l’atlas. Le client gère l’apparition/disparition des commandes, les valeurs, l’accessibilité (réduction des mouvements), le temps d’attente, les couleurs de rareté, les changements de rang, les entrées/sorties et les substitutions WebGL/SVG. Prévoir une pose fixe ou un accent court lisible sans mouvement ; ne pas tenir l’action en attente d’une image.
- Repères actuels, à conserver comme **plage**, non comme mandat d’allonger la partie : mouvement normal 640 ms brut avec contact autour de 54 % ; Bond 1 440 ms brut ; Rafale 350 ms brut par battement. Les poses de sort utilisent un facteur 1,3 ; les gros effets ont leur propre avance et contact. Ne pas chronométrer de dégâts avec la durée d’un fichier. Les variantes visuelles ne doivent pas modifier la logique.

## 2. Socle partagé

| Technique / identifiant | En jeu et commande visuelle |
|---|---|
| Attaque / `action.basic.attack` ; ancienne variante Coup de poing / `skill.basic.strike` | **D/C.** Coup standard ; lire l’arme du combattant. À fournir : poing (impulsion courte), griffe (3 traits), épée (arc et éclats métalliques), bâton (balayage), sceptre (anneau court), grimoire (glyphe projeté), magie nue (impulsion), arc (flèche), arbalète (carreau). Les projectiles ont un départ, un trajet et un contact détachés. Les armes non spécialisées (par exemple le marteau) conservent le mouvement générique sauf technique explicitement dédiée. |
| Garde / `action.basic.guard` ; variante d’essai `skill.basic.guard` | **D.** Lever de bouclier/anneau chaud autour du protégé, puis flash distinct lors de l’absorption réelle (`raise`, `catch`). Pas de flare d’impact dommageable sur un coup annulé. |
| Se déplacer / changement de rang | **E.** Recomposition glissée des rangs ; travailler au mieux un accent de départ/réception (poussière, écharpe), pas une translation déjà animée dans un sprite. Variante déplacement forcé, retour de riposte, interposition et inversion des formations scriptées selon leur événement. |
| Attendre/passer ; Fuir ; entrée, renfort et K.-O. | **E/C.** Attendre n’a pas d’impact. Fuir utilise une sortie, pas un sort de dégâts. Entrée et renfort apparaissent au point réel ; K.-O. disparaît au point réel. Garder les gestes ou effets existants, pas d’overlay UI imprimé. |
| Impact partagé (dégâts, soin, garde, malus, bonus) | **C.** Répertoire de glyphes `flare`, `mend`, `ward`, `binding`, etc. Petites pulsations localisées. Distinguer l’anticipation, le contact, le rétablissement, la protection, un statut, le coup critique ; puissance visuelle cohérente sans texte. |
| Empreintes partagées | **C.** Déclinaisons au sol `ward`, `scan`, `ember`, `binding`, `bloom`, `sweep` et motifs de soin/onde du registre. Pas de case de déplacement, de grille ou de surface de sélection incluse dans l’asset. |

## 3. Protagonistes

### Le Porteur

| Technique / clé | Effet observé et matière à livrer |
|---|---|
| Contre-garde / `skill.porteur.counter-guard` | **D.** Annonce l’interception à venir ; l’interposeur prend l’attaque physique ou magique directe monocible destinée à l’allié. Appui compact sur le bouclier, mouvement d’interposition, puis plaque de garde au vrai contact. Sous Frénésie, variante d’annulation physique distincte, sans laisser croire qu’elle annule la magie. |
| Riposte immédiate / `skill.porteur.counter-guard.riposte` | **D/E.** Le Porteur riposte dans les conditions du corps-à-corps physique ; retour brutal du coup, impact unique sur l’agresseur, transition sans retour à la garde si une suite arrive. |
| Seconde riposte / `skill.porteur.counter-guard.second-riposte` | **D/E.** Deuxième accent du contre, distinct mais plus bref. Ne pas le jouer sur toute riposte. |
| Riposte différée / `skill.porteur.counter-guard.delayed-riposte` | **D/E.** Réaction après un coup éligible ultérieur ; accent retardé, sans faire croire à une seconde interception de l’allié. |
| Bond, attaque de base en version sautée / `action.basic.attack` ou `skill.basic.strike` + `leap` | **D/E.** Visée, grande trajectoire de saut, frappe descendante sur l’unité ; traînée courbe et poussière brève à la réception. Ne déplacer ni le pied de départ ni le rang effectif dans l’atlas. |
| Bond de rang / `skill.porteur.bond` | **D.** Même départ, arcs de réception sur les impacts d’un même rang ; produire le contact simple instanciable, pas un nombre fixe de cibles. |
| Rafale / `skill.porteur.rafale` | **D.** Jusqu’à trois contacts successifs, préparation unique, phases d’ouverture/milieu/fin ; arc vif en trois variantes. Seule la fin terminate la pose si le serveur confirme la suite ; pas de troisième impact automatique. |
| Dernier rempart / `skill.porteur.dernier-rempart` | **D.** Garde massive autour du seul Porteur, bastion chaud déployé vers le haut, sans confondre avec une frappe ni masquer durablement le personnage. |
| Frénésie / `skill.porteur.frenesie` | **D.** Armement d’état avec tension ambre/cuivrée et pulsation brève ; boucle facultative en transparence séparée. Ne pas dessiner une lumière de rareté autour de lui. |
| Dernier serment / `skill.porteur.last-oath` | **D.** Armement héroïque distinct de la Contre-garde : bouclier doré en montée et annulation confirmée. Garder un marqueur réutilisable séparé de l’impact. |
| Riposte du Dernier serment / `skill.porteur.last-oath.riposte` | **D/E.** Entaille sur le rang de l’attaquant, même si ce rang est éloigné ; grande trace au sol en perspective, puis un contact modulaire par cible confirmée. |
| Accents héroïques / `heroicCues` et états associés | **E.** `HeroicMobile` (trace de déplacement), `HeroicLastBreath` (bouclier fendu, survie à 1 PV), `HeroicReprise` (retour de garde), `HeroicLanding` (descente stabilisée), `HeroicFlurry` (éclats de garde), `HeroicAnchor` (ancre, déplacement empêché), `HeroicSecondWind` (pulsation de Frénésie), `HeroicWave` (repoussement), `HeroicKeptOath` (serment intact), `HeroicUnyielding` (bordure de rang ferme). De courtes ponctuations visuelles, pas dix sortilèges. |

### Mina

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Rémanence / `skill.mina.stand-proud` | **D.** L’écho translucide se matérialise et frappe près de la cible, Mina reste à sa place. L’apparition n’est pas une entité recrutée : livrer matérialisation, geste, effacement à part, avec variante d’aide si la branche autorise le soin et contact sans création de dégâts fictifs. |
| Écho sentinelle / `skill.mina.miniature` | **D.** Petit écho attaché à l’unité réellement marquée. Marque d’armement discrète ; détonation différée séparée, ne pas la coller au lancer. |
| Temps dérobé / `skill.mina.the-world` | **D.** Arrêt du temps : distorsion de pièce et cercles/stries temporels ; impulsion générale puis accent local d’état. Les unités figées ne font pas une nouvelle action ; sortie nette. |
| Recomposition / `skill.mina.restoration` | **D.** Les fragments se reconstruisent autour de la cible immobilisée. Production : rassemblement de petits éclats, cage en fragments distincte, extinction. Jouer la cage seulement si l’immobilisation est confirmée. |
| Sillage d’or / `skill.mina.gold-experience` | **D.** Écho doré décliné en bénédiction alliée, brûlure ennemie ou garde sur Mina si le moteur pose la protection de survie. Livrer impact de lancement, boucle/tic de soin et de brûlure, bouclier et retour de dégâts séparés. |
| Détonations / `minaDetonations` | **D/E.** Trois variantes natives : `primary` (détonation du foyer), `spread` (relais moins lourd), `miniature` (écho sentinelle qui éclate). Démarrage uniquement quand la détonation figure dans l’événement. Variantes de matière/ampleur, pas une détonation dès qu’une icône de bombe apparaît. |

### Mané

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Compassion / `skill.mane.compassion` | **D.** Version soin (lueur verte douce ascendante), version dégâts (contact coloré distinct), allié ou adversaire selon la sélection ; certains talents font rayonner le soin, répercutent l’impact sur un rang ou créent un effet prolongé. Fournir départ léger, contacts soin/dégâts et tics séparés. |
| Vengeance / `skill.mane.vengeance` | **D.** Premier temps : signe ambré de veille sur Mané. Deuxième temps, seulement à la réaction confirmée : contre-impact sur l’assaillant d’un allié. Ce n’est ni une attaque immédiate ni une boule persistante au-dessus du groupe. |
| Pitié / `skill.mane.pity` | **D.** Impact resserré violet clair sur l’ennemi vivant aux PV restants les plus bas. Sur K.-O. confirmé, variante rétablissement ; ne pas montrer le soin gagnant à chaque lancer. |
| Amour fraternel / `skill.mane.brotherly-love` | **D.** Soin et protection d’un allié : forme couvrante vert menthe, couche claire de soutien offensif, dissipation sans fermer le cadre. |
| Jugement / `skill.mane.judgement` | **D.** Onde verdoyante qui part réellement de Mané, parcourt la pièce en perspective et traite alliés et ennemis différemment. Onde basse devant/derrière les silhouettes selon la profondeur ; restitutions et impacts sont collectés par cible et joués séparément ; aucune valeur écrite. |

### Thomas

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Analyste / `skill.thomas.analyst` | **D.** Des caractères partent de la cible vers Thomas. Une fiche connue d’un autre combat n’implique pas l’état déjà analysé ; variante de confirmation/impact plus net en analyse répétée et branche de protection d’allié. Les écritures peuvent être illisibles ; jamais de scanner ou de fiche d’interface incrustés. |
| Érudition / `skill.thomas.erudition` | **D.** Thomas lit un rang ; micro-filets de texte de chaque unité lue vers le même lecteur. Ne pas jouer une décharge de dégâts pour la lecture seule. |
| Lien mutuel / `skill.thomas.mutual-link` | **D.** Nœud lumineux et deux attaches entre Thomas et le partenaire effectivement choisi ; fournir attaches et filament séparément. |
| Altération / `skill.thomas.alteration` | **D.** Prisme de transformation entre Thomas et l’ennemi réellement affecté ; transitions de couleur sans texte et sans substituer un déplacement ni une attaque directe. |
| Alerte tactique / `skill.thomas.tactical-alert` | **D.** Garde des alliés d’un côté, marque d’affaiblissement des ennemis déjà analysés de l’autre. Fournir deux contacts (or de garde / teinte froide de réduction) déclenchés par résultat. |
| Synthèse tactique / `skill.thomas.synthesis` | **D.** Étend la lecture à tous les ennemis vivants. Seuls ceux déjà analysés avant le lancer reçoivent le volet dégâts. Organiser source unique, lectures individualisées, contact fort seulement où le moteur le confirme. |
| Attaque mutuelle / `skill.thomas.mutual-strike` | **D/E.** Frappe déclenchée par le lien ; signature brève de relais, puis contact feuilleté sur la cible effectivement atteinte. Pas un deuxième bouton d’action. |

## 4. Habitants arpentables du Hall et du Palier

### Le Veilleur

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Frappe du Veilleur / `skill.hall.watcher.attack` | **C.** Frappe physique de Déni : courte fente à bout portant, étoffe spectrale accrochée au geste, impact sobre. Pas de projectile. |
| Regard protecteur / `skill.hall.watcher.ward` | **D.** Lien de partage de dégâts sur un allié. Version miroir : signal de protection puis ricochet vers l’assaillant seulement si le renvoi est confirmé. Couches distinctes pour le lien et le bouclier. |
| Inquisition / `skill.hall.watcher.inquisition` | **D.** Coup marqué, motif sombre puis sceau de Sentence à la confirmation de cette variante renforcée. Les marques ne sont pas un nouveau sort. |
| Veille éternelle / `skill.hall.watcher.vigil` | **D.** Marque d’exposition sur le Veilleur, plus Grâce qui va aux alliés à sa chute lorsque l’état est déclenché. Séparer déclenchement et transfert de protection. |
| Regard clairvoyant / `skill.hall.watcher.sight` | **D.** Regard sur l’ennemi affaibli/ralenti, avec variante d’attraction sur mouvement automatique. Marque et trace de traction séparées ; ne modifier ni le rang ni les pas depuis l’asset. |
| Lanterne du Veilleur / `skill.hall.watcher.lantern` | **D.** Lanterne/flamme bleue lisible en vol, crépitement à l’arrivée, puis tic de feu bleu selon le moteur. En trois calques : départ, voyage, contact. La version sans lanterne ne reçoit pas ce projectile sans événement. |

### Porteur de Plateau (le même au Hall et au Palier)

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Service rapide / `skill.hall.plateau.service` | **D.** Plateau lancé sur un héros de n’importe quel rang. Trajectoire du plateau en perspective, petit impact laiton. |
| Pas glissé / `skill.hall.plateau.step` | **D.** Glissade de service, déplacement de rang autorisé par le moteur ; traînée, pas de choc sur un adversaire. |
| Revers de plateau / `skill.hall.plateau.revers` | **D.** Revers au corps-à-corps et retrait de garde, petit éclat métallique à part quand la garde cède. |
| Plateau renversé / `skill.hall.plateau.renverse` | **D.** Large arc sur un rang qui peut appliquer Retard ; même zone centrale, différents contacts par héros touché. |
| Grand service / `skill.hall.plateau.grand-service` | **D.** Jet plus lisible, ricochet facultatif vers un rang adjacent. Scripts : départ du plateau, impact primaire, départ du ricochet depuis la cible réelle, impact secondaire ; pas de rebond sur une unité qui partage simplement les dégâts. |

### Sentinelle du Seuil

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Sceau du Seuil / `skill.hall.sentinel.seal` | **D.** Marque préparatoire sur un rang. Préparer un tracé au sol et une boucle faible (fissure en perspective), distincts de la vraie fracture. Garder les silhouettes devant l’effet. |
| Déclenchement du Sceau / `skill.hall.sentinel.seal.release` | **D/E.** Le rang averti se fissure au tour prévu. Éclats de pierre bas, puis contacts par héros ; pas d’attaque complète dès la pose du sceau. |
| Assise de pierre / `skill.hall.sentinel.assise` | **D.** Forme d’écu minérale, pierre qui se cale à ses pieds et encaisse, sans attaque sur héros. |
| Onde d’arrêt / `skill.hall.sentinel.wave` | **D.** Préparation au lanceur suivie d’une onde monocible ; relais de ralentissement au destinataire, conduite différente d’un sceau persistant. |
| Frappe de linteau / `skill.hall.sentinel.lintel` | **D.** Armement minéral puis chute lourde au contact de mêlée, poussière fine et impact sur le seul héros éligible. |
| Dernière Porte / `skill.hall.sentinel.gate` | **D.** Deux rangs annoncés, même grammaire de fissure mais empreinte plus intimidante. Laisser le rang sûr lisible, ne pas afficher de grille intégrée ni colorer toute la salle. |
| Déclenchement de Dernière Porte / `skill.hall.sentinel.gate.release` | **D/E.** Fracture et onde des deux rangs réellement marqués, réemploi des modules par rang et des contacts par cible. |

### Majordome et Him’Lit

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Révérence / `skill.hall.butler.bow` | **D.** Pose de révérence existante, poussières dorées et galanterie ; rendement de soins et encouragement aux alliés. Livrer le geste supplémentaire ou les motifs, ne pas repeindre la figure déjà validée. |
| Révérence d’Effroi / `skill.hall.butler.bow-fear` | **D.** Même geste et volet allié, mais une onde violette atteint tous les héros. Ajouter l’onde et ses contacts plutôt qu’une deuxième pose de base. |
| Appel du Hall / `skill.hall.butler.call` | **D.** Appel de service et apparition **uniquement** au point des renforts effectivement créés. Petit portail/trait de remise de service, une instance par arrivée. Sans place libre, n’inventer aucun renfort. |
| Un peu de thé ? / `skill.hall.butler.tea` | **D.** Porcelaine et vapeur. Sur allié : soin vert tendre et appui ; sur héros adverse : vapeur brûlante orange et exposition. La pose/le geste du Majordome ne se confondent pas avec la consommation d’un objet. |
| Perte de l’entourage / `hall.butler.loss` | **D/E.** Signe d’effondrement en couronne autour du Majordome après la perte d’un allié ; accent renforcé si les effets d’attaque sont réellement présents. |
| Réécriture infinie / `skill.hall.himlit.rewrite` | **D/E.** Technique scriptée multilots : montée/livre/invocation, épisodes de distorsion avec changements de rang, pause contrôlée de dialogue, onde finale, extinction. Livrer le livre, les signes et le vortex en modules, photosensibilité maîtrisée. Le moteur gère les étapes et la défaite scénarisée ; ne pas intégrer la réplique, imposer un nombre de distorsions ou inventer un autre sort du duel. |

### Habitants des archives (Palier)

Les douze capacités ci-dessous sont définies dans le bootstrap du Palier ; la composition/l’IA du combat et le niveau déterminent celles vues dans une rencontre donnée. Le client ne possède pas de variante d’impact **dédiée à ces douze clés** dans son registre ; il utilise les mouvements/impacts partagés selon l’événement. « À produire » décrit donc une **proposition**, pas un effet déjà visible. Le Porteur de Plateau du Palier garde les cinq effets du Hall.

| Joueur de la technique / clé stable | En jeu → à produire |
|---|---|
| Copiste Aveugle · Dictée / `canon.skill.dictee` | **C.** Diminue la défense magique d’une cible → plume guidée par la cire, fil d’encre écrivant autour de sa cible. |
| Copiste Aveugle · Sursaut mémoriel / `canon.skill.sursaut-memoriel` | **C.** Dégâts magiques et dégâts périodiques → page gravée qui claque, encre qui remonte brièvement à chaque tic validé. |
| Copiste Aveugle · Lecture des silences / `canon.skill.lecture-des-silences` | **C.** Dégâts magiques à une cible → plume qui récupère un silence en ruban gris, pointe brève d’encre sur l’impact. Ne pas ajouter de bâillon ni de statut non infligé. |
| Copiste Aveugle · Plume sèche / `canon.skill.plume-seche` | **C.** Impact physique → entaille de plume sèche et poussière de papier, pas un grand projectile magique. |
| Page Inachevée · Silence / `canon.skill.silence` | **C.** Un adversaire réduit au silence → bandelette dont le dernier mot s’éteint, sans texte lisible ni symbole d’interface. |
| Page Inachevée · Phrase inachevée / `canon.skill.phrase-inachevee` | **C.** Dégâts magiques ciblés → deux lignes convergent, ponctuation éclatée, coupure visible prématurée. |
| Page Inachevée · Marge blanche / `canon.skill.marge-blanche` | **C.** Réduction de Focus → bordure plume/pâle qui s’évapore autour de la cible, pas de gel ni de silence à rajouter. |
| Page Inachevée · Repli de papier / `canon.skill.repli-de-papier` | **C.** Garde de la Page → deux volets de papier en biais et plaque de contact analogue à la garde, pas de déplacement de rang. |
| Écho de Politesse · Brume / `canon.skill.brume` | **C.** Réduction de Focus sur les adversaires → unique souffle bas puis voile de contact par cible. Noyer le moins possible les rangs. |
| Écho de Politesse · Formule creuse / `canon.skill.formule-creuse` | **C.** Dégâts magiques à une cible → formule mi-vapeur mi-calligraphie qui s’évide au contact. |
| Écho de Politesse · Courbette inversée / `canon.skill.courbette-inversee` | **C.** Réduction des dégâts magiques reçus par l’Écho → revers de courbette dans la brume et voile en creux, sans traiter l’effet comme un renvoi. |
| Écho de Politesse · Se taire / `canon.skill.se-taire` | **C.** Applique Silence aux adversaires → souffle discontinu et accents d’extinction par destinataire, sans impact HP inventé. |

**Tome Ouvert :** déjà assemblé au Palier (livre et pupitre séparés, poses, page mobile, écriture/rature/tourne). Le combat peut être exercé en fixture visuelle mais **le boss n’est pas publié comme rencontre** sur ce commit. Conserver ces pièces ; ne pas commander les compétences des anciennes fiches du boss comme des animations jouables. Le Tome de Réécriture infinie est un événement scripté distinct du combat du Tome dans le Palier.

## 5. Île des développeurs

Les scénarios de Veilleur, Porteur de Plateau, Sentinelle et Majordome qui émettent les mêmes clés réutilisent leurs effets ci-dessus. Ne pas doubler une commande d’asset en raison de l’Île.

### Mannequin d’essai, trois branches

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Frappe de bois / `skill.training.dummy.strike` | **Dev – D.** Contact physique sec et éclat de bois minimal ; appui franc, côté touché correct. |
| Balayage / `skill.training.dummy.sweep` | **Dev – D.** Arc large de bois sur le rang, variantes de défense fendue si confirmée. L’interception ne protège que l’allié réellement intercepté, pas tout le rang. |
| Grincement / `skill.training.dummy.creak` | **Dev – D.** Bois qui grince, impulsion magique d’Effroi et hésitation selon le talent. Le cône ne doit pas inclure de cibles non touchées. |
| Arc-bouté / `skill.training.dummy.brace` | **Dev – D.** Mannequin qui se cale, contrefort de bois et signe de garde/renfort. |
| Sursaut mécanique / `skill.training.dummy.spring` | **Dev – D.** Trois sorties de la même clé : **Déni** armement de garde et défense ; **Rupture** percussion physique de rang ; **Effroi** ressort magique, rang et voisins avec ralentissement. Décliner l’effet, pas le libellé de la compétence. |

### Grand Mannequin d’entraînement

| Technique / clé stable | Effet observé et matière à livrer |
|---|---|
| Entrée / `skill.training.boss.entrance` | **Dev – D/E.** Choc d’entrée séquencé ; mini-vibration au sol sous la figure sans faire de dégâts à l’ouverture. |
| Frappe de bois massive / `skill.training.boss.strike` | **Dev – D.** Charge de la masse du corps de bois, choc bref et lourd, plus appuyé que celui du mannequin ordinaire. |
| Balayage de bois / `skill.training.boss.sweep` | **Dev – D.** Balayage d’un rang, puis recul vers l’arrière lorsque prévu. Emprise au sol et contacts distincts ; retour mobile plutôt qu’un second choc. |
| Secousse du retour / `skill.training.boss.tremor` | **Dev – D/E.** Onde basse autour du vrai point du retour ; distingue l’onde des contacts sur les unités des deux camps. |
| Rotation mortelle / `skill.training.boss.rotation` | **Dev – D.** Trois battements maximum, reprise possible des phases `spin-hit` / `spin-last`. Chaque battement et son contact séparés. Pas de troisième impact fantôme si le moteur arrête la chaîne. |
| Ralentissement de Rotation / `skill.training.boss.rotation.slow` | **Dev – D/E.** Décélération/anneau bas sur les cibles réellement ralenties ; aucun nouveau dégât. |
| Renfort du Grand Mannequin / `skill.training.boss.reinforcement` | **Dev – E.** Entrée du mannequin dans sa case libérée lorsqu’il existe dans l’événement ; anneau d’arrivée réutilisable. |
| Aura menaçante, Montée en force, Bouclier forcé, Faiblesse, Terreur | **Dev – E.** Talents/états, pas de lignes de sorts supplémentaires. Accents de présence, vraie avancée, redirection et recul/affaiblissement ; pas d’embellissement permanent de la rareté. |

### Autres exercices de l’Île

**Dev – C** : techniques d’exercice qui réutilisent les mouvements partagés, sans créer dix animations à filmer. Fournir des contacts réutilisables par type.

| Libellé / clé stable | À associer |
|---|---|
| Frappe d’essai / `skill.training.instructor` | Geste d’épée court, impact ciblé. |
| Flèche / `skill.training.bow` | Départ d’arc, flèche suivie, contact local si confirmé. |
| Onde magique / `skill.training.staff` | Geste de bâton + impulsion magique, effet partagé. |
| Frappe d’essai / `skill.training.rank-1` | Frappe à l’épée. |
| Frappe d’essai / `skill.training.rank-2` | Frappe à la griffe. |
| Frappe d’essai / `skill.training.rank-3` | Frappe au poing. |
| Balayage de rangée / `skill.training.sweep` | Grand geste latéral à l’épée ; contact rejouable, pas une surface fixe. |
| Coup d’épée / `skill.training.sword` | Épée, arc net. |
| Griffe / `skill.training.claw` | Traits de griffe, petit contact. |
| Coup de poing / `skill.training.fist` | Poing, souffle court au contact. |

## 6. Réactions, effets dans le temps et objets

| Module réutilisable | Déclenchement effectif et demande de production |
|---|---|
| Feu bleu, Compassion soin et brûlure, Sillage d’or soin et brûlure | **D/E.** Les cinq signatures de tics déjà distinguées. Une pulsation locale autonome. Clés : `hall.watcher.blue-fire` (`watcherBlueFireKey`), `mane.compassion.regeneration` (et `.remainder`), `mane.compassion.burn`, `mina.gold.heal`, `mina.gold.damage`. Les autres dégâts/soins périodiques du catalogue passent par le retour partagé tant qu’aucune signature dédiée n’est documentée. |
| Réflexions | **D/E.** Matrice deux matières (miroir du Veilleur et garde dorée de Mina) × deux temps (bouclier / retour). Affecter chaque côté au bon acteur ; jouer le retour **après** les contacts d’origine. |
| Contre-garde et bouclier consommé | **D/E.** Hausse `raise`, armement `brace`, absorption `catch`, vrai déplacement `interpose`, annulations `cancel` / `oath-cancel`, armement héroïque `oath-raise`. Un seul flash dominant si deux cues se présentent pour la même unité ; ne pas confondre avec l’aura de rareté. |
| Reste de thé / `item.hall.butler-tea` | **D.** Objet, pas technique du Majordome. Préparation compacte de tasse/relais, puis soin des membres concernés et restitution pilotée par le moteur ; fournir le vapeur/tic séparé. |
| Objets ordinaires, mana, poison et effets non spécialisés | **C.** Utiliser les retours génériques compatibles avec les données du combat, pas une commande par nom de consommable. |
| Aiguille du Relieur / `equipment:tactical-extend-periodic-duration` ; Aiguille d’arrêt / `equipment:tactical-temporal-slow` ; Iris améthyste / `equipment:tactical-mind-control` | **C / conditionnel.** Définitions actives d’équipement dans le moteur (prolonge un effet périodique, ralentit, agit sur une cible mentale et sa zone). Leur acquisition sur une traversée standard Hall/Palier n’est pas établie par les bootstraps de cette branche ; pas de lot de production prioritaire. |
| Annulation, immunité, esquive, coup critique et K.-O. | **C/E.** Indicateurs et séquencement du client ; réserver la place aux éléments d’interface existants. Si un asset est produit : simple accent local, version atténuée/SVG ou image fixe. |
| Survol, degré de rareté, ordre des tours, bandeau, auto-ciblage et fenêtres de dialogue | **Hors commande** : ce ne sont ni des techniques ni des VFX de contact ; ces éléments restent contrôlés par l’interface et ne doivent pas apparaître dans les fichiers livrés. |

## 7. Périmètre des sources et recette

- **Héros et contrôles natifs** : `MinaCombatKit.cs`, `ManeTalents.cs`, `ThomasTalents.cs`, les partiels `TacticalCombat.CounterGuard/LeapingStrike/Flurry/LastBastion/Frenzy/LastOath/HeroicPath.cs` et les résolveurs tactiques. Les intitulés modernes de Mina ne changent pas les anciennes clés techniques.
- **Hall et Palier** : `CatalogHallWatcherBootstrap.cs`, `CatalogHallResidentsBootstrap.cs`, `CatalogPalierBootstrap.cs` ; `TacticalEnemyTurnDriver.Himlit.cs` pour la Réécriture en cinq types d’événements. Pas de nouveaux sorts pour Élise. Les scènes avant/après duel sont des cinématiques, pas des animations de compétences.
- **Île et objets** : `DeveloperCombatTraining.cs`, `DeveloperEnemyTalentTraining.cs`, `DeveloperBossTraining.cs` et ses résolveurs ; `CatalogHallStarterEquipmentBootstrap.cs` et `TacticalEquipmentAbilityCatalog.cs`. Ne pas prendre les effets présents dans les tests pour de nouvelles rencontres.
- **Client** : `liveBattle.ts`, `poses.ts`, `talentStageEffects.ts`, `nativeStrikeArt.ts`, `guardSignature.ts`, `porteurSpellArt.ts`, `skillImpactArt.ts`, `spellFootprint.ts`, `plateauSignature.ts`, `mannequinSpellArt.ts`, `watcherSignatureEffects.ts`, `periodicSignatureFx.ts`, `reflectionEffects.ts`, `supportSignatures.ts`, `trainingSignatures.ts`, `thomasTechniqueEffects.ts`. Un cas reconnu sans contact n’appelle pas de glyphe de secours.
- **Réserve historique** : le dossier serveur `Combats/EnemyTurns/Bossing/Canon` conserve des comportements et clés du bestiaire ancien. Un ID présent dans ces conditions ou dans une migration n’est pas la preuve que son ennemi est généré dans le Hall/Palier du bootstrap courant. Les douze du Palier sont recensés parce qu’ils sont publiés explicitement. Les autres clés historiques ne sont pas une commande d’animation ; les ajouter après preuve d’apparition et spécification de rencontre.
- **Recette d’un lot entrant** : rejouer d’abord une attaque simple, Rémanence (Mina reste fixe), Jugement (deux résultats et ordre des cibles), Dernier serment (rang, annulation et riposte), le Sceau (pose → vraie libération), Grand service (avec/sans ricochet), et un impact périodique. Vérifier 1280 × 720 et 1920 × 1080, Hall et Palier, WebGL/SVG, les deux camps, changement de rang, garde absorbante, et absence de faux impact sur une esquive. Comparer les journaux avant/après : aucune variation des règles ou des nombres.
