# Prologue — motivations de l’expédition

Décisions narratives données par Thomas le 23 décembre 2026. Elles constituent des repères de cohérence pour les dialogues futurs, pas une validation des répliques encore proposées.

- Le mécène espère découvrir les origines du monde. Les premières découvertes ont mis en évidence une langue extrêmement ancienne. Les personnes entrées dans une chambre particulière ont perdu la raison ou refusent d’y retourner. Le risque explique la présence du Conseil, d’une prêtresse et d’un aventurier aguerri.
- Le Conseil cherche à confirmer sa supériorité et à approfondir sa connaissance de la magie et de l’histoire des anciens siècles, dont les vestiges restent inconnus. Satyr en est le sage le plus puissant et connaît les motivations du Conseil ; ne pas le présenter comme un représentant ignorant les objectifs de son institution.
- Les archéologues veulent être les premiers à éclairer les temps oubliés. Ils considèrent le temple comme l’un des plus anciens de l’histoire ; les couches de pierres mises au jour remontent à plusieurs centaines d’années.
- Mina est la sœur de Satyr. Ils sont inséparables ; leurs pouvoirs ne font qu’un pour une raison inconnue. Ne pas inventer l’origine de ce lien.
- Le Palais est millénaire et inexorable, indépendant de la traversée. Le jeu constitue un préquel du *Pèlerin* ; le protagoniste du livre, Thomas Sartre, est un descendant de Satyr. La traversée reste à écrire ; l’introduction narrative ne s’achève pas au Hall mais probablement plusieurs salles après.

- Conformément au manuscrit du *Pèlerin* et à la validation de Thomas le 24 décembre 2026, le frère et la sœur se nomment **Satyr Omoncul** et **Mina Omoncul**, sans changement de leur identité technique ni de leur lien. La datation précise de l’expédition demeure à valider.

## Dialogue en jeu

La conversation de recrutement dans `apps/game-desktop/assets/camp.json` contient les 22 répliques validées : découverte initiale, danger de la chambre, intérêt du Conseil, engagement de Mina aux côtés de Satyr, puis retour vers Basile. Les raisons spécifiques de chacun ne doivent être révélées qu’au rythme décidé par l’auteur. La dernière validation ajoute Satyr et Mina à l’équipe, affiche l’objectif « Aller voir Basile » et rend au joueur le contrôle du Porteur. Les prochains dialogues ne sont pas encore rédigés.

### Dernier rapport de Basile

Basile dirige les fouilles mais refuse d’y risquer de nouveau ses hommes. Deux de ses amis sont revenus de la chambre en ayant perdu la raison, avec ces propos : « Il n’a jamais existé » et « Sa voix… Je ne veux plus jamais entendre cette voix ». Le chemin principal descend jusqu’au niveau le plus bas du temple. Les pièces adjacentes sont explorables librement, mais leurs passages ne sont pas dégagés. Le dialogue de 14 répliques dans `camp.json` est validé. Après sa dernière réplique, l’objectif principal devient « Rejoindre la pièce au fond du temple » et persiste dans le vestibule ; les salles plus profondes ne sont pas encore raccordées.

- Les Arts sont propres aux êtres issus du monde du *Pèlerin* et n’existent pas chez les habitants du Palais. Les Arts individuels et les Talents du jeu sont deux catégories distinctes.
- L’exploration doit reposer sur des énigmes et l’usage des Arts propres à chaque personnage (plusieurs Arts individuels possibles, usages en combat et hors combat). Le moment de leur introduction et le raccourci d’accès rapide restent à définir par Thomas. Jusqu’à là, l’interface Arts est grisée et inaccessible.
- Règles des Arts (24 décembre, correction ultérieure) : limite initiale d’une invocation par personnage et par combat, partagée entre tous ses Arts ; un même Art non répétable durant ce combat. Chaque lancement en combat consomme du mana. En exploration, utilisations illimitées. En mode ciblage d’un Art, seuls les éléments compatibles reçoivent le halo de sélection doré pulsant ; le reste du décor se désature légèrement. Aucun déblocage scénaristique encore autorisé.


### Arts personnels · registre initial

Le 24 décembre, les Arts suivants sont associés aux identités stables des protagonistes. Les descriptions sont celles de l'exploration :

