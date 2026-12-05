using System;
using System.Collections.Generic;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Kỹ năng roguelike trong trận: lên cấp thì chọn 1 trong 3 thẻ ngẫu nhiên.
    /// Vũ khí phụ chiếm slot (tối đa <see cref="MaxWeapons"/>), chỉ số thì không giới hạn.
    /// Chỉ chứa dữ liệu + luật rút thẻ; hiệu ứng gameplay nằm ở RunSkills.
    /// </summary>
    public static class RunSkillCatalog
    {
        public const int MaxWeapons = 3;
        public const int ChoiceCount = 3;

        public enum Id { Missile, Drone, SideCannon, Shockwave, Lightning, Firepower, Attack, RapidFire, Hull, Barrier }

        public sealed class Skill
        {
            public Id Id;
            public string Name;
            public bool IsWeapon;
            public int MaxLevel;
            /// <summary>Mô tả theo cấp sắp nhận (index 0 = cấp 1).</summary>
            public string[] Levels;
        }

        public static readonly Skill[] All =
        {
            new Skill { Id = Id.Missile, Name = "HOMING MISSILE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Fires a homing missile every 2s", "+1 missile per salvo", "Salvo every 1.6s", "+1 missile per salvo", "Salvo every 1.2s" } },
            new Skill { Id = Id.Drone, Name = "WINGMAN DRONE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "A drone flies beside you and shoots", "Second drone joins", "Drones fire 25% faster", "Drones fire twin shots", "Drones fire 25% faster" } },
            new Skill { Id = Id.SideCannon, Name = "SIDE CANNONS", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Fires angled shots to both sides", "Fire rate +20%", "+1 shot per side", "Fire rate +20%", "+1 shot per side" } },
            new Skill { Id = Id.Shockwave, Name = "SHOCKWAVE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Blast hits nearby enemies every 4s", "Radius +20%", "Damage +2", "Blast every 3s", "Blast also clears enemy bullets" } },
            new Skill { Id = Id.Lightning, Name = "CHAIN LIGHTNING", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Zaps 2 enemies every 2.5s", "+1 target", "Damage +2", "+2 targets", "Zap every 1.6s" } },
            new Skill { Id = Id.Firepower, Name = "FIREPOWER", MaxLevel = 4, Levels = new[]
                { "Main gun +1 bullet", "Main gun +1 bullet", "Main gun +1 bullet", "Main gun +1 bullet" } },
            new Skill { Id = Id.Attack, Name = "ATTACK UP", MaxLevel = 3, Levels = new[]
                { "All damage +1", "All damage +1", "All damage +1" } },
            new Skill { Id = Id.RapidFire, Name = "RAPID FIRE", MaxLevel = 5, Levels = new[]
                { "Main gun fire rate +12%", "Main gun fire rate +12%", "Main gun fire rate +12%", "Main gun fire rate +12%", "Main gun fire rate +12%" } },
            new Skill { Id = Id.Hull, Name = "REINFORCED HULL", MaxLevel = 3, Levels = new[]
                { "Max HP +1 and repair 1", "Max HP +1 and repair 1", "Max HP +1 and repair 1" } },
            new Skill { Id = Id.Barrier, Name = "AUTO BARRIER", MaxLevel = 3, Levels = new[]
                { "Shield for 1.5s every 14s", "Shield every 11s", "Shield every 8s" } },
        };

        public static Skill Get(Id id) => All[(int)id];

        /// <summary>
        /// Rút tối đa <see cref="ChoiceCount"/> thẻ khác nhau. Bỏ thẻ đã max cấp, thẻ
        /// <paramref name="isBlocked"/> loại, và vũ khí mới khi đã đủ slot.
        /// Trả về danh sách rỗng khi không còn gì để nâng.
        /// </summary>
        public static List<Id> Roll(IReadOnlyDictionary<Id, int> owned, Random rng, Func<Id, bool> isBlocked = null)
        {
            int weapons = 0;
            foreach (KeyValuePair<Id, int> pair in owned)
                if (pair.Value > 0 && Get(pair.Key).IsWeapon) weapons++;

            var pool = new List<Id>();
            foreach (Skill skill in All)
            {
                owned.TryGetValue(skill.Id, out int level);
                if (level >= skill.MaxLevel) continue;
                if (skill.IsWeapon && level == 0 && weapons >= MaxWeapons) continue;
                if (isBlocked != null && isBlocked(skill.Id)) continue;
                pool.Add(skill.Id);
            }

            var picks = new List<Id>(ChoiceCount);
            while (picks.Count < ChoiceCount && pool.Count > 0)
            {
                int i = rng.Next(pool.Count);
                picks.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return picks;
        }

        /// <summary>EXP cần để lên cấp kế tiếp: base theo số quái của màn, tăng 20% mỗi cấp.</summary>
        public static int ExpToNext(int runLevel, int enemiesInLevel)
        {
            // ~10 lần chọn thẻ nếu hạ hết quái của màn.
            int baseExp = Math.Max(3, enemiesInLevel / 18);
            return (int)Math.Ceiling(baseExp * (1f + 0.2f * (runLevel - 1)));
        }
    }
}
