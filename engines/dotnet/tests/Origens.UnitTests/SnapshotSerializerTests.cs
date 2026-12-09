using NUnit.Framework;
using Origens.Persistence;

namespace Origens.UnitTests;

[TestFixture]
public sealed class SnapshotSerializerTests
{
    [Test]
    public void SnapshotRoundTripsWithVersionedEnvelope()
    {
        var state = new TestState(14, "stable");
        var bytes = SnapshotSerializer.Serialize("test-model", 8, 123, state);
        var snapshot = SnapshotSerializer.Deserialize<TestState>(bytes);
        Assert.That(snapshot.SchemaVersion, Is.EqualTo(SnapshotSerializer.CurrentSchemaVersion));
        Assert.That(snapshot.ModelId, Is.EqualTo("test-model"));
        Assert.That(snapshot.Tick, Is.EqualTo(8));
        Assert.That(snapshot.Seed, Is.EqualTo(123));
        Assert.That(snapshot.State, Is.EqualTo(state));
    }

    [Test]
    public void UnsupportedSchemaVersionIsRejected()
    {
        var json = System.Text.Encoding.UTF8.GetBytes(
            """{"schemaVersion":99,"modelId":"test","tick":0,"seed":1,"state":{"value":1,"label":"x"}}""");
        Assert.Throws<InvalidDataException>(() => SnapshotSerializer.Deserialize<TestState>(json));
    }

    private sealed record TestState(int Value, string Label);
}
