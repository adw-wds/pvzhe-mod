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
            Probe();
            try
            {
                var parent = FindFieldVal(comp, "parent");
                if (parent is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (!_ilAttackLogged)
                    {
                        _ilAttackLogged = true;
                        Bootstrap.Log("IL攻速触发: parent=" + parent.GetType().Name + " camp=" + (camp ?? "null") + " 植物倍率=" + ModSettings.PlantAttackSpeed + " 僵尸倍率=" + ModSettings.ZombieAttackSpeed);
                    }
                    if (camp == "Plant" && ModSettings.PlantAttackSpeed > 0.01f && ModSettings.PlantAttackSpeed != 1.0f)
                        return interval / ModSettings.PlantAttackSpeed;
                    if (camp == "Zombie" && ModSettings.ZombieAttackSpeed > 0.01f && ModSettings.ZombieAttackSpeed != 1.0f)
                        return interval / ModSettings.ZombieAttackSpeed;
                }
                else if (!_ilAttackLogged)
                {
                    _ilAttackLogged = true;
                    Bootstrap.Log("IL攻速: 找不到 parent " + (comp != null ? comp.GetType().Name : "null"));
                }
            }
            catch (System.Exception ex) { if (!_ilAttackLogged) { _ilAttackLogged = true; Bootstrap.Log("IL攻速异常: " + ex.Message); } }
            return interval;
        }

        
        public static float ScaleDamageFloat(object hurtComp, float num)
        {
            Probe();
            try
            {
                var owner = FindFieldVal(hurtComp, "_damageOwner");
                if (owner is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (!_ilScaleLogged)
                    {
                        _ilScaleLogged = true;
                        Bootstrap.Log("IL伤害缩放触发: owner=" + owner.GetType().Name + " camp=" + (camp ?? "null") + " 植物无敌=" + ModSettings.PlantInvincible + " 植物血量=" + ModSettings.PlantHP);
                    }
                    if (camp == "Plant")
                    {
                        if (ModSettings.PlantInvincible) return 0f;
                        
                    }
                    if (camp == "Zombie")
                    {
                        if (ModSettings.ZombieInvincible) return 0f;
                    }
                }
                else if (!_ilScaleLogged)
                {
                    _ilScaleLogged = true;
                    Bootstrap.Log("IL伤害缩放: 找不到 owner " + (hurtComp != null ? hurtComp.GetType().Name : "null"));
                }
            }
            catch (System.Exception ex) { if (!_ilScaleLogged) { _ilScaleLogged = true; Bootstrap.Log("IL伤害缩放异常: " + ex.Message); } }
            return num;
        }

        
        public static bool IsDamageBlocked(object hurtComp)
        {
            Probe();
            try
            {
                var owner = FindFieldVal(hurtComp, "_damageOwner");
                if (owner is Node2D n2)
                {
                    var camp = ESP.GetCamp(n2);
                    if (!_ilBlockLogged)
                    {
                        _ilBlockLogged = true;
                        Bootstrap.Log("IL无敌屏蔽触发: owner=" + owner.GetType().Name + " camp=" + (camp ?? "null"));
                    }
                    if (camp == "Plant" && ModSettings.PlantInvincible) return true;
                    if (camp == "Zombie" && ModSettings.ZombieInvincible) return true;
                }
            }
            catch { }
            return false;
        }

    }
}
