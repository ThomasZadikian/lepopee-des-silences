using FluentAssertions;
using Leds.Player.Application.Abstractions;
using Leds.Player.Application.Internal.ConsumeRunOutcome;
using Leds.Player.Application.Players;
using Leds.Player.Domain.Players;
using Moq;

namespace Leds.Player.UnitTests.Application.Internal.ConsumeRunOutcome;

public sealed class ConsumeRunOutcomeCommandHandlerTests
{
    private readonly Mock<IPlayerProfileRepository> _profileRepository;
    private readonly Mock<IProcessedIntegrationEventRepository> _processedEvents;
    private readonly Mock<TimeProvider> _timeProvider;
    private readonly ConsumeRunOutcomeCommandHandler _handler;

    public ConsumeRunOutcomeCommandHandlerTests()
    {
        _profileRepository = new Mock<IPlayerProfileRepository>();
        _processedEvents = new Mock<IProcessedIntegrationEventRepository>();
        _processedEvents.Setup(events => events.ExecuteOnceAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTime>(),
                It.IsAny<Func<CancellationToken, Task<ConsumeRunOutcomeResponse>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Guid _, string _, DateTime _, Func<CancellationToken, Task<ConsumeRunOutcomeResponse>> apply,
                CancellationToken cancellationToken) => apply(cancellationToken));
        _processedEvents.Setup(events => events.LockPlayerAsync(It.IsAny<PlayerId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _timeProvider = new Mock<TimeProvider>();
        _timeProvider.Setup(tp => tp.GetUtcNow()).Returns(DateTimeOffset.UtcNow);

        _handler = new ConsumeRunOutcomeCommandHandler(
            _profileRepository.Object,
            _processedEvents.Object,
            _timeProvider.Object);
    }

    [Fact]
    public async Task PalaceMemoryIsUniqueAcrossTraversals()
    {
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        _profileRepository.Setup(r => r.GetByIdAsync(profile.Id, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        for (var i = 0; i < 2; i++)
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(new { PlayerId = profile.Id.Value,
                RunId = Guid.NewGuid(), Theme = "deuil" });
            await _handler.Handle(new ConsumeRunOutcomeCommand(Guid.NewGuid(), "PalaceMemoryIntegrationEvent",
                "v1", DateTime.UtcNow, payload), default);
        }
        profile.PermanentUnlocks.Should().ContainSingle(x => x.UnlockKey == "memory.deuil.1");
        _profileRepository.Verify(r => r.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ServantFactsProjectBothChoicesByOccurrenceAndRejectInvalidChoices()
    {
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        _profileRepository.Setup(r => r.GetByIdAsync(profile.Id, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        var runId = Guid.NewGuid();
        var reportTime = DateTimeOffset.UtcNow;
        var helpTime = reportTime.AddHours(-1);

        async Task<ConsumeRunOutcomeResponse> Deliver(string choice, DateTimeOffset occurredAtUtc)
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(new
                { PlayerId = profile.Id.Value, RunId = runId, Choice = choice, OccurredAtUtc = occurredAtUtc });
            return await _handler.Handle(new ConsumeRunOutcomeCommand(Guid.NewGuid(),
                "ServantRelationshipFactIntegrationEvent", "v1", DateTime.UtcNow, payload), default);
        }

        // Even when the help projection arrives late and its envelope is sent twice,
        // report is still the latest attitude; no overwriting or fabricated currency.
        (await Deliver("report", reportTime)).Processed.Should().BeTrue();
        (await Deliver("help", helpTime)).Processed.Should().BeTrue();
        (await Deliver("help", helpTime)).Processed.Should().BeTrue();
        (await Deliver("ask", reportTime.AddMinutes(1))).Processed.Should().BeFalse();
        profile.Progression.PalaceShardCount.Should().Be(0);
        PlayerProfileDto.FromDomain(profile).Progression.PalaceRelationshipHistory.Should().Equal(
            new PalaceRelationshipFact("servant", "help", helpTime, runId),
            new PalaceRelationshipFact("servant", "report", reportTime, runId));
        _profileRepository.Verify(r => r.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task HistoricalServantFactUsesOnlyRunChronologyAndCannotPayOrDuplicate()
    {
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        _profileRepository.Setup(r => r.GetByIdAsync(profile.Id, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        var runId = Guid.NewGuid();
        var legacyNodeId = Guid.NewGuid();
        var started = DateTimeOffset.UtcNow.AddDays(-20);
        var payload = System.Text.Json.JsonSerializer.Serialize(new
            { PlayerId = profile.Id.Value, RunId = runId, Choice = "help", LegacyNodeId = legacyNodeId, SourceRunStartedAtUtc = started });
        var command = new ConsumeRunOutcomeCommand(legacyNodeId, "ServantRelationshipFactIntegrationEvent", "v1",
            DateTime.UtcNow, payload);

        (await _handler.Handle(command with { EventId = Guid.NewGuid() }, default)).Processed.Should().BeFalse();
        (await _handler.Handle(command, default)).Processed.Should().BeTrue();
        (await _handler.Handle(command, default)).Processed.Should().BeTrue();

        profile.Progression.PalaceShardCount.Should().Be(0);
        var projection = PlayerProfileDto.FromDomain(profile);
        projection.Progression.PalaceRelationshipHistory.Should().Equal(
            new PalaceRelationshipFact("servant", "help", OccurredAtUtc: null, runId, "historical", started));
        projection.PermanentUnlocks.Should().BeEmpty();
        _profileRepository.Verify(r => r.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldReturnIdempotentResponse_WhenEventAlreadyProcessed()
    {
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            "{}");

        _processedEvents.Setup(events => events.ExecuteOnceAsync(
                command.EventId, command.EventType, It.IsAny<DateTime>(),
                It.IsAny<Func<CancellationToken, Task<ConsumeRunOutcomeResponse>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConsumeRunOutcomeResponse(true, "Event already processed (idempotent)."));

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeTrue();
        result.Reason.Should().Be("Event already processed (idempotent).");
        _profileRepository.Verify(pr => pr.SaveAsync(It.IsAny<PlayerProfile>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("CombatVictoryPalaceShardsIntegrationEvent", "CombatId", 30)]
    [InlineData("MerchantSalePalaceShardsIntegrationEvent", "OfferId", 30)]
    [InlineData("HallTreasurePalaceShardsIntegrationEvent", "NodeId", 15)]
    [InlineData("ServantPalierPalaceShardsIntegrationEvent", "RunId", 25)]
    [InlineData("ServantPalierPalaceShardsIntegrationEvent", "RunId", 50)]
    public async Task PalaceShardCreditIsAppliedExactlyOnceWithoutChangingRunCounters(string eventType, string idField, int amount)
    {
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var combatId = Guid.NewGuid();
        var command = new ConsumeRunOutcomeCommand(combatId, eventType, "v1", DateTime.UtcNow,
            System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
            {
                [idField] = combatId, ["PlayerId"] = profile.Id.Value, ["Amount"] = amount,
            }));
        _profileRepository.Setup(repository => repository.GetByIdAsync(profile.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        var processed = new HashSet<Guid>();
        _processedEvents.Setup(events => events.ExecuteOnceAsync(
                combatId, eventType, It.IsAny<DateTime>(),
                It.IsAny<Func<CancellationToken, Task<ConsumeRunOutcomeResponse>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Guid key, string _, DateTime _, Func<CancellationToken, Task<ConsumeRunOutcomeResponse>> apply,
                CancellationToken token) => processed.Add(key)
                ? apply(token)
                : Task.FromResult(new ConsumeRunOutcomeResponse(true, "Event already processed (idempotent).")));

        (await _handler.Handle(command, CancellationToken.None)).Processed.Should().BeTrue();
        (await _handler.Handle(command, CancellationToken.None)).Processed.Should().BeTrue();

        profile.Progression.PalaceShardCount.Should().Be(amount);
        profile.Progression.TotalRunsCompleted.Should().Be(0);
        _profileRepository.Verify(repository => repository.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidPayload_WhenPayloadJsonIsNull()
    {
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            "null");


        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeFalse();
        result.Reason.Should().Be("Invalid payload.");
    }

    [Fact]
    public async Task Handle_ShouldThrowJsonException_WhenPayloadJsonIsEmpty()
    {
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            "");


        var act = () => _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<System.Text.Json.JsonException>();
    }

    [Fact]
    public async Task Handle_ShouldThrowJsonException_WhenPayloadJsonIsInvalidJson()
    {
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            "{invalid json}");


        var act = () => _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<System.Text.Json.JsonException>();
    }

    [Fact]
    public async Task Handle_ShouldReturnPlayerNotFound_WhenProfileDoesNotExist()
    {
        var playerId = Guid.NewGuid();
        var payload = $"{{\"EventId\":\"{Guid.NewGuid()}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.IsAny<PlayerId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PlayerProfile?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeFalse();
        result.Reason.Should().Contain("not found");
    }

    [Fact]
    public async Task Handle_ShouldCountLegacyRunOutcome_WithoutApplyingRetiredReputation()
    {
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var payload = System.Text.Json.JsonSerializer.Serialize(new
        {
            PlayerId = profile.Id.Value,
            NpcReputationScores = new[] { new { NpcKey = "npc.hall", Score = 50, TimesMet = 1 } }
        });
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(), "RunCompletedIntegrationEvent", "1.0", DateTime.UtcNow, payload);
        _profileRepository.Setup(repo => repo.GetByIdAsync(profile.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeTrue();
        profile.Progression.TotalRunsCompleted.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldIncrementRunsCompleted_WhenEventTypeIsRunCompleted()
    {
        var playerId = PlayerId.New();
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var payload = $"{{\"EventId\":\"{Guid.NewGuid()}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId.Value}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.Is<PlayerId>(id => id.Value == playerId.Value), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeTrue();
        result.Reason.Should().BeNull();
        profile.Progression.TotalRunsCompleted.Should().Be(1);
        _profileRepository.Verify(pr => pr.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldIncrementRunsFailed_WhenEventTypeIsRunFailed()
    {
        var playerId = PlayerId.New();
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var payload = $"{{\"EventId\":\"{Guid.NewGuid()}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId.Value}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunFailedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.Is<PlayerId>(id => id.Value == playerId.Value), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeTrue();
        result.Reason.Should().BeNull();
        profile.Progression.TotalRunsFailed.Should().Be(1);
        _profileRepository.Verify(pr => pr.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldIncrementRunsAbandoned_WhenEventTypeIsRunAbandoned()
    {
        var playerId = PlayerId.New();
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var payload = $"{{\"EventId\":\"{Guid.NewGuid()}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId.Value}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunAbandonedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.Is<PlayerId>(id => id.Value == playerId.Value), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeTrue();
        result.Reason.Should().BeNull();
        profile.Progression.TotalRunsAbandoned.Should().Be(1);
        _profileRepository.Verify(pr => pr.SaveAsync(profile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldReturnUnknownEventType_WhenEventTypeIsNotRecognized()
    {
        var playerId = PlayerId.New();
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var payload = $"{{\"EventId\":\"{Guid.NewGuid()}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId.Value}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "UnknownEventType",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.Is<PlayerId>(id => id.Value == playerId.Value), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.Processed.Should().BeFalse();
        result.Reason.Should().Contain("Unknown event type");
        _profileRepository.Verify(pr => pr.SaveAsync(It.IsAny<PlayerProfile>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldPassEventMetadataToProjectionTransaction()
    {
        var playerId = PlayerId.New();
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var eventId = Guid.NewGuid();
        var payload = $"{{\"EventId\":\"{eventId}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId.Value}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            eventId,
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.Is<PlayerId>(id => id.Value == playerId.Value), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        await _handler.Handle(command, CancellationToken.None);

        _processedEvents.Verify(events => events.ExecuteOnceAsync(
            eventId,
            "RunCompletedIntegrationEvent",
            _timeProvider.Object.GetUtcNow().UtcDateTime,
            It.IsAny<Func<CancellationToken, Task<ConsumeRunOutcomeResponse>>>(),
            It.IsAny<CancellationToken>()), Times.Once);
        _processedEvents.Verify(events => events.LockPlayerAsync(playerId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldTouchProfile_WhenSuccessfullyProcessed()
    {
        var playerId = PlayerId.New();
        var profile = PlayerProfile.Create("Test Player", DateTimeOffset.UtcNow);
        var now = new DateTimeOffset(2024, 6, 15, 10, 30, 0, TimeSpan.Zero);
        var payload = $"{{\"EventId\":\"{Guid.NewGuid()}\",\"OccurredAtUtc\":\"2024-01-01T00:00:00Z\",\"RunId\":\"{Guid.NewGuid()}\",\"PlayerId\":\"{playerId.Value}\",\"Seed\":\"seed123\",\"FinalDepth\":5,\"GeneratorVersion\":\"v1.0.0\"}}";
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            payload);

        _profileRepository.Setup(pr => pr.GetByIdAsync(It.Is<PlayerId>(id => id.Value == playerId.Value), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        _timeProvider.Setup(tp => tp.GetUtcNow()).Returns(now);

        await _handler.Handle(command, CancellationToken.None);

        profile.UpdatedAtUtc.Should().Be(now);
    }

    [Fact]
    public async Task Handle_ShouldNotModifyProgression_WhenEventIsIdempotent()
    {
        var playerId = PlayerId.New();
        var command = new ConsumeRunOutcomeCommand(
            Guid.NewGuid(),
            "RunCompletedIntegrationEvent",
            "1.0",
            DateTime.UtcNow,
            $$"""{"PlayerId":"{{playerId.Value}}"}""");

        _processedEvents.Setup(events => events.ExecuteOnceAsync(
                command.EventId, command.EventType, It.IsAny<DateTime>(),
                It.IsAny<Func<CancellationToken, Task<ConsumeRunOutcomeResponse>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConsumeRunOutcomeResponse(true, "Event already processed (idempotent)."));

        await _handler.Handle(command, CancellationToken.None);

        _processedEvents.Verify(events => events.LockPlayerAsync(playerId, It.IsAny<CancellationToken>()), Times.Never);
        _profileRepository.VerifyNoOtherCalls();
    }
}
