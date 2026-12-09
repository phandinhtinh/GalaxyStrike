using System;
using System.Collections.Generic;

namespace GalaxyStrike.Data
{
    /// <summary>
    /// Kỹ năng roguelike trong trận: lên cấp thì chọn 1 trong 3 thẻ ngẫu nhiên.
    /// Vũ khí phụ tối đa <see cref="MaxWeapons"/> ô, chỉ số tối đa <see cref="MaxPassives"/> ô.
    /// Chỉ chứa dữ liệu + luật rút thẻ; hiệu ứng gameplay nằm ở RunSkills.
    /// </summary>
    public static class RunSkillCatalog
    {
        public const int MaxWeapons = 5;
        public const int MaxPassives = 5;
        public const int ChoiceCount = 3;

        /// <summary>Bậc Skill Lab cao nhất. 0 = chưa mở khoá (không xuất hiện trong trận).</summary>
        public const int MaxLabLevel = 3;

        // Chỉ thêm vào cuối: save Skill Lab lưu theo số thứ tự Id.
        public enum Id { Missile, Drone, SideCannon, Shockwave, Lightning, Firepower, Attack, RapidFire, Hull, Barrier,
                         SolarLance, StarSaws, NovaSlash, SeekerShards, LuckyStar, VitalCore, PhaseShrink,
                         LanceOvercharge, TwinOrbit, RazorEdge, ShardStorm,
                         TwinLance, EternalLance, BladeBarrier, SawTempest, CrescentNova, EchoSlash, SplinterShards, ShardSwarm }

        public enum Element { None, Physical, Fire, Frost, Energy }

        public sealed class Skill
        {
            public Id Id;
            public string Name;
            public bool IsWeapon;
            public int MaxLevel;
            /// <summary>Mở sẵn ở Skill Lab bậc 1 cho người chơi mới.</summary>
            public bool StartsUnlocked;
            /// <summary>Mô tả theo cấp sắp nhận (index 0 = cấp 1).</summary>
            public string[] Levels;
            /// <summary>Thẻ gắn với vũ khí này: chỉ xuất hiện khi đã có nó, không chiếm ô, không qua Skill Lab.</summary>
            public Id? Requires;
            /// <summary>Tiến hoá: chỉ nhận ở màn chọn riêng khi vũ khí gốc đạt cấp tối đa, chọn 1 trong 2.</summary>
            public bool IsEvolution;

            /// <summary>Thẻ thường (vũ khí/chỉ số) — có ô, có Skill Lab.</summary>
            public bool IsCore => Requires == null;
        }

