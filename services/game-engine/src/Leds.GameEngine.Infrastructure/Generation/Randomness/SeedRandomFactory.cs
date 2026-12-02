namespace Leds.GameEngine.Infrastructure.Generation.Randomness;

public sealed class SeededRandomFactory : ISeededRandomFactory
{
    public Random CreateForRoom(string seed, int roomDepth, string generatorVersion)
    {
        if (string.IsNullOrWhiteSpace(seed))
        {
            throw new ArgumentException("Seed is required.", nameof(seed));
        }

        if (string.IsNullOrWhiteSpace(generatorVersion))
        {
            throw new ArgumentException("Generator version is required.", nameof(generatorVersion));
        }

        var deterministicSeed = $"{seed}:room:{roomDepth}:generator:{generatorVersion}";
        // This stream is exclusively for versioned room/exit replay, never for security
        // material. Changing the seeded algorithm would change previously generated runs.
#pragma warning disable S2245 // Intentional deterministic gameplay; not a cryptographic boundary.
        return new Random(StableHash(deterministicSeed));
#pragma warning restore S2245
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 23;

            foreach (var character in value)
            {
                hash = hash * 31 + character;
            }

            return hash;
        }
    }
}