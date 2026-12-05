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

        public static LootBoxArtSO Load() => Resources.Load<LootBoxArtSO>("LootBoxArt");

        public Sprite Get(int index, bool isOpen)
        {
            Sprite[] set = isOpen ? open : closed;
            return set != null && index >= 0 && index < set.Length ? set[index] : null;
        }
    }
}
