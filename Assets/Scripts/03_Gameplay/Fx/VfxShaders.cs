using UnityEngine;

/// <summary>
/// Tìm shader cộng sáng (additive) cho các hiệu ứng tạo bằng code.
/// Shader.Find trả về null trên bản build nếu shader bị strip (không có material nào
/// trong build tham chiếu tới nó), khiến new Material(null) ném lỗi -> có chuỗi dự phòng.
/// </summary>
public static class VfxShaders
{
    private static Shader additive;

    public static Shader Additive
    {
        get
        {
            if (additive != null)
                return additive;

            // Material trong Resources luôn được đóng gói vào build -> shader của nó chắc chắn còn.
            Material template = Resources.Load<Material>("Vfx/CombatAdditive");
            if (template != null) additive = template.shader;
            if (additive == null) additive = Shader.Find("Legacy Shaders/Particles/Additive");
            if (additive == null) additive = Shader.Find("Mobile/Particles/Additive");
            if (additive == null) additive = Shader.Find("Sprites/Default");
            if (additive == null)
                Debug.LogWarning("[VfxShaders] Không tìm thấy shader additive nào trong build.");
            return additive;
        }
    }
}
