using Leds.GameEngine.Infrastructure.Generation;
using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Bosses;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Reachability;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Types;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.UnitTests.Common.Factories;

public static class TestGeneratorFactory
{
    public static DeterministicRunGenerator CreateDeterministicRunGenerator(
        StubCatalogContentGateway? catalogContentGateway = null)
    {
        return new DeterministicRunGenerator(
            new SeededRandomFactory(),
            new CatalogMarkovRoomTypeResolver(new StubCatalogContentGateway()),
            new RoomReachabilitySelector(),
            catalogContentGateway ?? new StubCatalogContentGateway(),
            new HardcodedRoomTypeGenerationProfileProvider(),
            new RoomBossProfileResolver(catalogContentGateway ?? new StubCatalogContentGateway()));
    }
}
