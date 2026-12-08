using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Ảnh bảng kết quả trận (Battle Victory / Battle Defeat). Asset ở Resources/BattleResultArt
    /// để <see cref="BattleResultView"/> dựng bằng code nạp được; ảnh gốc nằm ở Art/UI/BattleResult.
    /// </summary>
    [CreateAssetMenu(fileName = "BattleResultArt", menuName = "GalaxyStrike/Battle Result Art")]
    public sealed class BattleResultArtSO : ScriptableObject
    {
        public Sprite victoryHeader;
        public Sprite defeatHeader;
        public Sprite panel;
        public Sprite hexVictory;
        public Sprite hexDefeat;
        public Sprite rowBar;
        public Sprite rewardTile;
        public Sprite confirmButton;
        public Sprite secondaryButton;
        public Sprite coinIcon;
        public Sprite expIcon;
        public Sprite gemIcon;
        public Sprite killIcon;

        private static BattleResultArtSO cached;
        public static BattleResultArtSO Load() => cached != null ? cached : cached = Resources.Load<BattleResultArtSO>("BattleResultArt");
    }
}
