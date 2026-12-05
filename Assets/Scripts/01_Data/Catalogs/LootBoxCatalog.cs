using System;
using System.Collections.Generic;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Các loại Loot Box và bảng phần thưởng. Mỗi lần mở rút đúng một dòng theo trọng số.
    /// Hộp 0 (Supply) có một lượt mở miễn phí sau mỗi <see cref="FreeCooldownHours"/> giờ.
    /// </summary>
    public static class LootBoxCatalog
    {
        public const int FreeBoxIndex = 0;
        public const int FreeCooldownHours = 4;

        public readonly struct Reward
        {
            public int Weight { get; }
            public int Coins { get; }
            public int Gems { get; }
            public int Energy { get; }

            public Reward(int weight, int coins, int gems = 0, int energy = 0)
            {
                Weight = weight;
                Coins = coins;
                Gems = gems;
                Energy = energy;
            }
        }

        public sealed class Box
        {
            public string Name { get; }
            public CurrencyType Currency { get; }
            public int Price { get; }
            public IReadOnlyList<Reward> Rewards { get; }

            public Box(string name, CurrencyType currency, int price, params Reward[] rewards)
            {
                Name = name;
                Currency = currency;
                Price = price;
                Rewards = Array.AsReadOnly(rewards);
            }
        }

        public static IReadOnlyList<Box> Boxes { get; } = Array.AsReadOnly(new[]
        {
            new Box("SUPPLY CRATE", CurrencyType.Gold, 300,
                new Reward(45, 200),
                new Reward(30, 400),
                new Reward(15, 150, 0, 5),
                new Reward(8, 300, 5),
                new Reward(2, 1000, 10)),
            new Box("TECH CRATE", CurrencyType.Gem, 30,
                new Reward(40, 1200),
                new Reward(25, 800, 0, 10),
                new Reward(20, 600, 15),
                new Reward(12, 2000, 10),
                new Reward(3, 3000, 40, 15)),
            new Box("NOVA CRATE", CurrencyType.Gem, 100,
                new Reward(40, 4000, 20),
                new Reward(30, 3000, 40, 15),
                new Reward(20, 6000, 50),
                new Reward(8, 8000, 80, 30),
                new Reward(2, 15000, 200, 30))
        });

        /// <summary>Chọn phần thưởng theo trọng số. <paramref name="roll01"/> trong [0, 1).</summary>
        public static Reward Roll(int boxIndex, float roll01)
        {
            IReadOnlyList<Reward> rewards = Boxes[boxIndex].Rewards;
            int total = 0;
            for (int i = 0; i < rewards.Count; i++)
                total += rewards[i].Weight;

            int pick = (int)(Math.Max(0f, Math.Min(roll01, 0.999999f)) * total);
            for (int i = 0; i < rewards.Count; i++)
            {
                pick -= rewards[i].Weight;
                if (pick < 0)
                    return rewards[i];
            }
            return rewards[rewards.Count - 1];
        }
    }
}
