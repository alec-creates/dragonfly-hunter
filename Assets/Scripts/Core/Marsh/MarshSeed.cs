using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Marsh seeds and their short shareable form. A code is 7 characters of Crockford base-32 (digits and letters
    /// without I, L, O, U), so it reads aloud and types cleanly in a lobby. Parsing ignores case, spaces and dashes, and
    /// accepts the usual look-alikes (O for 0, I and L for 1).
    /// </summary>
    public static class MarshSeed
    {
        public const int CodeLength = 7;

        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        /// <summary>A fresh seed for a new marsh. Not reproducible on purpose; share it with <see cref="ToCode"/>.</summary>
        public static int NewSeed()
        {
            byte[] bytes = Guid.NewGuid().ToByteArray();
            return BitConverter.ToInt32(bytes, 0) ^ BitConverter.ToInt32(bytes, 8);
        }

        public static string ToCode(int seed)
        {
            uint value = unchecked((uint)seed);
            var chars = new char[CodeLength];
            for (int i = CodeLength - 1; i >= 0; i--)
            {
                chars[i] = Alphabet[(int)(value & 31u)];
                value >>= 5;
            }
            return new string(chars);
        }

        /// <summary>Reads a code typed by a player. False for anything that is not exactly one seed's code.</summary>
        public static bool TryParse(string code, out int seed)
        {
            seed = 0;
            if (string.IsNullOrEmpty(code)) return false;

            ulong value = 0;
            int digits = 0;
            foreach (char raw in code)
            {
                if (raw == '-' || raw == ' ') continue;
                int digit = DigitOf(raw);
                if (digit < 0 || ++digits > CodeLength) return false;
                value = (value << 5) | (uint)digit;
            }

            if (digits != CodeLength || value > uint.MaxValue) return false;
            seed = unchecked((int)(uint)value);
            return true;
        }

        private static int DigitOf(char c)
        {
            c = char.ToUpperInvariant(c);
            if (c == 'O') return 0;
            if (c == 'I' || c == 'L') return 1;
            return Alphabet.IndexOf(c);
        }
    }
}
