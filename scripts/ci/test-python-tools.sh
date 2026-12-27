#!/usr/bin/env bash
set -euo pipefail

# The validators test the authored geography and passage manifest. Generate Foley
# into temporary directories, rather than overwriting the checked-in WAV bank.
repo_root=$(git rev-parse --show-toplevel)
cd "$repo_root"
report=${1:?Usage: test-python-tools.sh <coverage.xml>}
mkdir -p "$(dirname "$report")"
scratch=$(mktemp -d)
trap 'rm -rf -- "$scratch"' EXIT
export COVERAGE_FILE="$scratch/.coverage"
cat > "$scratch/coveragerc" <<'CONFIG'
[run]
branch = True
include =
    apps/game-desktop/scripts/generate-soundscape.py
    scripts/validate-noooluth-design.py
    scripts/validate-noooluth-world.py
CONFIG
export COVERAGE_RCFILE="$scratch/coveragerc"
python -m coverage run --append scripts/validate-noooluth-design.py
python -m coverage run --append scripts/validate-noooluth-world.py
python -m coverage run --append apps/game-desktop/scripts/generate-soundscape.py --output-dir "$scratch/audio"
python apps/game-desktop/scripts/generate-soundscape.py --output-dir "$scratch/repeat"

# Independent checks on the actual output contract, including reproducibility,
# stereo versus mono, duration, signal level and distinct footstep variants.
python - "$scratch/audio" "$scratch/repeat" <<'PY'
import sys
import wave
from pathlib import Path
import numpy as np

root, repeat = (Path(arg) for arg in sys.argv[1:])
steps = ('earth', 'grass', 'gravel', 'stone', 'wet-stone', 'wood')
ambience = {'forest': 2, 'cave': 2, 'wind': 2, 'water': 1, 'fire': 1, 'magic': 1}
cues = {'pickup': .50, 'rune': 1.10, 'veil': .95, 'lantern': .26, 'foliage': .65,
        'rock': 1.40, 'rumble': 2.4, 'splash': .72, 'door': 1.3, 'growl': 1.25,
        'impact': .36, 'flame': 1.0}
expected = {f'steps/{kind}-{n}.wav' for kind in steps for n in range(1, 5)}
expected |= {f'ambience/{kind}.wav' for kind in ambience}
expected |= {f'cues/{kind}.wav' for kind in cues}
assert len(expected) == 42
for directory in (root, repeat):
    assert {p.relative_to(directory).as_posix() for p in directory.rglob('*.wav')} == expected

for name in sorted(expected):
    path = root / name
    assert path.read_bytes() == (repeat / name).read_bytes(), f'Non-deterministic output: {name}'
    group, file = name.split('/')
    with wave.open(str(path), 'rb') as wav:
        channels, rate, frames = wav.getnchannels(), wav.getframerate(), wav.getnframes()
        assert wav.getsampwidth() == 2, name
        assert wav.getcomptype() == 'NONE', name
        if group == 'ambience':
            assert (channels, rate, frames) == (ambience[Path(file).stem], 16000, 24 * 16000), name
        elif group == 'steps':
            assert channels == 1 and rate == 32000 and .31 <= frames/rate <= .36, name
        else:
            assert (channels, rate, frames) == (1, 32000, round(cues[Path(file).stem] * 32000)), name
        samples = np.frombuffer(wav.readframes(frames), dtype='<i2').astype(np.int32)
        peak = int(np.max(np.abs(samples)))
        assert 1000 < peak <= 31457, f'Silent or clipped audio: {name}'
        assert np.std(samples) > 20, f'No signal variation: {name}'
        if channels == 2:
            assert not np.array_equal(samples[::2], samples[1::2]), f'Duplicate stereo channels: {name}'

for kind in steps:
    assert len({(root / f'steps/{kind}-{n}.wav').read_bytes() for n in range(1, 5)}) == 4, kind
print('PYTHON_SOUND_BANK_OK: 42 deterministic, distinct PCM sound assets with correct sample rates and durations')
PY
python -m coverage report
python -m coverage xml -o "$report"
