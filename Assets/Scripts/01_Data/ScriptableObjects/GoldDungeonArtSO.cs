using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>Ảnh Gold Dungeon (Resources/GoldDungeonArt). Ảnh gốc ở Art/UI/GoldDungeon.</summary>
    [CreateAssetMenu(fileName = "GoldDungeonArt", menuName = "GalaxyStrike/Gold Dungeon Art")]
    public sealed class GoldDungeonArtSO : ScriptableObject
    {
        public Sprite button;
        [Tooltip("Nút ENTER trong popup (nút đặc màu có icon play bên trái)")]
        public Sprite enterButton;
        [Tooltip("Khung popup (9-slice). Trống thì dùng khung Backpack chung")]
        public Sprite panelFrame;

        private static GoldDungeonArtSO cached;
        public static GoldDungeonArtSO Load() => cached != null ? cached : cached = Resources.Load<GoldDungeonArtSO>("GoldDungeonArt");
    }
}
