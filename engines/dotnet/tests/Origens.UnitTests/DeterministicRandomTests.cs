using NUnit.Framework;
using Origens.Determinism;

namespace Origens.UnitTests;

[TestFixture]
public sealed class DeterministicRandomTests
{
    [Test]
    public void EqualSeedsProduceEqualStreams()
    {
        var left = new DeterministicRandom(42);
        var right = new DeterministicRandom(42);
        for (var index = 0; index < 100; index++)
            Assert.That(left.NextUInt64(), Is.EqualTo(right.NextUInt64()));
    }

    [Test]
    public void RestoreCheckpointReplaysTheSameSequence()
    {
        var random = new DeterministicRandom(123);
        _ = random.NextUInt64();
        var checkpoint = random.Capture();
        var expected = Enumerable.Range(0, 8).Select(_ => random.NextUInt64()).ToArray();
        random.Restore(checkpoint);
        var actual = Enumerable.Range(0, 8).Select(_ => random.NextUInt64()).ToArray();
        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void UnitIntervalValuesStayWithinHalfOpenRange()
    {
        var values = Enumerable.Range(0, 1000).Select(_ => new DeterministicRandom((ulong)_).NextUnit());
        Assert.That(values, Is.All.GreaterThanOrEqualTo(0).And.LessThan(1));
    }
}
