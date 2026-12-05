using FluentAssertions;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.SelectNode;
using Leds.GameEngine.Application.Runs.ResolveCurrentEvent;
using Leds.GameEngine.Application.Runs.StartRun;
using System.Net;
using System.Net.Http.Json;

namespace Leds.GameEngine.IntegrationTests.Runs;

public abstract class RunIntegrationTestBase
{
    protected readonly HttpClient Client;

    protected RunIntegrationTestBase(HttpClient client)
    {
        Client = client;
    }

    protected async Task<ResolveCurrentEventResponse> ResolveAndHandleCombatAsync(Guid runId)
    {
        var resolveResponse = await Client.PostAsync(
            $"/api/v2/runs/{runId}/current-event/resolve", null);

        var resolveBody = await resolveResponse.Content.ReadAsStringAsync();

        resolveResponse.StatusCode.Should().Be(
            HttpStatusCode.OK,
            because: resolveBody);

        var resolvePayload = await resolveResponse.Content
            .ReadFromJsonAsync<ResolveCurrentEventResponse>();

        resolvePayload.Should().NotBeNull();

        if (resolvePayload!.Run.ActiveCombatId is not null)
        {
            await CompleteActiveCombatAsync(runId, resolvePayload.Run.ActiveCombatId.Value);
        }

        await ResolveEventChoiceIfRequiredAsync(runId, resolvePayload.Outcome);
        await SelectPendingRewardIfAnyAsync(runId);

        var getResponse = await Client.GetAsync($"/api/v2/runs/{runId}");

        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var getPayload = await getResponse.Content
            .ReadFromJsonAsync<GetRunByIdResponse>();

        getPayload.Should().NotBeNull();

        return new ResolveCurrentEventResponse(
            getPayload!.Run,
            new ResolvedNodeEventOutcomeDto(
                Guid.Empty, [], string.Empty, string.Empty,
                0, string.Empty, string.Empty, string.Empty,
                false, [], []));
    }

    protected static MapNodeDto FirstConfirmableNode(RoomDto room) =>
        room.AvailableNodes.First(node => node.Type is not "Exit");

    protected async Task<SelectNodeResponse> EnterNodeAsync(Guid runId, MapNodeDto node)
    {
        var response = await Client.PostAsync(
            $"/api/v2/runs/{runId}/nodes/{node.Id}/enter",
            content: null);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<SelectNodeResponse>();
        payload.Should().NotBeNull(because: body);
        payload!.Run.CurrentRoom.State.Should().Be("NodeSelected");
        return payload;
    }

    protected async Task<(RunDto Run, MapNodeDto Node)> StartRunWithCombatNodeAsync()
    {
        var run = (await StartRunAsync()).Run;

        for (var roomAttempt = 0; roomAttempt < 10; roomAttempt++)
        {
            var combatNode = run.CurrentRoom.AvailableNodes.FirstOrDefault(node => node.Type == "Combat");
            if (combatNode is not null)
            {
                return (run, combatNode);
            }

            using var advanceRequest = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/dev/v2/runs/{run.Id}/advance-room")
            {
                Content = JsonContent.Create(new { })
            };
            advanceRequest.Headers.Add(
                "X-Leds-DevTools-Token",
                GameEngineApiFactory.DevToolsToken);

            var advanceResponse = await Client.SendAsync(advanceRequest);
            var advanceBody = await advanceResponse.Content.ReadAsStringAsync();
            advanceResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: advanceBody);
            run = await GetRunAsync(run.Id);
        }

