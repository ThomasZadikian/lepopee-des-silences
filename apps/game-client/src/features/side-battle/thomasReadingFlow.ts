import type { BattleAnchors } from './formation';
import type { ReadingVariant } from './thomasReading';

type Anchor = BattleAnchors[string];
export type ReadingPacket = Readonly<{
  sign: string;
  curve: number;
  stillAt: number;
  emphasis: number;
}>;

// These small signs are typeset as decorative glyphs, not additional information
// or a new combat UI. Their paths carry them to the painted grimoire.
const marks = ['⋮', '◇', '⊹', '∶', '⌑', '⋰', '⋱'] as const;
const mix = (start: number, end: number, amount: number) => start + (end - start) * amount;
const clamp = (n: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, n));

export function readingPackets(variant: ReadingVariant, subjects: number, subjectIndex: number, duration: number, animated: boolean) {
  // The number of streams may grow, not the amount of static text per target.
  const count = subjects <= 1 ? 4 : variant === 'synthesis' ? 2 : 3;
  return Array.from({ length: count }, (_, index) => {
    const delay = animated ? Math.round(duration * (.07 + index * .085 + subjectIndex / Math.max(1, subjects - 1) * .17)) : 0;
    return {
      packet: {
        sign: marks[(index * 2 + subjectIndex + (variant === 'synthesis' ? 3 : 0)) % marks.length]!,
        curve: (subjectIndex % 3 - 1) * 8 + (index % 2 ? 5 : -5),
        stillAt: count === 2 ? .34 + index * .3 : .20 + index * .205,
        emphasis: index === 0 ? 1 : .82 - index * .035,
      },
      delay,
      duration: animated ? Math.max(1, Math.min(duration - delay, Math.round(duration * .68))) : duration,
    };
  });
}

function heightOf(anchor: Anchor, height: number) {
  return Math.max(25, (anchor.feet - anchor.y) * height / 100);
}

export function readingBookAnchor(reader: Anchor, width: number, height: number) {
  const size = heightOf(reader, height);
  return { x: reader.x * width / 100 + size * .39, y: (reader.y * .46 + reader.feet * .54) * height / 100 - size * .055, size };
}

export function readingPacketPlacement(packet: ReadingPacket, reader: Anchor, subject: Anchor,
  width: number, height: number, progress: number, animated: boolean) {
  const book = readingBookAnchor(reader, width, height);
  const subjectSize = heightOf(subject, height);
  const subjectX = subject.x * width / 100;
  const from = {
    x: subjectX + (Math.sign(book.x - subjectX) || -1) * subjectSize * .13,
    y: (subject.y * .63 + subject.feet * .37) * height / 100,
  };
  const u = animated ? clamp(progress, 0, 1) : packet.stillAt;
  // Modest arc for distant targets and a readable curl even within a close rank.
  const rise = clamp(Math.abs(book.x - from.x) * .125, 22, height * .11) + packet.curve;
  const wantedSize = clamp(mix(subjectSize * .51, book.size * .37, u) * packet.emphasis, 17, 47);
  const taper = animated ? mix(1, .7, u ** 4) : .90;
  return {
    x: mix(from.x, book.x, u),
    y: mix(from.y, book.y, u) - rise * 4 * u * (1 - u),
    w: wantedSize * taper,
    h: wantedSize * taper,
    flip: false,
    rotation: 0,
    opacity: animated ? Math.max(0, Math.min(u / .12, (1 - u) / .16, 1)) * packet.emphasis : .69 * packet.emphasis,
  };
}
