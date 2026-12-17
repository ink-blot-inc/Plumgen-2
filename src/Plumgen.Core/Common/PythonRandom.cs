namespace Plumgen.Core.Common;

/// <summary>
/// implements the mt19937 sequence used by plumgen 1. matching both seeding and draw order lets regression tests
/// reproduce generated biomes.
/// </summary>
/// <remarks>
/// ported from cpython 3.13 (<c>Modules/_randommodule.c</c> and <c>Lib/random.py</c>). supports random(), getrandbits(),
/// randint(), choice(), choices() and uniform(), with the same steps, so every draw uses the same numbers.
/// </remarks>
public sealed class PythonRandom
{
    private const int N = 624;
    private const int M = 397;
    private readonly uint[] _state = new uint[N];
    private int _index = N + 1;

    /// <summary>seeded like python's random.seed(seed) with an integer.</summary>
    public PythonRandom(long seed)
    {
        Seed(seed);
    }

    /// <summary>seeded from the clock and the os (like python's random.seed() without a seed).</summary>
    public PythonRandom() : this(Random.Shared.NextInt64(long.MaxValue))
    {
    }

    /// <summary>like random.seed(n): the number's 32-bit parts (lowest first) mixed into the state.</summary>
    public void Seed(long seed)
    {
        ulong value = (ulong)Math.Abs(seed);
        var key = new List<uint>();
        do
        {
            key.Add((uint)value);
            value >>= 32;
        }
        while (value > 0);
        InitByArray(key);
    }

    /// <summary>random.random(): a number in [0, 1), with 53 random bits.</summary>
    public double NextDouble()
    {
        uint a = NextUInt32() >> 5, b = NextUInt32() >> 6;
        return ((a * 67108864.0) + b) * (1.0 / 9007199254740992.0);
    }

    /// <summary>random.getrandbits(k) for k up to 64.</summary>
    public ulong GetRandBits(int k)
    {
        if (k <= 32)
        {
            return k == 0 ? 0 : NextUInt32() >> (32 - k);
        }
        // several 32-bit words, lowest first; the last one keeps only its top bits
        ulong result = 0;
        for (int i = 0, bits = k; bits > 0; i++, bits -= 32)
        {
            uint word = NextUInt32();
            if (bits < 32)
            {
                word >>= 32 - bits;
            }
            result |= (ulong)word << (32 * i);
        }
        return result;
    }

    /// <summary>random.randint(a, b): a whole number from a to b, both included.</summary>
    public long RandInt(long a, long b) => a + (long)RandBelow((ulong)(b - a + 1));

    /// <summary>random.choice(items): one of the items.</summary>
    public T Choice<T>(IReadOnlyList<T> items) =>
        items.Count == 0 ? throw new ArgumentException("Can't choose from an empty list.", nameof(items)) : items[(int)RandBelow((ulong)items.Count)];

    /// <summary>random.choices(items)[0]: one of the items, every one equally likely.</summary>
    public T Choices<T>(IReadOnlyList<T> items) => items[(int)Math.Floor(NextDouble() * items.Count)];

    /// <summary>samples one item in proportion to its weight by searching cumulative weights.</summary>
    public T Choices<T>(IReadOnlyList<T> items, IReadOnlyList<double> weights)
    {
        var cumulative = new double[weights.Count];
        double total = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            total += weights[i];
            cumulative[i] = total;
        }
        if (total <= 0)
        {
            throw new ArgumentException("The weights must add up to more than 0.", nameof(weights));
        }
        return items[BisectRight(cumulative, NextDouble() * total, items.Count - 1)];
    }

    /// <summary>random.uniform(a, b): a number between a and b.</summary>
    public double Uniform(double a, double b) => a + ((b - a) * NextDouble());

    // match cpython's rejection sampling. draw enough bits for the bound and retry values outside the range.
    private ulong RandBelow(ulong n)
    {
        int k = 64 - System.Numerics.BitOperations.LeadingZeroCount(n);
        ulong r = GetRandBits(k);
        while (r >= n)
        {
            r = GetRandBits(k);
        }
        return r;
    }

    // bisect.bisect_right(values, x, 0, hi)
    private static int BisectRight(double[] values, double x, int hi)
    {
        int lo = 0;
        while (lo < hi)
        {
            int middle = (lo + hi) / 2;
            if (x < values[middle])
            {
                hi = middle;
            }
            else
            {
                lo = middle + 1;
            }
        }
        return lo;
    }

    // mt19937 (as in cpython's _randommodule.c)

    private void InitGenRand(uint seed)
    {
        _state[0] = seed;
        for (int i = 1; i < N; i++)
        {
            _state[i] = (1812433253u * (_state[i - 1] ^ (_state[i - 1] >> 30))) + (uint)i;
        }
        _index = N;
    }

    private void InitByArray(List<uint> key)
    {
        InitGenRand(19650218u);
        int i = 1, j = 0;
        for (int k = Math.Max(N, key.Count); k > 0; k--)
        {
            _state[i] = (_state[i] ^ ((_state[i - 1] ^ (_state[i - 1] >> 30)) * 1664525u)) + key[j] + (uint)j;
            i++;
            j++;
            if (i >= N)
            {
                _state[0] = _state[N - 1];
                i = 1;
            }
            if (j >= key.Count)
            {
                j = 0;
            }
        }
        for (int k = N - 1; k > 0; k--)
        {
            _state[i] = (_state[i] ^ ((_state[i - 1] ^ (_state[i - 1] >> 30)) * 1566083941u)) - (uint)i;
            i++;
            if (i >= N)
            {
                _state[0] = _state[N - 1];
                i = 1;
            }
        }
        _state[0] = 0x80000000u; // makes sure the state isn't all zeros
    }

    private uint NextUInt32()
    {
        if (_index >= N)
        {
            for (int k = 0; k < N; k++)
            {
                uint y = (_state[k] & 0x80000000u) | (_state[(k + 1) % N] & 0x7fffffffu);
                _state[k] = _state[(k + M) % N] ^ (y >> 1) ^ ((y & 1) != 0 ? 0x9908b0dfu : 0);
            }
            _index = 0;
        }
        uint value = _state[_index++];
        value ^= value >> 11;
        value ^= (value << 7) & 0x9d2c5680u;
        value ^= (value << 15) & 0xefc60000u;
        value ^= value >> 18;
        return value;
    }
}
