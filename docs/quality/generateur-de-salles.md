# Reproductibilité du générateur de salles

`SeededRandomFactory` (alerte Sonar S2245) est appelé uniquement par le
générateur de salles et de sorties. Son flux pseudo-aléatoire sert à reproduire
une salle à partir de sa graine ; il ne crée ni jeton ni secret. Les tests
protègent cette reproductibilité. Remplacer ce flux par un générateur
cryptographique non déterministe modifierait le contenu des parties.
S2245 est donc neutralisée uniquement autour de l’appel à
`new Random(...)` de cette fabrique, puis réactivée immédiatement. La règle
reste active dans le reste du code. Les séquences d’origine des salles et des
sorties sont vérifiées par des valeurs de référence.
