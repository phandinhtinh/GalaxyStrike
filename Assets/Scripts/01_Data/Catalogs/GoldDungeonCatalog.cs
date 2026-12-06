using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Gold Dungeon: chế độ cày Coin, không tiêu năng lượng mà dùng vé ngày. Màn theo
    /// màn xa nhất đã qua; thắng nhận đủ thưởng, thua nhận phần theo số quái đã hạ.
    /// </summary>
    public static class GoldDungeonCatalog
    {
        public const string ModeName = "GoldDungeon";
        public const int DailyTickets = 2;

        /// <summary>Màn dùng cho Dungeon: màn cao nhất đã qua (người mới: màn 1).</summary>
        public static int Stage(int highestCleared, int maxLevels) => Mathf.Clamp(highestCleared, 1, maxLevels);

        /// <summary>Coin khi qua hết Dungeon (~3 lần thưởng màn chiến dịch cùng cấp).</summary>
        public static int Reward(int stage) => 200 + stage * 30;

        /// <summary>Coin khi thua: theo tỉ lệ quái đã hạ.</summary>
        public static int PartialReward(int stage, int kills, int total) =>
            total <= 0 ? 0 : Reward(stage) * Mathf.Clamp(kills, 0, total) / total;
    }
}
