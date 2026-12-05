using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    public static partial class GameCheats
    {
        

        static void ApplyCombatMods(Node root)
        {
            try
            {
                
                if (!ModSettings.ZombieNoMove && _zombieLockPos.Count > 0)
                    _zombieLockPos.Clear();
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;
                _seenZombiesThisPass.Clear();
                CombatWalk(tree.Root);
                
                if (_zombieLockPos.Count > _seenZombiesThisPass.Count)
                {
                    foreach (var id in new System.Collections.Generic.List<ulong>(_zombieLockPos.Keys))
                        if (!_seenZombiesThisPass.Contains(id)) _zombieLockPos.Remove(id);
                }
            }
            catch { }
        }

        static readonly System.Collections.Generic.HashSet<ulong> _seenZombiesThisPass = new();

        static void CombatWalk(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                if (child is Node2D n2 && GodotObject.IsInstanceValid(n2))
                {
                    var camp = ESP.GetCamp(n2);
                    if (camp == "Zombie" || camp == "Plant")
                    {
                        bool zombie = camp == "Zombie";
                        float aspeed = zombie ? ModSettings.ZombieAttackSpeed : ModSettings.PlantAttackSpeed;
                        float hp = zombie ? ModSettings.ZombieHP : ModSettings.PlantHP;
                        bool inv = zombie ? ModSettings.ZombieInvincible : ModSettings.PlantInvincible;
                        
                        if (!zombie)
                        {
                            ApplyAttackSpeed(n2, aspeed);
                            if (ModSettings.ChomperFastSwallow) ApplyChomperFastSwallow(n2);   
                        }
                        
                        
                        if (hp != 1.0f || inv) ApplyHP(n2, hp, inv);
                        
                        if (zombie && ModSettings.ZombieNoMove)
                        {
                            _seenZombiesThisPass.Add(n2.GetInstanceId());
                            ApplyZombieNoMovePos(n2);
                        }
                        
                    }
                }
                CombatWalk(child);
            }
        }

        
        
        static System.Collections.Generic.Dictionary<ulong, Vector2> _zombieLockPos = new();
        static void ApplyZombieNoMovePos(Node2D z)
        {
            try
            {
                ulong id = z.GetInstanceId();
                if (!_zombieLockPos.TryGetValue(id, out Vector2 lockPos))
                {
                    _zombieLockPos[id] = z.GlobalPosition;
                    return;
                }
                if (z.GlobalPosition != lockPos)
                    z.GlobalPosition = lockPos;
                PauseSpriteAnim(z);   
            }
            catch { }
        }

    }
}
