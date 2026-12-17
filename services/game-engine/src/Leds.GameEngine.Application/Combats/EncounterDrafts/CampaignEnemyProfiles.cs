using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.EncounterDrafts;

/// <summary>Campaign talent recipes reference published Catalog skills; no training content is published here.</summary>
public sealed class CampaignEnemyProfiles
{
    private readonly Dictionary<string, CampaignEnemyProfile> _profiles;

    public CampaignEnemyProfiles(IReadOnlyCollection<CampaignEnemyProfile> profiles)
    {
        _profiles = new(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.EnemyKey)
                || profile.EnemyKey.StartsWith("developer.", StringComparison.OrdinalIgnoreCase)
                || !_profiles.TryAdd(profile.EnemyKey, profile)
                || profile.MaxVitality <= 0 || profile.StartingGuard < 0 || !Enum.IsDefined(profile.InitialRank)
                || profile.Innate is null || profile.Innate.Grant is not { Length: > 0 }
                || profile.Branches.Any(b => b.Ranks.Length != 5)
                || profile.Branches.Select(b => b.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != profile.Branches.Length
                || profile.Bands.Any(b => b.MinRisk < 0 || b.MinRisk > b.MaxRisk
                    || b.MinLevel < 1 || b.MinLevel > b.MaxLevel
                    || b.MaxLevel > (profile.Branches.Length == 0 ? 1 : 7)))
                throw Invalid(profile.EnemyKey, "invalid identity, statistics, tree or risk band");

            var bands = profile.Bands.OrderBy(b => b.MinRisk).ToArray();
            if (bands.Zip(bands.Skip(1)).Any(pair => pair.First.MaxRisk >= pair.Second.MinRisk))
                throw Invalid(profile.EnemyKey, "overlapping risk bands");
            foreach (var branch in profile.Branches)
            {
                if (string.IsNullOrWhiteSpace(branch.Name))
                    throw Invalid(profile.EnemyKey, "missing branch name");
                if (ResolveSkills(profile, branch, 5, final: true).Length != 3)
                    throw Invalid(profile.EnemyKey, $"branch '{branch.Name}' must have three techniques at maximum level");
            }
            ResolveSkills(profile, null, 0, final: false);
        }
    }

    public CampaignEnemyBuild? Select(string key, IReadOnlyCollection<string> catalogSkills,
        int risk, string seed, Guid runId, Guid nodeId, int slot, int? heroLevel = null, int? fixedLevel = null)
    {
        if (!_profiles.TryGetValue(key, out var profile)) return null;

        var unrated = risk == (int)RiskTier.Unrated;
        var band = unrated ? null : profile.Bands.SingleOrDefault(b => risk >= b.MinRisk && risk <= b.MaxRisk);
        var min = band?.MinLevel ?? 1;
        var profileMax = unrated && profile.Branches.Length > 0 ? 7 : band?.MaxLevel ?? 1;
        var referenceLevel = Math.Clamp(heroLevel ?? 7, 1, 7);
        var max = Math.Min(profileMax, referenceLevel + 1);
        // Keep unrated campaign enemies near the party, without changing rated profiles or fixed innate-only builds.
        if (unrated && heroLevel.HasValue)
            min = Math.Max(min, referenceLevel - 1);
        min = Math.Min(min, max);
        Span<byte> rollInput = stackalloc byte[68];
        runId.TryWriteBytes(rollInput);
        nodeId.TryWriteBytes(rollInput[16..]);
        BinaryPrimitives.WriteInt32LittleEndian(rollInput[32..], slot);
        SHA256.HashData(Encoding.UTF8.GetBytes(seed), rollInput[36..]);
        var roll = SHA256.HashData(rollInput);
        var level = fixedLevel is { } exact ? Math.Clamp(exact, 1, profileMax)
            : min + (int)(BinaryPrimitives.ReadUInt32LittleEndian(roll) % (uint)(max - min + 1));
        var branch = level == 1 ? null : profile.Branches[
            (int)(BinaryPrimitives.ReadUInt32LittleEndian(roll.AsSpan(4)) % (uint)profile.Branches.Length)];
        var rank = Math.Min(5, level - 1);
        var final = level == 7;
        var skills = ResolveSkills(profile, branch, rank, final);
        var catalogKeys = catalogSkills.ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Validate even locked branches so configuration errors do not surface halfway through a run.
        var authoredNodes = profile.Branches.SelectMany(b => b.Ranks.Append(b.Final)).Prepend(profile.Innate!);
        if (authoredNodes.SelectMany(n => n.Grant ?? []).FirstOrDefault(k => !catalogKeys.Contains(k)) is { } unknown)
            throw Invalid(key, $"skill '{unknown}' is not declared by Catalog");

        var entries = new List<EnemyTalentEntry> { Entry(profile.Innate!, "Innate") };
        if (branch is not null)
        {
            entries.AddRange(branch.Ranks.Take(rank).Select(n => Entry(n, "Branch")));
            if (final) entries.Add(Entry(branch.Final, "Final"));
        }

        return new CampaignEnemyBuild(profile.MaxVitality, profile.StartingGuard, skills,
            new EnemyTalentLoadout(profile.Branches.Length == 0 ? 0 : 5, rank, final, branch?.Name, profile.InitialRank, entries), profile.StartingEvasion);
    }

    private static string[] ResolveSkills(CampaignEnemyProfile profile, CampaignEnemyBranch? branch, int rank, bool final)
    {
        var skills = new List<string>();
        var nodes = branch?.Ranks.Take(rank).Concat(final ? [branch.Final] : []) ?? [];
        foreach (var node in nodes.Prepend(profile.Innate!))
        {
            if (string.IsNullOrWhiteSpace(node.Name) || string.IsNullOrWhiteSpace(node.Detail))
                throw Invalid(profile.EnemyKey, "a talent must have a name and a description");
            foreach (var remove in node.Remove ?? [])
            {
                if (skills.RemoveAll(k => string.Equals(k, remove, StringComparison.OrdinalIgnoreCase)) == 0)
                    throw Invalid(profile.EnemyKey, $"cannot replace missing skill '{remove}'");
            }
            foreach (var add in node.Grant ?? [])
            {
                if (string.IsNullOrWhiteSpace(add) || skills.Contains(add, StringComparer.OrdinalIgnoreCase)
                    || add.StartsWith("skill.training.", StringComparison.OrdinalIgnoreCase))
                    throw Invalid(profile.EnemyKey, $"invalid or duplicate skill '{add}'");
                skills.Add(add);
            }
            if (skills.Count is < 1 or > 3)
                throw Invalid(profile.EnemyKey, "a build must have between one and three techniques");
        }
        return [.. skills];
    }

    private static EnemyTalentEntry Entry(CampaignEnemyTalent n, string kind) => new(n.Name, n.Detail, kind);
    private static InvalidOperationException Invalid(string key, string reason) =>
        new($"Invalid campaign enemy profile '{key}': {reason}.");
}

public sealed class CampaignEnemyProfile
{
    public string EnemyKey { get; set; } = "";
    public int MaxVitality { get; set; }
    public int StartingGuard { get; set; }
    public int StartingEvasion { get; set; }
    public SideBattleRank InitialRank { get; set; } = SideBattleRank.Front;
    public CampaignEnemyTalent? Innate { get; set; }
    public CampaignEnemyBranch[] Branches { get; set; } = [];
    public CampaignEnemyRiskBand[] Bands { get; set; } = [];
}

public sealed record CampaignEnemyTalent(string Name, string Detail, string[]? Grant = null, string[]? Remove = null);
public sealed record CampaignEnemyBranch(string Name, CampaignEnemyTalent[] Ranks, CampaignEnemyTalent Final);
public sealed record CampaignEnemyRiskBand(int MinRisk, int MaxRisk, int MinLevel, int MaxLevel);
public sealed record CampaignEnemyBuild(int MaxVitality, int StartingGuard, string[] SkillKeys, EnemyTalentLoadout Talents, int StartingEvasion = 0);