        public static readonly Skill[] All =
        {
            new Skill { Id = Id.Missile, Name = "HOMING MISSILE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Fires a homing missile every 2s", "+1 missile per salvo", "Salvo every 1.6s", "+1 missile per salvo", "Salvo every 1.2s" } },
            new Skill { Id = Id.Drone, StartsUnlocked = true, Name = "WINGMAN DRONE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "A drone flies beside you and shoots", "Second drone joins", "Drones fire 25% faster", "Drones fire twin shots", "Drones fire 25% faster" } },
            new Skill { Id = Id.SideCannon, Name = "SIDE CANNONS", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Fires angled shots to both sides", "Fire rate +20%", "+1 shot per side", "Fire rate +20%", "+1 shot per side" } },
            new Skill { Id = Id.Shockwave, StartsUnlocked = true, Name = "SHOCKWAVE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Blast hits nearby enemies every 4s", "Radius +20%", "Damage +2", "Blast every 3s", "Blast also clears enemy bullets" } },
            new Skill { Id = Id.Lightning, Name = "CHAIN LIGHTNING", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Zaps 2 enemies every 2.5s", "+1 target", "Damage +2", "+2 targets", "Zap every 1.6s" } },
            new Skill { Id = Id.Firepower, StartsUnlocked = true, Name = "FIREPOWER", MaxLevel = 4, Levels = new[]
                { "Main gun +1 bullet", "Main gun +1 bullet", "Main gun +1 bullet", "Main gun +1 bullet" } },
            new Skill { Id = Id.Attack, StartsUnlocked = true, Name = "ATTACK UP", MaxLevel = 3, Levels = new[]
                { "All damage +1", "All damage +1", "All damage +1" } },
            new Skill { Id = Id.RapidFire, StartsUnlocked = true, Name = "RAPID FIRE", MaxLevel = 5, Levels = new[]
                { "Main gun fire rate +12%", "Main gun fire rate +12%", "Main gun fire rate +12%", "Main gun fire rate +12%", "Main gun fire rate +12%" } },
            new Skill { Id = Id.Hull, StartsUnlocked = true, Name = "REINFORCED HULL", MaxLevel = 3, Levels = new[]
                { "Max HP +1 and repair 1", "Max HP +1 and repair 1", "Max HP +1 and repair 1" } },
            new Skill { Id = Id.Barrier, Name = "AUTO BARRIER", MaxLevel = 3, Levels = new[]
                { "Shield for 1.5s every 14s", "Shield every 11s", "Shield every 8s" } },
            new Skill { Id = Id.SolarLance, Name = "SOLAR LANCE", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Fires a 2s burning beam straight up every 5s", "Beam width +40%", "Beam lasts +1s", "Beam damage +1", "Beam every 3.5s" } },
            new Skill { Id = Id.StarSaws, Name = "STAR SAWS", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "A saw blade orbits your ship", "+1 saw blade", "Saw damage +2", "+1 saw blade", "Saws spin faster and wider" } },
            new Skill { Id = Id.NovaSlash, Name = "NOVA SLASH", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Slashes enemies in front of you every 2s", "Slash range +25%", "Slash damage +2", "Slash every 1.4s", "Slash hits all around you" } },
            new Skill { Id = Id.SeekerShards, Name = "SEEKER SHARDS", IsWeapon = true, MaxLevel = 5, Levels = new[]
                { "Launches 2 shards that hunt enemies every 2.5s", "+1 shard", "Shard damage +2", "Launch every 1.8s", "+2 shards" } },
            new Skill { Id = Id.LuckyStar, Name = "LUCKY STAR", MaxLevel = 3, Levels = new[]
                { "10% chance to crit for x2 damage", "Crit chance +10%, crit damage +50%", "Crit chance +10%, crit damage +50%" } },
            new Skill { Id = Id.VitalCore, Name = "VITAL CORE", MaxLevel = 3, Levels = new[]
                { "Max HP +20% and heal that much", "Max HP +20% and heal that much", "Max HP +20% and heal that much" } },
            new Skill { Id = Id.PhaseShrink, Name = "PHASE SHRINK", MaxLevel = 2, Levels = new[]
                { "Ship and hitbox 12% smaller", "Ship and hitbox 12% smaller" } },

            // Thẻ phụ theo vũ khí.
            new Skill { Id = Id.LanceOvercharge, Requires = Id.SolarLance, Name = "LANCE OVERCHARGE", MaxLevel = 2, Levels = new[]
                { "Beam lasts +0.5s and is 20% wider", "Beam lasts +0.5s and is 20% wider" } },
            new Skill { Id = Id.TwinOrbit, Requires = Id.StarSaws, Name = "TWIN ORBIT", MaxLevel = 2, Levels = new[]
                { "+1 saw blade", "+1 saw blade" } },
            new Skill { Id = Id.RazorEdge, Requires = Id.NovaSlash, Name = "RAZOR EDGE", MaxLevel = 2, Levels = new[]
                { "Slash range +15% and damage +1", "Slash range +15% and damage +1" } },
            new Skill { Id = Id.ShardStorm, Requires = Id.SeekerShards, Name = "SHARD STORM", MaxLevel = 2, Levels = new[]
                { "+1 shard per launch", "+1 shard per launch" } },

            // Tiến hoá: mỗi vũ khí 2 nhánh, chọn 1.
            new Skill { Id = Id.TwinLance, Requires = Id.SolarLance, IsEvolution = true, Name = "TWIN LANCE", MaxLevel = 1, Levels = new[]
                { "Fires two beams side by side" } },
            new Skill { Id = Id.EternalLance, Requires = Id.SolarLance, IsEvolution = true, Name = "ETERNAL LANCE", MaxLevel = 1, Levels = new[]
                { "Beam lasts twice as long" } },
            new Skill { Id = Id.BladeBarrier, Requires = Id.StarSaws, IsEvolution = true, Name = "BLADE BARRIER", MaxLevel = 1, Levels = new[]
                { "Saws destroy enemy bullets they touch" } },
            new Skill { Id = Id.SawTempest, Requires = Id.StarSaws, IsEvolution = true, Name = "SAW TEMPEST", MaxLevel = 1, Levels = new[]
                { "+2 saw blades" } },
            new Skill { Id = Id.CrescentNova, Requires = Id.NovaSlash, IsEvolution = true, Name = "CRESCENT NOVA", MaxLevel = 1, Levels = new[]
                { "Slash range +50%" } },
            new Skill { Id = Id.EchoSlash, Requires = Id.NovaSlash, IsEvolution = true, Name = "ECHO SLASH", MaxLevel = 1, Levels = new[]
                { "Every slash strikes twice" } },
            new Skill { Id = Id.SplinterShards, Requires = Id.SeekerShards, IsEvolution = true, Name = "SPLINTER SHARDS", MaxLevel = 1, Levels = new[]
                { "Shards pierce through 3 enemies" } },
            new Skill { Id = Id.ShardSwarm, Requires = Id.SeekerShards, IsEvolution = true, Name = "SHARD SWARM", MaxLevel = 1, Levels = new[]
                { "+3 shards per launch" } },
        };

        public static Skill Get(Id id) => All[(int)id];

        /// <summary>Nguyên tố hiển thị trên thẻ; thẻ phụ/tiến hoá theo vũ khí gốc. Chỉ số = None.</summary>
        public static Element ElementOf(Id id)
        {
            Skill skill = Get(id);
            if (skill.Requires != null) return ElementOf(skill.Requires.Value);
            switch (id)
            {
                case Id.Drone: case Id.SideCannon: return Element.Physical;
                case Id.Missile: case Id.SolarLance: return Element.Fire;
                case Id.StarSaws: case Id.SeekerShards: return Element.Frost;
                case Id.Shockwave: case Id.Lightning: case Id.NovaSlash: return Element.Energy;
                default: return Element.None;
            }
        }

        /// <summary>2 nhánh tiến hoá của <paramref name="weapon"/> khi nó đã max và chưa tiến hoá; rỗng nếu không có.</summary>
        public static List<Id> Evolutions(Id weapon, IReadOnlyDictionary<Id, int> owned)
        {
            var list = new List<Id>();
            foreach (Skill skill in All)
            {
                if (!skill.IsEvolution || skill.Requires != weapon) continue;
                if (owned.TryGetValue(skill.Id, out int level) && level > 0) return new List<Id>(); // đã tiến hoá
                list.Add(skill.Id);
            }
            return list;
        }

        /// <summary>
        /// Rút tối đa <see cref="ChoiceCount"/> thẻ khác nhau. Bỏ thẻ đã max cấp, thẻ
        /// <paramref name="isBlocked"/> loại, và vũ khí mới khi đã đủ slot.
        /// Trả về danh sách rỗng khi không còn gì để nâng.
        /// </summary>
        /// <param name="runCap">Cấp tối đa trong trận theo Skill Lab (0 = khoá); null = <see cref="Skill.MaxLevel"/>.</param>
        public static List<Id> Roll(IReadOnlyDictionary<Id, int> owned, Random rng, Func<Id, bool> isBlocked = null, Func<Id, int> runCap = null)
        {
            int weapons = 0, passives = 0;
            foreach (KeyValuePair<Id, int> pair in owned)
                if (pair.Value > 0 && Get(pair.Key).IsCore)
                {
                    if (Get(pair.Key).IsWeapon) weapons++;
                    else passives++;
                }

            var pool = new List<Id>();
            foreach (Skill skill in All)
            {
                if (skill.IsEvolution) continue;
                owned.TryGetValue(skill.Id, out int level);
                if (level >= (skill.IsCore && runCap != null ? runCap(skill.Id) : skill.MaxLevel)) continue;
                if (skill.IsCore)
                {
                    if (level == 0 && (skill.IsWeapon ? weapons >= MaxWeapons : passives >= MaxPassives)) continue;
                }
                else if (!owned.TryGetValue(skill.Requires.Value, out int baseLevel) || baseLevel <= 0) continue;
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

        /// <summary>
        /// Rút <paramref name="count"/> nâng cấp nối tiếp như thể nhận từng cái một (cấp và ô tính dồn);
        /// dừng sớm khi không còn gì để nâng. Dùng cho Battle Supplies.
        /// </summary>
        public static List<Id> RollSequence(IReadOnlyDictionary<Id, int> owned, int count, Random rng,
                                            Func<Id, bool> isBlocked = null, Func<Id, int> runCap = null)
        {
            var sim = new Dictionary<Id, int>();
            foreach (KeyValuePair<Id, int> pair in owned) sim[pair.Key] = pair.Value;
            var picks = new List<Id>(count);
            for (int i = 0; i < count; i++)
            {
                List<Id> roll = Roll(sim, rng, isBlocked, runCap);
                if (roll.Count == 0) break;
                picks.Add(roll[0]);
                sim.TryGetValue(roll[0], out int level);
                sim[roll[0]] = level + 1;
            }
            return picks;
        }

        public static int DefaultLabLevel(Id id) => Get(id).StartsUnlocked ? 1 : 0;

        /// <summary>Giá Coin để lên bậc Lab kế tiếp từ <paramref name="labLevel"/> (0 = mở khoá).</summary>
        public static int LabCost(int labLevel) => labLevel == 0 ? 800 : labLevel == 1 ? 1500 : labLevel == 2 ? 3000 : 0;

        /// <summary>
        /// Cấp tối đa trong trận ở bậc Lab cho trước: bậc max mở đủ mọi cấp, mỗi bậc thiếu
        /// bớt 1 cấp (tối thiểu 1). Bậc 0 = khoá.
        /// </summary>
        public static int RunCap(Id id, int labLevel)
        {
            int max = Get(id).MaxLevel;
            if (!Get(id).IsCore) return max; // thẻ phụ/tiến hoá không qua Skill Lab
            if (labLevel <= 0) return 0;
            return Math.Max(1, max - (MaxLabLevel - Math.Min(labLevel, MaxLabLevel)));
        }

        /// <summary>EXP cần để lên cấp kế tiếp: base theo số quái của màn, tăng 20% mỗi cấp.</summary>
        public static int ExpToNext(int runLevel, int enemiesInLevel)
        {
            // Màn 15 wave ~170 quái: lần chọn đầu sau ~22 kill, cả màn ≈ 5-6 lần chọn
            // (trước đây ~7 kill là hiện bảng chọn, quá sớm).
            int baseExp = Math.Max(6, enemiesInLevel / 12);
            return (int)Math.Ceiling(baseExp * (1.6f + 0.25f * (runLevel - 1)));
        }
    }
}
