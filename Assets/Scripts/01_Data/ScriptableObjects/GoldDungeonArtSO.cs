using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>Ảnh Gold Dungeon (Resources/GoldDungeonArt). Ảnh gốc ở Art/UI/GoldDungeon.</summary>
    [CreateAssetMenu(fileName = "GoldDungeonArt", menuName = "GalaxyStrike/Gold Dungeon Art")]
    public sealed class GoldDungeonArtSO : ScriptableObject
    {
        public Sprite button;

        private static GoldDungeonArtSO cached;
        public static GoldDungeonArtSO Load() => cached != null ? cached : cached = Resources.Load<GoldDungeonArtSO>("GoldDungeonArt");
    }
}
