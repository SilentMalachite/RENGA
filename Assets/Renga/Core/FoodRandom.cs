using System;

namespace Renga.Core
{
    public interface IFoodRandom
    {
        int NextIndex(int count);
    }

    public sealed class FoodRandom : IFoodRandom
    {
        private readonly Random random;

        public FoodRandom() => random = new Random();
        public FoodRandom(int seed) => random = new Random(seed);

        public int NextIndex(int count) => random.Next(count);
    }
}
