# États périodiques : règle générale

Décision du 30/12/2026. Le moteur applique cette règle aux effets de dégâts et de
soins sur la durée (DoT et HoT), sur les deux camps, quel que soit leur origine
(talent, attaque, objet). L'identité de l'état est sa clé de catalogue : les
états distincts coexistent.

- La première application fixe l'expiration et la cadence des ticks de la cible.
- Une application ultérieure pendant la durée active ajoute son propre montant
  et conserve la source. Ni le prochain tick ni l'expiration ne sont renouvelés.
  Il n'y a pas de plafond arbitraire de cinq pour ces seuls états périodiques.
- À l'échéance, le dernier tick prévu s'applique puis tous les cumuls expirent.
  Une application après expiration crée un nouvel état.
- Pourcentage des PV maximum : addition des puissances avant arrondi à l'entier.
  Les critiques continuent à être résolus par application et par source.
- Les effets à montant variable conservent leur puissance calculée au lancement.
  Les sources et montants sont persistés ; les sauvegardes antérieures sans
  montant spécifique réutilisent la magnitude historique.
- Les dispels gardent leurs règles : dissiper une charge retire une application,
  dissiper l'état entier retire toutes les applications. Les effets de prolongation
  explicitement prévus par un sort restent distincts d'une réapplication.
- Le cumul de dégâts de Malédiction ne multiplie pas son malus secondaire de
  vitesse. Ébloui, Aveuglement, Ralentissement, buffs de caractéristiques et
  garde périodique maintiennent leur politique propre.
- UI : le nombre de cumuls apparaît à côté du nom (ex. Poison ×3 · 3 tours) ;
  l'état calculé et les impacts utilisent le montant réel du prochain tick.

Exemple : Poison 7 % des PV max, cinq tours. Après un tick et une nouvelle
application : 14 % / quatre tours ; après un deuxième tick et une nouvelle
application : 21 % / trois tours. Sur une cible sans réduction ni critique avec
1000 PV max, les cinq ticks sont 70, 140, 210, 210, 210 (840 au total).
HoT de 5 % : 5 %, puis 10 % après réapplication, jusqu'à l'expiration d'origine.

Les effets historiques particuliers restent compatibles : le Sillage d'or
permanent conserve sa cadence et additionne les applications ; les charges de
Bombe d'écho conservent leur fusible d'origine et leur condition de talent.
La régénération de Compassion répartit son soin entier sur cinq ticks dans
un seul état ; les points d'arrondi excédentaires sont attribués aux premiers
ticks de chaque application, sans prolonger l'état.
