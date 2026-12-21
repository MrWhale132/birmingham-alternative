using System;

namespace BrassEngine.Core
{
    /// <summary>
    /// Converts between income track index (0..99) and £ income per round.
    /// Index 10 = £0. Below 10 is negative (-1 to -10). Above 10 rises in Brass-style steps.
    /// </summary>
    public static class IncomeTrack
    {
        public const int MinIndex = 0;
        public const int ZeroIndex = 10;
        public const int MaxIndex = 99;

        public static int GetIncomeValue(int index)
        {
            index = Clamp(index);
            if (index <= 10) return index - 10;          // 0 -> -10, 10 -> 0
            if (index <= 30) return (index - 10 + 1) / 2; // 11..12 -> +1, 29..30 -> +10
            if (index <= 60) return 10 + (index - 30 + 2) / 3; // 31..60 -> +11..+20
            return 20 + (index - 60 + 3) / 4;             // 61..99 -> +21..+30
        }

        public static int Advance(int currentIndex, int steps)
        {
            return Clamp(currentIndex + steps);
        }

        public static int DropIncomeLevels(int currentIndex, int levelsToDrop)
        {
            int targetIncome = GetIncomeValue(currentIndex) - levelsToDrop;
            if (targetIncome < -10) targetIncome = -10;

            // Find the highest index that yields <= targetIncome (standard Brass loan drop)
            for (int i = currentIndex; i >= MinIndex; i--)
            {
                if (GetIncomeValue(i) <= targetIncome)
                    return i;
            }
            return MinIndex;
        }

        public static int Clamp(int index)
        {
            if (index < MinIndex) return MinIndex;
            if (index > MaxIndex) return MaxIndex;
            return index;
        }
    }
}
