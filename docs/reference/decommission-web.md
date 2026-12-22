# Retrait du client web d’Infinite Way

Cette branche ne maintient plus de seconde application jouable dans un navigateur. [Godot .NET](client-natif-windows.md) est le point d’entrée joueur. Le Camp et le Temple restent raccordés ; le Hall, le Palier et les ateliers restent isolés.

## Ce qui sort du flux actif

- Le client Vue/TypeScript, le point d’entrée Vite, les tests navigateur, les dépendances npm et l’image du client avec son proxy Caddy.
- Les lanceurs de développement qui démarraient le navigateur et les outils ponctuels qui modifiaient l’arborescence de l’ancien client.
- Les tâches de CI et de contrôle de dépendances propres au navigateur, ainsi que l’entrée du client dans le Compose de maintenance. L’export, les vérifications Windows, le contrôle agrégé et les tests des services restent.

## Ce qui est conservé

- La [révision web de référence, 85f0aa2](https://github.com/ThomasZadikian/lepopee-des-silences/tree/85f0aa289290e8e826cecb720a42b0a007755c64). Elle conserve les anciens parcours et tests comme source de parité. Pour l’ouvrir localement, créer un worktree détaché et distinct ; ne pas réactiver les pipelines de distribution de cette révision. La [configuration de déploiement historique](https://github.com/ThomasZadikian/lepopee-des-silences/tree/85f0aa289290e8e826cecb720a42b0a007755c64/deploy) est également versionnée.
- La [géométrie commune](../../packages/palace-content/spatial) du Hall et du Palier, inchangée et consommée par Godot et le Game Engine. Les [sources artistiques](../../packages/palace-content/art-source) restent disponibles pour les futurs raccordements sans alourdir l’export Godot.
- La simulation, le catalogue, les mappers, les comptes et les migrations. Les API conservées servent notamment aux tests historiques et aux opérations de récupération. Elles ne sont pas un prérequis du prologue. Aucun retrait de données ni import des sauvegardes web n’est effectué.

**Exploitation :** cette modification ne lance ni `docker compose down`, ni suppression de conteneurs, ni migration, ni changement sur un serveur en ligne. L’arrêt d’une instance web en service suppose d’identifier la cible, de vérifier les accès nécessaires à la récupération, et de valider la sauvegarde et la restauration de ses volumes avant de l’arrêter.
