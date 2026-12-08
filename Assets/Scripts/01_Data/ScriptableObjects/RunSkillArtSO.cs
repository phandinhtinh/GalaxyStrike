using UnityEngine;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Ảnh cho hệ kỹ năng trong trận. Asset đặt ở Resources/RunSkillArt để UI dựng bằng code
    /// nạp được; ảnh gốc nằm ở Art/UI/RunSkills. Thiếu ảnh thì UI vẽ khối màu thay thế.
    /// </summary>
    [CreateAssetMenu(fileName = "RunSkillArt", menuName = "GalaxyStrike/Run Skill Art")]
    public sealed class RunSkillArtSO : ScriptableObject
    {
        [Tooltip("Icon theo thứ tự RunSkillCatalog.Id")]
        public Sprite[] icons;
        public Sprite weaponCard;
        public Sprite statCard;
        public Sprite drone;
        [Tooltip("Nút Skill Lab ở cột phải màn Home")]
        public Sprite labButton;
        [Tooltip("Nút REFRESH ở bảng chọn kỹ năng (có sẵn icon xoay vòng bên trái)")]
        public Sprite rerollButton;

        private static RunSkillArtSO cached;
        public static RunSkillArtSO Load() => cached != null ? cached : cached = Resources.Load<RunSkillArtSO>("RunSkillArt");

        public Sprite Icon(RunSkillCatalog.Id id) =>
            icons != null && (int)id < icons.Length ? icons[(int)id] : null;
    }
}
