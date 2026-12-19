using System;

namespace Fallaball.Core
{
    /// <summary>Small deterministic xorshift RNG so a seed always produces the same world (daily challenges, tests).</summary>
    public sealed class SeededRandom
    {
        private uint _state;

        public SeededRandom(int seed)
        {
            _state = unchecked((uint)seed * 2654435761u + 0x9E3779B9u);
            if (_state == 0) _state = 1;
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public static int Mix(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)(h ^ (h >> 16));
            }
        }

        public uint NextUInt()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }

        /// <summary>Uniform float in [0,1).</summary>
        public float Value => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * Value;

        /// <summary>Integer in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive) => maxExclusive <= min ? min : min + (int)(NextUInt() % (uint)(maxExclusive - min));

        public bool Chance(float probability) => Value < probability;

        public int Sign() => Chance(0.5f) ? 1 : -1;
    }
}
