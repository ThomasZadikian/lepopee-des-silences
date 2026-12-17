const palette = ['#ffcc89', '#a8efcf', '#ffd4ad', '#fdf0be'] as const;

export function hallMoteSeeds(count: number) {
  return Array.from({ length: count }, (_, index) => {
    const fract = (value: number) => value - Math.floor(value);
    const seed = index + 1;
    return {
      x: 8 + 84 * fract(seed * .618033989),
      y: 17 + 65 * fract(seed * .732050808),
      radius: .66 + .66 * fract(seed * .414213562),
      delay: fract(seed * .236067978) * 9,
      period: 7 + 4 * fract(seed * .316624790),
      color: palette[index % palette.length]!,
    };
  });
}
