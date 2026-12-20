const surname = ' Hisore';

export function withHisore(name: string) {
  const givenName = name.trim() || 'Le Porteur';
  return givenName.replace(/ Hisore$/iu, '') + surname;
}

/** Presentation only: keep the original definition key, stats and saved first name. */
export function palaceHeroName(key: string, name: string) {
  switch (key.toLowerCase()) {
    case 'character.mina': return 'Mina Rastre';
    case 'character.thomas': return 'Satyr Rastre';
    case 'character.mane': return 'Hizumi Mastore';
    case 'character.player.self':
    case 'player.self':
    case 'archetype.porteur': return withHisore(name);
    default: return name;
  }
}
