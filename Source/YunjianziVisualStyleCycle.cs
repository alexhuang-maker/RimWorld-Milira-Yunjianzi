namespace Yunjianzi
{
    // A bag is local to one effect family. Drawing it never advances combat RNG.
    internal sealed class VisualStyleCycle
    {
        private readonly int[] bag;
        private uint state;
        private int cursor, last = -1;

        internal VisualStyleCycle(int count, uint seed)
        {
            bag = new int[count];
            for (int i = 0; i < count; i++) bag[i] = i;
            cursor = count;
            state = seed;
        }

        internal int Next()
        {
            if (cursor == bag.Length)
            {
                for (int i = bag.Length - 1; i > 0; i--)
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    Swap(i, (int)(state % (uint)(i + 1)));
                }
                if (bag[0] == last) Swap(0, bag.Length - 1);
                cursor = 0;
            }
            return last = bag[cursor++];
        }

        private void Swap(int a, int b)
        {
            int old = bag[a];
            bag[a] = bag[b];
            bag[b] = old;
        }
    }
}
