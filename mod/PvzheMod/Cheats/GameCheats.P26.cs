using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        // ===== IL 补丁回调：由 patcher 注入到游戏方法里调用（不依赖每帧反射遍历） =====

        static bool _ilAttackLogged;
        static bool _ilScaleLogged;
        static bool _ilBlockLogged;
        static int _ilAttackLogTimer;
        static int _ilScaleLogTimer;
        static int _ilBlockLogTimer;
        static int _attackTick;
        static int _charmTick;
        static int _charmLogTimer;
        static int _fogTimer;
        static int _saveTimer;
        static bool _probeDone;

        static void Probe()
        {
            if (_probeDone) return;
            _probeDone = true;
            try { System.IO.File.WriteAllText(@"mod\il_probe.txt", "IL callbacks executed\r\n"); } catch { }
        }

        /// <summary>攻速：被注入到 AttackComponent.Refresh，把 attackInterval 按阵营倍率缩放。
        /// 全关（攻速=1）快速返回——攻击热路径避免反射/日志。</summary>
        public static double ScaleAttackInterval(object comp, double interval)
        {
            if (ModSettings.PlantAttackSpeed == 1.0f && ModSettings.ZombieAttackSpeed == 1.0f)
                return interval;
            try
            {
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantAttackSpeed > 0.01f && ModSettings.PlantAttackSpeed != 1.0f)
                        return interval / ModSettings.PlantAttackSpeed;
                    if (camp == "Zombie" && ModSettings.ZombieAttackSpeed > 0.01f && ModSettings.ZombieAttackSpeed != 1.0f)
                        return interval / ModSettings.ZombieAttackSpeed;
                }
            }
            catch { }
            return interval;
        }

        /// <summary>伤害缩放：被注入到 HurtComponent 的 float 伤害方法，按阵营做无敌/血量倍率。
        /// 全关快速返回——僵尸受击热路径。</summary>
        public static float ScaleDamageFloat(object hurtComp, float num)
        {
            if (ModSettings.PlantHP == 1.0f && ModSettings.ZombieHP == 1.0f &&
                !ModSettings.PlantInvincible && !ModSettings.ZombieInvincible)
                return num;
            try
            {
                var owner = FindFieldVal(hurtComp, "_damageOwner");
                if (owner is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    // 血量倍率由 hitpointScale 实现（hitpoints 真正翻倍），伤害保持原值——不再除以倍率（否则伤害显示只剩 1~2 点）
                    if (camp == "Plant" && ModSettings.PlantInvincible) return 0f;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return 0f;
                }
            }
            catch { }
            return num;
        }

        /// <summary>无敌屏蔽：被注入到 HurtComponent 的攻击配置类伤害方法（如僵尸咬），无敌时返回 true 直接 0 伤害。
        /// 无敌全关快速返回 false——攻击热路径。</summary>
        public static bool IsDamageBlocked(object hurtComp)
        {
            if (!ModSettings.PlantInvincible && !ModSettings.ZombieInvincible)
                return false;
            try
            {
                var owner = FindFieldVal(hurtComp, "_damageOwner");
                if (owner is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Plant" && ModSettings.PlantInvincible) return true;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return true;
                }
            }
            catch { }
            return false;
        }

    }
}
