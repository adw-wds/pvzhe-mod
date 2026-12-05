using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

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
                    
                    if (camp == "Plant" && ModSettings.PlantInvincible) return 0f;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return 0f;
                }
            }
            catch { }
            return num;
        }

        
        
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
