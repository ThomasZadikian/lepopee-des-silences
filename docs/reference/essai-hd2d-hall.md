# Essai visuel du Hall · HD-2D

Depuis une traversée dans le Hall, ajoute `?rendu=hd2d` à l’adresse de la partie puis recharge la page. Pour revenir au rendu habituel, retire ce paramètre. Le traitement HD-2D ne s’applique pas au mode classique ni aux autres pièces. Les deux rendus utilisent la même nouvelle silhouette de Thomas, sans toucher aux sauvegardes.

- **Décor 3D** : la géométrie commune à l’exploration et au combat reste rendue en définition native. Les veines des dalles, le tissage du tapis et la patine sont calculés dans la pièce, sans fichier de texture. La profondeur atténue les plans éloignés ; les sources chaudes se détachent des ombres froides.
- **Figurines** : le même modèle procédural et les mêmes animations sont dessinés sur un calque transparent à 47 % de la résolution CSS. L’agrandissement sans lissage et le trait intérieur ne concernent que les combattants ou les miniatures de nœud, pas la pièce ni les menus.
- **Coût et repli** : l’exploration réemploie le tampon de décor mis en cache et le combat ajoute une composition native. Les tampons sont libérés à la sortie. Cet essai ne vaut pas mesure de performances sur des PC modestes. Le mode SVG reste le repli normal si WebGL est indisponible ; le réglage d’animations réduites reste indépendant.
