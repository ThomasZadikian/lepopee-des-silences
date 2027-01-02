using Leds.Catalog.Domain.CatalogContent;
using Xunit;

namespace Leds.Catalog.UnitTests;

public sealed class RetiredPalaceContentTests
{
    [Theory]
    [InlineData("intro.wolf")]
    [InlineData("intro.veilleur")]
    [InlineData("intro.particule")]
    [InlineData("intro.porcelaire")]
    [InlineData("intro.mue")]
    [InlineData("intro.lithophage")]
    [InlineData("intro.salamandre")]
    [InlineData("intro.fantome-guerres")]
    [InlineData("intro.allie-tombe")]
    [InlineData("noooluth.guette-vase")]
    [InlineData("story.mina.dream.eye")]
    public void CampaignEnemiesAreNotRetired(string key) => Assert.False(RetiredPalaceContent.Enemy(key));

    [Fact]
    public void HistoricalContentIsSeparateFromFutureContent()
    {
        Assert.True(RetiredPalaceContent.Enemy("canon.enemy.veilleur-tapis"));
        Assert.True(RetiredPalaceContent.Skill("canon.skill.copiste"));
        Assert.True(RetiredPalaceContent.Skill("skill.hall.watcher.guard"));
        Assert.True(RetiredPalaceContent.Room("room.halldentree"));
        Assert.True(RetiredPalaceContent.Room("room.palier"));
        Assert.True(RetiredPalaceContent.Room("room.couloirs"));
        Assert.True(RetiredPalaceContent.Room("room.legacy", "palais"));
        Assert.True(RetiredPalaceContent.Npc("npc.hall-starter-mina"));
        Assert.True(RetiredPalaceContent.Item("item.palace-starter.lantern"));
        Assert.True(RetiredPalaceContent.Boss("boss.final.himlit"));
        Assert.False(RetiredPalaceContent.Room("room.temple.corridor", "temple"));
        Assert.False(RetiredPalaceContent.Boss("boss.salamandre"));
        Assert.False(RetiredPalaceContent.Npc("npc.noooluth.cahida"));
        Assert.False(RetiredPalaceContent.Skill("skill.priere"));
        Assert.False(RetiredPalaceContent.World("palais.acte3"));
        Assert.False(RetiredPalaceContent.Item("item.explorer.cloak"));
    }
}
