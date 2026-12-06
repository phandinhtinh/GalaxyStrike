using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>Chân dung phi công theo PilotCatalog (Resources/PilotArt). Ảnh gốc ở Art/UI/Pilots.</summary>
    [CreateAssetMenu(fileName = "PilotArt", menuName = "GalaxyStrike/Pilot Art")]
    public sealed class PilotArtSO : ScriptableObject
    {
        public Sprite[] portraits;

        private static PilotArtSO cached;
        public static PilotArtSO Load() => cached != null ? cached : cached = Resources.Load<PilotArtSO>("PilotArt");

        public Sprite Portrait(int id) => portraits != null && id >= 0 && id < portraits.Length ? portraits[id] : null;

        /// <summary>Chân dung phi công đang chọn (null nếu chưa có ảnh: giữ avatar cũ).</summary>
        public static Sprite Selected()
        {
            PilotArtSO art = Load();
            var save = GalaxyStrike.Save.SaveManager.Instance;
            return art != null && save != null ? art.Portrait(save.SelectedPilot) : null;
        }
    }
}
