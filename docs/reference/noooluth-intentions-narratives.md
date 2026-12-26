# No’Ooluth · ouverture de l’Acte II
**Trame de Thomas, 26 décembre 2026 à 10 h 01. Raccordée dans le moteur le 26 décembre.** La scène se déroule sur les vrais appuis de la Canopée d’arrivée, en accalmie, avec un panorama peint sans personnages ni titre incorporés. Elle n’est pas une vidéo.

1. Les quatre compagnons débouchent dans No’Ooluth pendant l’accalmie. Ils sont subjugués par sa taille et sa beauté, mais ne comprennent pas comment une forêt, un ciel et des soleils peuvent exister dans une grotte.
2. Satyr s’approche du bord et utilise Analyse. Hizumi essaie de retourner vers l’entrée de la grotte, mais un voile la repousse continuellement, à l’image des rochers de la Faille. Mina et le Porteur se rapprochent du bord. Une secousse les interrompt. Recul de caméra : révélation de la gigantesque entité au loin et présentation de l’ensemble de la forêt.
3. Les quatre se regroupent, discutent, expriment réellement leur peur. Satyr expose ce qu’il sait de la théorie astrale du système à trois corps et les changements qu’elle implique.
4. Hizumi est prise de violentes migraines ; une aura légèrement violacée l’entoure. Les trois autres s’écartent d’elle. L’Œil apparaît, s’approche puis l’enlève vers l’horizon. Mina essaie de le rattraper avec son Art, sans succès : l’Œil oppose une barrière psychique.
5. « Il faut la sauver », dit le Porteur et il se met à courir. Satyr reste sur place ; Mina arrête le Porteur avec son Art. Leur conversation a pour but de calmer le Porteur : sauver Hizumi demeure essentiel, mais ils ignorent tout du lieu et doivent protéger le groupe. Si l’Œil voulait les tuer, ils seraient probablement déjà en train de se défendre. Satyr suggère de rejoindre rapidement un abri des soleils instables et de consigner emplacements et découvertes sur un parchemin d’explorateur conservé au cas où.
6. Le Porteur accepte sans oublier Hizumi. Objectif principal : **« Trouver un abri »**.
7. Le tutoriel présente la mini-carte, la carte entière dans les menus et le raccourci associé. Il précise seulement que la carte se dessine automatiquement selon les zones découvertes et consigne lieux et événements importants. **Ne pas présenter/notifier encore les changements de climat.** Le joueur reprend le contrôle après le tutoriel.

## Plan d’ensemble et illustrations

Le carton de l’Acte II conserve ses quatre voyageurs et l’Œil de l’enlèvement. La carapace dans le ciel et celle du bord supérieur de l’atlas désignent le colosse. La silhouette de l’atlas est une illustration fixe. Elle ne sert ni de position en temps réel ni de repère déverrouillé.

Après la secousse, pendant les 7,6 secondes de `Panorama`, `NoOoluthHorizon` superpose à la peinture du belvédère la carapace du bassin, huit appendices articulés, la paupière, l’ombre portée et un vol d’oiseaux. Le belvédère des Crêtes reprend cette projection. La vue intérieure de la capitale reste distincte. La séquence n’émet aucun signal de rencontre du bassin et ne consomme pas son déclencheur.

L’envergure de référence est de 1 000 m. La peinture de 1 672 × 941 px ne définit pas de distance métrique. Les réglages de mise en scène retenus sont un champ horizontal de 60°, une distance de 2 600 m et une vitesse transversale de 39 m/s. La largeur projetée vaut environ 557 px avant recul de caméra. Ces paramètres ne redéfinissent ni les distances jouables ni le scénario. En mouvement réduit, le tableau reste fixe hormis le fondu.

Pour la recette, lancer `--noooluth-opening-film` pour voir la scène dans le moteur, ou `--noooluth-opening-smoke` avec et sans `--reduced-motion`. Le marqueur `NOOOLUTH_HORIZON_OK` contrôle la taille projetée, le déplacement en pleine lumière et la séparation des deux rencontres.

## Liberté d’exploration
Le scénario conduit à la ville de No’Ooluth. La progression ne doit pas ouvrir/fermer arbitrairement des chemins : envisager les obstacles naturels débloqués avec le temps/les actions (racines, rochers), ou des ennemis trop dangereux. Thomas décidera de ces verrous, des chemins et des événements après réception du plan intégral des zones jouables. Aucun verrou ni ennemi n’est imposé dans la construction initiale du territoire.

La disparition de Hizumi intervient durant l’ouverture ; à la fin de la scène, le Carnet et les Arts n’exposent plus Hizumi ni Apaisement, mais ses ressources et notes acquises sont conservées. Les sauvegardes versionnées retiennent l’ouverture terminée et l’absence de Hizumi ; aucune seconde exécution au chargement. Une sauvegarde antérieure au récit déjà au cœur de la forêt conserve son emplacement et ses quatre héros jusqu’au retour à l’arrivée. La quête principale indique « Trouver un abri » et la carte consigne sa disparition. Le contrôle et les menus sont verrouillés pendant la scène, puis rendus après le tutoriel. Les moyens de retrouver Hizumi, l’identité et les motivations de l’Œil, les dialogues définitifs, les habitants de la cité, la météo effective et les campements restent à définir par Thomas.

## Contrôles
- Scénario natif `--noooluth-opening-smoke` : déplacements sur appuis réels, présentation, Analyse, voile, colosse, trois soleils, enlèvement et opposition de Mina, carte et trois compagnons.
- `--noooluth-resume-smoke` et `--faille-flow-smoke` parcourent le raccord de campagne depuis les anciennes sauvegardes et la véritable fin du corridor.
- Le cycle astronomique, la prévision, les abris et les restrictions de progression restent à définir. Aucun déclenchement de changement climatique ni tutoriel météo à l’arrivée.
