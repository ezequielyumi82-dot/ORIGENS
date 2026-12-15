using NUnit.Framework;
using Origens.Biology;

namespace Origens.UnitTests;

[TestFixture]
public sealed class MultiResourceEnvironmentTests
{
    [Test]
    public void SharedDemandUsesOneStockAndProportionalFulfillment()
    {
        var result = MultiResourceEnvironment.AllocateTick(
            new[] { new ResourceStock("water", 4, 10, 0, "L") },
            new[]
            {
                new ResourceConsumer("specialist", 3, new[] { new ResourceDemand("water", 1) }),
                new ResourceConsumer("generalist", 3, new[] { new ResourceDemand("water", 1) })
            });
        Assert.That(result.Balances["water"].TotalDemand, Is.EqualTo(6));
        Assert.That(result.Balances["water"].Consumed, Is.EqualTo(4));
        Assert.That(result.SatisfactionByConsumer["specialist"], Is.EqualTo(2.0 / 3.0));
        Assert.That(result.SatisfactionByConsumer["generalist"], Is.EqualTo(2.0 / 3.0));
        Assert.That(result.FinalStocks["water"].Stock, Is.EqualTo(0));
    }

    [Test]
    public void ScarceEssentialResourceLimitsConsumerSatisfaction()
    {
        var result = MultiResourceEnvironment.AllocateTick(
            new[] { new ResourceStock("water", 2, 10, 0, "L") },
            new[] { new ResourceConsumer("species", 4, new[] { new ResourceDemand("water", 1) }) });
        Assert.That(result.SatisfactionByConsumer["species"], Is.EqualTo(0.5));
    }

    [Test]
    public void RegenerationOverflowAndStockBalanceAreExplicit()
    {
        var result = MultiResourceEnvironment.AllocateTick(
            new[] { new ResourceStock("nutrients", 9, 10, 4, "kg") },
            Array.Empty<ResourceConsumer>());
        var balance = result.Balances["nutrients"];
        Assert.That(balance.RegenerationAdded, Is.EqualTo(1));
        Assert.That(balance.DiscardedOverflow, Is.EqualTo(3));
        Assert.That(balance.InitialStock + balance.RequestedRegeneration,
            Is.EqualTo(balance.FinalStock + balance.Consumed + balance.DiscardedOverflow));
    }

    [Test]
    public void NoEssentialDemandIsNeutralAndUnknownResourcesAreRejected()
    {
        var result = MultiResourceEnvironment.AllocateTick(
            new[] { new ResourceStock("water", 0, 10, 0, "L") },
            new[] { new ResourceConsumer("observer", 8,
                new[] { new ResourceDemand("water", 0, false) }) });
        Assert.That(result.SatisfactionByConsumer["observer"], Is.EqualTo(1));
        Assert.Throws<ArgumentException>(() => MultiResourceEnvironment.AllocateTick(
            new[] { new ResourceStock("water", 1, 10, 0, "L") },
            new[] { new ResourceConsumer("species", 1,
                new[] { new ResourceDemand("biomass", 1) }) }));
    }
}
