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
| Porteur | À travers le voile | La lanterne révèle les traces de pas et les éléments invisibles à l’œil nu. Remplacera la découverte par zoom, sans supprimer le zoom de caméra. | `reveal-hidden` |
| Hizumi Mastore | Apaisement | Calmer une créature agitée ou une présence hostile (proposition d'exploration intégrée à titre provisoire). | `calm-presence` |
| Mina Omoncul | Télékinésie | Envoyer sa peluche déplacer des objets très lourds. | `move-heavy-object` |
| Satyr Omoncul | Érudition | Déchiffrer les langues anciennes, les stèles et les éléments cryptés. | `read-ancient-text` |

Les fiches sont alimentées par `CharacterArts`. Ces clés permettent le futur raccordement de cibles de carte compatibles ; elles n'inventent ni objets d'énigme, ni événements, ni résultat d'interaction. La mise en scène de ciblage (désaturation du décor, halo doré pulsant sur les seules cibles compatibles) a été validée sur une démonstration isolée ; elle doit être raccordée avec les cibles réelles. Le Camp conserve provisoirement sa détection par zoom tant que le déblocage narratif et la transition vers la lanterne ne sont pas définis. Les effets individuels en combat ne sont pas validés : aucune clé de talent de combat, aucun coût ou effet nouveau n'est attribué, et Perce-nuit reste un Talent. La catégorie Arts demeure grisée jusqu'au jalon décidé par l'auteur.


### Première énigme facultative : la prêtresse (24 décembre)

Texte fourni par Thomas, orthographe seule corrigée :

> Nul ne demeure inconnu, omniscient ou omnipotent. Tous seront liés aux affres du destin. Posez le genou devant la prêtresse et Il vous remerciera.

Ne pas identifier « Il » ni inventer d'explication religieuse. La stèle de gauche est lisible sans Art. Après lecture, examiner la statue de la prêtresse au fond ouvre la proposition de s'agenouiller. Refuser laisse le joueur libre de revenir. Accepter une fois par scénario déclenche la pose, le renforcement lumineux pulsé, puis le texte « Vous sentez une aura chaude vous entourer et vous protéger ». Le Porteur seul reçoit l'aura chaude. Les mouvements et le Carnet sont bloqués durant la présentation, puis l'exploration reprend. La lumière revient à sa valeur normale ; le contour reste jusqu'à l'entrée de la prochaine rencontre du scénario. Ne pas modifier l'objectif principal ni verrouiller le seuil. Le journal des découvertes reste une proposition d'interface à valider ; la lecture et la récompense sont conservées séparément dans la sauvegarde, même après consommation.
