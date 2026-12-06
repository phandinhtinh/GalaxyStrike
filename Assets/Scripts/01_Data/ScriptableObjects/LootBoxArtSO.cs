using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Ảnh rương theo thứ tự <see cref="LootBoxCatalog.Boxes"/>. Asset đặt ở Resources/LootBoxArt
    /// để popup dựng bằng code nạp được; ảnh gốc nằm ở Art/UI/LootBox.
    /// </summary>
    [CreateAssetMenu(fileName = "LootBoxArt", menuName = "GalaxyStrike/Loot Box Art")]
    public sealed class LootBoxArtSO : ScriptableObject
    {
        public Sprite[] closed;
        public Sprite[] open;
        /// <summary>Shop card backdrop per box; corners are already rounded to fit the card frame.</summary>
        public Sprite[] cardBackground;

        public static LootBoxArtSO Load() => Resources.Load<LootBoxArtSO>("LootBoxArt");

        public Sprite Get(int index, bool isOpen)
        {
            return Pick(isOpen ? open : closed, index);
        }

        public Sprite GetCardBackground(int index) => Pick(cardBackground, index);

        private static Sprite Pick(Sprite[] set, int index)
        {
            return set != null && index >= 0 && index < set.Length ? set[index] : null;
        }
    }
}
