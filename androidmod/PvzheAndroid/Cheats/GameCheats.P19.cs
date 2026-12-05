using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        
        
        public static bool ShouldPlantNoAttack() { return ModSettings.PlantNoAttack; }
        
        
        
        public static bool ShouldZombieNoAttack(GodotObject comp)
        {
            bool on = ModSettings.ZombieNoAttack;
            try
            {
                if (comp == null) { if (++_zNoAtkTimer <= 30) Bootstrap.Log("僵尸攻击: comp=null 开关=" + on); return false; }
                var p = FindFieldVal(comp, "parent");
                if (p == null)
                {
                    if (++_zNoAtkTimer <= 30) Bootstrap.Log("僵尸攻击: 找不到parent comp=" + comp.GetType().Name + " 开关=" + on);
                    return false;
                }
                bool zombie = ESP.GetCamp((Node2D)p) == "Zombie";
                
                
                if (on && (++_zNoAtkTimer <= 30 || _zNoAtkTimer % 600 == 0))
                    Bootstrap.Log("僵尸攻击: 开关=" + on + " comp=" + comp.GetType().Name + " 父=" + p.GetType().Name + " zombie=" + zombie);
                return on && zombie;
            }
            catch (Exception ex) { if (++_zNoAtkTimer <= 30) Bootstrap.Log("僵尸攻击异常: " + ex.Message + " 开关=" + on); return false; }
        }
        static int _zNoAtkTimer;
        
        
        public static bool ShouldZombieNoMove(GodotObject comp)
        {
            bool on = ModSettings.ZombieNoMove || ModSettings.ZombiesFollowMouse;
            try
            {
                if (comp == null) { if (++_zNoMoveTimer <= 30) Bootstrap.Log("僵尸移动: comp=null 开关=" + on); return false; }
                var p = FindFieldVal(comp, "parent");
                if (p == null) p = comp; 
                if (p == null) { if (++_zNoMoveTimer <= 30) Bootstrap.Log("僵尸移动: 无可判断节点 开关=" + on); return false; }
                
                
                if (NetPvp.Active && NetPvp.IsTargetZombie(p)) return true;
                bool zombie = ESP.GetCamp((Node2D)p) == "Zombie";
                
                if (on && (++_zNoMoveTimer <= 30 || _zNoMoveTimer % 600 == 0))
                    Bootstrap.Log("僵尸移动: 开关=" + on + " comp=" + comp.GetType().Name + " parent=" + (p != null ? p.GetType().Name : "null") + " zombie=" + zombie);
                return on && zombie;
            }
            catch (Exception ex)
            {
                if (++_zNoMoveTimer <= 30) Bootstrap.Log("僵尸移动异常: " + ex.GetType().Name + ": " + ex.Message + " 开关=" + on);
                return false;
            }
        }
        static int _zNoMoveTimer;

    }
}
