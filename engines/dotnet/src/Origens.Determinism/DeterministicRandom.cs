using Origens.Abstractions;

namespace Origens.Determinism;

/// <summary>
/// Xoshiro256** pseudo-random generator initialized through SplitMix64.
/// Reproducibility is defined for this implementation and version.
/// </summary>
public sealed class DeterministicRandom : ICheckpointableRandomSource
{
    public const string CurrentAlgorithmId = "xoshiro256starstar-splitmix64-v1";
    public string AlgorithmId => CurrentAlgorithmId;

    private ulong _s0;
    private ulong _s1;
    private ulong _s2;
    private ulong _s3;

    public DeterministicRandom(ulong seed)
    {
        var state = seed;
        _s0 = SplitMix64(ref state);
        _s1 = SplitMix64(ref state);
        _s2 = SplitMix64(ref state);
        _s3 = SplitMix64(ref state);
        if ((_s0 | _s1 | _s2 | _s3) == 0) _s0 = 1;
    }

    public ulong NextUInt64()
    {
        var result = RotateLeft(_s1 * 5, 7) * 9;
        var t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = RotateLeft(_s3, 45);
        return result;
    }

    public double NextUnit() => (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
    public RandomCheckpoint Capture() => new(_s0, _s1, _s2, _s3);

    public void Restore(RandomCheckpoint checkpoint)
    {
        if ((checkpoint.S0 | checkpoint.S1 | checkpoint.S2 | checkpoint.S3) == 0)
            throw new ArgumentException("A checkpoint cannot contain an all-zero state.", nameof(checkpoint));
        _s0 = checkpoint.S0;
        _s1 = checkpoint.S1;
        _s2 = checkpoint.S2;
        _s3 = checkpoint.S3;
    }

    private static ulong SplitMix64(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        var value = state;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    private static ulong RotateLeft(ulong value, int shift) => (value << shift) | (value >> (64 - shift));
}
