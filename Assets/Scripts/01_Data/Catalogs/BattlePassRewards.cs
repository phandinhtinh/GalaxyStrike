using System;
using System.Collections.Generic;

namespace GalaxyStrike.Data
{
    public static class BattlePassRewards
    {
        /// <summary>Mỗi mùa Battle Pass kéo dài 28 ngày (theo UTC).</summary>
        public const int SeasonLengthDays = 28;

        /// <summary>Ngày bắt đầu mùa 1 (thứ Hai, 00:00 UTC). Các mùa sau nối tiếp nhau.</summary>
        public static readonly DateTime SeasonEpoch = new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Số mùa (bắt đầu từ 1) tại thời điểm <paramref name="utc"/>.</summary>
        public static int SeasonAt(DateTime utc)
        {
            if (utc <= SeasonEpoch)
                return 1;
            return (int)((utc - SeasonEpoch).TotalDays / SeasonLengthDays) + 1;
        }

        /// <summary>Thời điểm (UTC) mùa <paramref name="season"/> kết thúc.</summary>
        public static DateTime SeasonEnd(int season) => SeasonEpoch.AddDays(Math.Max(1, season) * SeasonLengthDays);

        public readonly struct Tier
        {
            public int RequiredExperience { get; }
            public int Coins { get; }
            public int Gems { get; }
            public int Energy { get; }

            public Tier(int requiredExperience, int coins, int gems = 0, int energy = 0)
            {
                RequiredExperience = requiredExperience;
                Coins = coins;
                Gems = gems;
                Energy = energy;
            }
        }

        // SaveData stores claims by index in a 32-bit mask (max 31 tiers).
        // Keep existing tiers in this order and only append new ones.
        public static IReadOnlyList<Tier> Tiers { get; } = Array.AsReadOnly(new[]
        {
            new Tier(100, 100),
            new Tier(250, 200),
            new Tier(450, 350),
            new Tier(800, 0, gems: 10),
            new Tier(1300, 500),
            new Tier(2000, 0, energy: 10),
            new Tier(3000, 800),
            new Tier(4500, 0, gems: 20),
            new Tier(6500, 1200),
            new Tier(9000, 0, energy: 20),
            new Tier(12000, 2000),
            new Tier(16000, 0, gems: 40),
            new Tier(20000, 3000, gems: 50)
        });

        /// <summary>Giá mở Premium cho một mùa (gem).</summary>
        public const int PremiumCostGems = 300;

        // Track Premium: cùng mốc XP với Tiers (theo chỉ số), thưởng lớn hơn. Chỉ nối thêm ở cuối.
        public static IReadOnlyList<Tier> PremiumTiers { get; } = Array.AsReadOnly(new[]
        {
            new Tier(100, 0, gems: 20),
            new Tier(250, 500),
            new Tier(450, 0, energy: 15),
            new Tier(800, 0, gems: 30),
            new Tier(1300, 1200),
            new Tier(2000, 0, gems: 40),
            new Tier(3000, 2000),
            new Tier(4500, 0, energy: 30),
            new Tier(6500, 0, gems: 60),
            new Tier(9000, 3000),
            new Tier(12000, 0, gems: 80),
            new Tier(16000, 5000),
            new Tier(20000, 6000, gems: 150)
        });
    }
}
