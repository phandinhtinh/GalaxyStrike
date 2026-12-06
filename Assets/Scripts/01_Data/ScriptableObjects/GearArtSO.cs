using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Ảnh trang bị. Asset ở Resources/GearArt để UI dựng bằng code nạp được; ảnh gốc ở
    /// Art/UI/Gear. Thiếu ảnh thì UI dùng khối màu theo độ hiếm.
    /// </summary>
    [CreateAssetMenu(fileName = "GearArt", menuName = "GalaxyStrike/Gear Art")]
    public sealed class GearArtSO : ScriptableObject
    {
        [Tooltip("Icon theo slot * 4 + rarity (GearCatalog.Slot, GearCatalog.Rarity)")]
        public Sprite[] icons;
        [Tooltip("Khung ô theo độ hiếm")]
        public Sprite[] frames;

        private static GearArtSO cached;
        public static GearArtSO Load() => cached != null ? cached : cached = Resources.Load<GearArtSO>("GearArt");

        public Sprite Icon(int slot, int rarity)
        {
            int i = slot * GearCatalog.RarityCount + rarity;
            return icons != null && i >= 0 && i < icons.Length ? icons[i] : null;
        }

        public Sprite Frame(int rarity) =>
            frames != null && rarity >= 0 && rarity < frames.Length ? frames[rarity] : null;
    }
}