| Personnage | Art | Fonction prévue | Clé d'interaction |
| --- | --- | --- | --- |
| Porteur | À travers le voile | La lanterne révèle les traces de pas et les éléments invisibles à l’œil nu autour du Porteur. Remplace la découverte par zoom. Les rapprochés de caméra sont réservés au moteur. | `reveal-hidden` |
| Hizumi Mastore | Apaisement | Calmer une créature agitée ou une présence hostile (proposition d'exploration intégrée à titre provisoire). | `calm-presence` |
| Mina Omoncul | Télékinésie | Envoyer sa peluche déplacer des objets très lourds. | `move-heavy-object` |
| Satyr Omoncul | Érudition | Déchiffrer les langues anciennes, les stèles et les éléments cryptés. | `read-ancient-text` |

Les fiches sont alimentées par `CharacterArts`. Ces clés permettent le futur raccordement de cibles de carte compatibles ; elles n'inventent ni objets d'énigme, ni événements, ni résultat d'interaction. Le Camp raccorde la désaturation du décor et le halo doré pulsant aux cinq trouvailles existantes, uniquement dans la portée du halo au sol pendant l’activation de l’Art du Porteur « À travers le voile » depuis le Carnet → Arts. Le joueur peut alors les ramasser au clic ou avec E à proximité ; sortir de la portée ou désactiver masque les objets restants et annule une approche vers eux. Le halo suit les appuis du Porteur, projeté sous les personnages et les décors ; la portée logique utilise la même ellipse en coordonnées du monde (rayons 228 × 122 sur le Camp, environ 4–5 mètres de portée perçue). Le zoom ne révèle ni ne permet de sélectionner ou ramasser ces objets. L’activation est locale à la scène, le flag d’introduction est conservé dans la sauvegarde, à false par défaut : aucune scène actuelle ne le déverrouille. Les acquisitions restent définitivement persistantes. Les effets individuels en combat ne sont pas validés : aucune clé de talent de combat, aucun coût ou effet nouveau n'est attribué, et Perce-nuit reste un Talent. La catégorie Arts demeure grisée jusqu'au jalon décidé par l'auteur.


### Première énigme facultative : la prêtresse (24 décembre)

Texte fourni par Thomas, orthographe seule corrigée :

> Nul ne demeure inconnu, omniscient ou omnipotent. Tous seront liés aux affres du destin. Posez le genou devant la prêtresse et Il vous remerciera.

Ne pas identifier « Il » ni inventer d'explication religieuse. La stèle de gauche est lisible sans Art. Après lecture, examiner la statue de la prêtresse au fond ouvre la proposition de s'agenouiller. Refuser laisse le joueur libre de revenir. Accepter une fois par scénario déclenche la pose, le renforcement lumineux pulsé, puis le texte « Vous sentez une aura chaude vous entourer et vous protéger ». Le Porteur seul reçoit l'aura chaude. Les mouvements et le Carnet sont bloqués durant la présentation, puis l'exploration reprend. La lumière revient à sa valeur normale ; le contour reste jusqu'à l'entrée de la prochaine rencontre du scénario. Ne pas modifier l'objectif principal ni verrouiller le seuil. Le journal des découvertes reste une proposition d'interface à valider ; la lecture et la récompense sont conservées séparément dans la sauvegarde, même après consommation.


### Traversée réversible du prologue

En exploration libre, la vue intégrale est fixe : aucun zoom manuel. Les cadrages de récit (entrée, conversations, ramassage initial, combat et aperçus de développement) restent pilotés par le moteur. Depuis le vestibule, l’entrée permet de revenir aux ruines du Camp ; la sortie ouest du Camp rejoint l’alcôve est de la Clairière, et inversement. Le rapport de Basile reste nécessaire pour entrer au Temple. Le retour ne relance ni l’introduction, ni le duel du loup, ni le recrutement, ni les tutoriels déjà vus. Le seuil du vestibule n’est pas encore raccordé à une nouvelle pièce, et sa fenêtre peut être fermée pour poursuivre l’exploration. Le Hall et le Palier restent déconnectés.

Le checkpoint v1 peut désormais désigner la Clairière après le duel ; il conserve la progression du Camp, les ressources et IDs collectés, le journal et le futur verrou narratif des Arts. Les sauvegardes possédant un ancien choix de zoom sont compatibles mais restaurent la vue intégrale. Le verrou des Arts reste fermé dans le récit actuel : le test simule son futur déblocage puis vérifie la réutilisation de l’Art sur une carte déjà visitée.

### Vestibule : future scénette entre compagnons

Thomas prévoit un bref échange pour que les aventuriers apprennent à se connaître, dans le vestibule du Temple. Un foyer éteint, facultatif, est installé près des fouilles ouest : interaction de proximité, fondu noir, quatre compagnons debout en cercle orientés vers les cendres, cadre peint commun, puis retour au Porteur seul. Il ne s’agit pas d’un point de repos ni d’un nouveau système de récompense. Les quinze interventions (dont le rire narré de Mina) sont validées dans `assets/temple/atrium.json`. Le Porteur évoque sa quinzième exploration et le temple de son expédition précédente datant d’environ −350 avant l’Arbre-Monde ; les indices inexistants et son impression que le lieu a été vidé ne datent ni n’expliquent le vestibule actuel. Hizumi confirme sa prêtrise sans préciser son temple et exprime sa propre conviction sur l’Arbre-Monde. Le rire de Mina demeure ambigu. Satyr s’intéresse aux traces de magie et aux sceaux. Après la dernière validation, le Carnet ajoute cinq notes de témoignage (Porteur et Hizumi), via l’identifiant stable de cette conversation. La première halte terminée présente le chapitre Compagnons après une respiration d’une seconde au retour à l’exploration ; ouverture directe, pas de réapparition sur relecture ou reprise. Aucune note de biographie non racontée, ni blocage de la route principale.

### Carton d’ouverture · Acte I

Thomas a demandé une peinture animée de présentation avant la clairière et le loup, avec « Acte I : Prologue », dans le même langage pictural que le carton Acte II : les quatre aventuriers face au temple, une légère vie dans la peinture et un mouvement contemplatif. À la révision de l’audit du 28 décembre 2026, le chemin Nouvelle partie de `MainMenu.cs` ouvre directement `ClearingScene`. `assets/chapters` ne contient que le carton Acte II et son shader. L'image d'Acte I approuvée n'a pas été retrouvée dans le dépôt ou l'historique local accessible ; ne pas substituer l'écran titre, le panorama d'Acte II ou une illustration non validée. Ce point reste à raccorder lorsque l'illustration validée pourra être récupérée. Préserver la sauvegarde, l'introduction temps réel, l'option de mouvement réduit et l'absence de rediffusion au chargement.
