using FluentAssertions;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.PalaceLaws;

public sealed class RetiredPalaceLawsTests
{
    [Theory]
    [InlineData("law.presentations")]
    [InlineData("law.reflet")]
    [InlineData("law.oubli-partiel")]
    [InlineData("law.nom-retenu")]
    [InlineData("law.temoin")]
    [InlineData("law.abondance")]
    [InlineData("law.invitation")]
    [InlineData("law.impot-seuil")]
    [InlineData("law.preteur")]
    [InlineData("law.chandelle")]
    [InlineData("LAW.SANCTUAIRE")]
    public void RetiredLawsCannotEnterRun(string key)
    {
        var run = TestGameEngineFactory.CreateRun();
        var law = PalaceLaw.Create(key, "Loi retirée", "1.0", [PalaceLawDomain.Combat]);

        run.PromulgateLaw(law).Should().BeFalse();
        run.ActivatePalaceLaw(law);

        run.ActivePalaceLaws.Should().BeEmpty();
        run.LastPromulgationFloorIndex.Should().BeNull();
    }

    [Theory]
    [InlineData("law.miroir")]
    [InlineData("law.repit")]
    [InlineData("law.tapis-propre")]
    public void OtherLawsStillEnterRun(string key)
    {
        var run = TestGameEngineFactory.CreateRun();
        var law = PalaceLaw.Create(key, "Loi conservée", "1.0", [PalaceLawDomain.Combat]);
        run.PromulgateLaw(law).Should().BeTrue();
        run.ActivePalaceLaws.Should().ContainSingle(x => x.Key == key);
    }
}