        throw new InvalidOperationException("The generated run did not expose a combat room.");
    }

    protected async Task<RunDto> GetRunAsync(Guid runId)
    {
        var response = await Client.GetAsync($"/api/v2/runs/{runId}");
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<GetRunByIdResponse>();
        payload.Should().NotBeNull(because: body);
        return payload!.Run;
    }

    protected async Task CompleteActiveCombatAsync(
        Guid runId,
        Guid combatId,
        bool selectReward = true)
    {
        const int maxTurnTransitions = 250;
        var turnTransitions = 0;
        var combatResponse = await Client.GetAsync(
            $"/api/v2/runs/{runId}/tactical-combat");

        combatResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var combat = await combatResponse.Content
            .ReadFromJsonAsync<TacticalCombatRuntimeDto>();

        combat.Should().NotBeNull();

        while (combat!.Status == "Active")
        {
            if (++turnTransitions > maxTurnTransitions)
            {
                throw new InvalidOperationException(
                    $"Combat '{combatId}' did not complete after {maxTurnTransitions} turn transitions.");
            }

            var isPlayerTurn = combat.Allies.Any(a => a.Combatant.Id == combat.ActiveCombatantId);

            if (isPlayerTurn)
            {
                var activeAlly = combat.Allies.Single(a =>
                    a.Combatant.Id == combat.ActiveCombatantId);
                combat = await PlaySideBattleActivationAsync(runId, combat, activeAlly);
            }
            else
            {
                combat = await EndTacticalTurnAsync(runId);
            }
        }

        combat.Status.Should().Be(
            "Completed",
            because: "the deterministic integration party must win generated combat fixtures");

        if (selectReward)
        {
            await SelectPendingRewardIfAnyAsync(runId);
        }
    }

    private async Task<TacticalCombatRuntimeDto> PlaySideBattleActivationAsync(
        Guid runId, TacticalCombatRuntimeDto combat, TacticalCombatantRuntimeDto ally)
    {
        var strike = ally.Combatant.Skills.Single(skill => skill.Key == "skill.basic.strike");
        var target = combat.Enemies.FirstOrDefault(e => strike.LegalTargetIds?.Contains(e.Combatant.Id) == true);
        if (target is null && ally.Rank == "front")
        {
            return await EndTacticalTurnAsync(runId);
        }

        var path = $"/api/v2/runs/{runId}/tactical-combat";
        HttpResponseMessage response;
        if (target is null)
        {
            response = await Client.PostAsJsonAsync(path + "/rank",
                new { Rank = "front", ActorId = ally.Combatant.Id });
        }
        else
        {
            response = await Client.PostAsJsonAsync(path + "/skill", new
            {
                SkillKey = strike.Key, TargetCombatantId = target.Combatant.Id,
                ConfirmVitalitySacrifice = true, ActorId = ally.Combatant.Id
            });
        }
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
            return (await response.Content.ReadFromJsonAsync<TacticalCombatResponse>())!.Combat;
        }
    }

    private async Task<TacticalCombatRuntimeDto> EndTacticalTurnAsync(Guid runId)
    {
        var response = await Client.PostAsync(
            $"/api/v2/runs/{runId}/tactical-combat/end-turn", null);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var result = await response.Content.ReadFromJsonAsync<TacticalCombatResponse>();
        result.Should().NotBeNull(because: body);

        return result!.Combat;
    }

    private async Task ResolveEventChoiceIfRequiredAsync(
        Guid runId,
        ResolvedNodeEventOutcomeDto outcome)
    {
        var choiceId = outcome.RequiresPlayerChoice
            ? outcome.Choices.FirstOrDefault()?.ChoiceId
            : null;

        if (choiceId is null)
        {
            return;
        }

        var choiceResponse = await Client.PostAsJsonAsync(
            $"/api/v2/runs/{runId}/current-event/choice",
            new { ChoiceId = choiceId });

        choiceResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task SelectPendingRewardIfAnyAsync(Guid runId)
    {
        var pendingResponse = await Client.GetAsync(
            $"/api/v2/runs/{runId}/rewards/pending");

        if (pendingResponse.StatusCode != HttpStatusCode.OK)
        {
            return;
        }

        var rewardOffer = await pendingResponse.Content
            .ReadFromJsonAsync<RewardOfferDto>();

        if (rewardOffer?.SelectedChoiceId is null && rewardOffer?.Choices.Count > 0)
        {
            var affordableChoice = rewardOffer.Choices.FirstOrDefault(choice =>
                choice.PalaceShardCost == 0 && choice.HimLitShardCost == 0);
            affordableChoice.Should().NotBeNull(
                because: "every generated offer must expose a free reward or decline choice");

            var selectResponse = await Client.PostAsJsonAsync(
                $"/api/v2/runs/{runId}/rewards/select",
                new { ChoiceId = affordableChoice!.Id });

            var selectBody = await selectResponse.Content.ReadAsStringAsync();
            selectResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: selectBody);
        }
    }

    protected async Task<StartRunResponse> StartRunAsync()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/v2/runs",
            new { PlayerId = Guid.Parse("11111111-1111-1111-1111-111111111111") });

        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(
            HttpStatusCode.Created,
            because: body);

        var payload = await response.Content.ReadFromJsonAsync<StartRunResponse>();

        payload.Should().NotBeNull();

        return payload!;
    }
}
