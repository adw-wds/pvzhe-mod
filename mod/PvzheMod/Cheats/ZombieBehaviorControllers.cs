using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;

namespace PvzheMod;













public sealed class ZombieBehaviorDef
{
    public string Move = "walk";          
    public string Attack = "bite";        
    public string RangedBullet = "Pea";   
    public string Special = "none";       
    public double SpecialValue = 0;       
}


public static class ZombieBehaviorControllers
{
    public static void AttachZombie(Node2D node, CustomZombieDef def)
    {
        try
        {
            if (node == null || !GodotObject.IsInstanceValid(node) || def == null) return;
            var bh = def.Behavior;
            if (bh == null) return;
            
            if (!string.IsNullOrEmpty(bh.Move) && bh.Move != "walk")
            {
                if (node.GetNodeOrNull("ZombieMoveController") == null)
                {
                    var c = new ZombieMoveController { Mode = bh.Move };
                    node.AddChild(c); c.Name = "ZombieMoveController";
                }
            }
            
            if (!string.IsNullOrEmpty(bh.Attack) && bh.Attack != "bite")
            {
                if (node.GetNodeOrNull("ZombieAttackController") == null)
                {
                    var c = new ZombieAttackController
                    {
                        Mode = bh.Attack,
                        Bullet = string.IsNullOrEmpty(bh.RangedBullet) ? "Pea" : bh.RangedBullet,
                        Damage = bh.SpecialValue > 0 ? bh.SpecialValue : 100,
                    };
                    node.AddChild(c); c.Name = "ZombieAttackController";
                }
            }
            
            if (!string.IsNullOrEmpty(bh.Special) && bh.Special != "none")
            {
                if (node.GetNodeOrNull("ZombieSpecialController") == null)
                {
                    var c = new ZombieSpecialController { Mode = bh.Special, Value = bh.SpecialValue };
                    node.AddChild(c); c.Name = "ZombieSpecialController";
                }
            }
        }
        catch (Exception ex) { Bootstrap.Log("僵尸行为挂载异常: " + ex.Message); }
    }
}


public sealed class ZombieMoveController : Node
{
    public string Mode = "walk";
    double _tick;
    bool _init;
    float _baseY;
    double _time;
    static bool _logged;

    public override void _Process(double delta)
    {
        try
        {
            var zombie = GetParent() as Node2D;
            if (zombie == null || !GodotObject.IsInstanceValid(zombie)) return;
            if (Mode == "flight") Flight(zombie, delta);
            else if (Mode == "burrow") Burrow(zombie);
            else if (Mode == "dash") Dash(zombie, delta);
        }
        catch (Exception ex) { Bootstrap.Log("僵尸移动异常: " + ex.Message); }
    }

    
    void Flight(Node2D z, double delta)
    {
        if (!_init) { _baseY = z.Position.Y; _init = true; }
        _time += delta;
        double bob = Math.Sin(_time * 2.0) * 6.0;
        z.Position = new Vector2(z.Position.X, (float)(_baseY - 46.0 + bob));
        if (!_logged) { _logged = true; Bootstrap.Log("僵尸飞行: 悬浮 y=-46px（不落地）"); }
    }

    
    void Burrow(Node2D z)
    {
        if (!_init) { _baseY = z.Position.Y; _init = true; }
        z.Position = new Vector2(z.Position.X, _baseY + 16f);
        z.Modulate = new Color(z.Modulate.R, z.Modulate.G, z.Modulate.B, 0.4f);
        if (!_logged) { _logged = true; Bootstrap.Log("僵尸遁地: y 下移 + 半透明"); }
    }

    
    void Dash(Node2D z, double delta)
    {
        if (!_init) { _init = true; _tick = 0.5; Bootstrap.Log("僵尸冲刺: moveSpeed×2.5"); }
        _tick -= delta;
        if (_tick > 0) return;
        _tick = 0.5;
        CharReflect.SetMoveSpeedScale(z, 2.5);
    }
}


public sealed class ZombieAttackController : Node
{
    public string Mode = "bite";
    public string Bullet = "Pea";
    public double Damage = 100;
    double _tick;
    bool _triggered;
    static bool _projLogged;
    static bool _projFailLogged;

    public override void _Process(double delta)
    {
        try
        {
            var zombie = GetParent() as Node2D;
            if (zombie == null || !GodotObject.IsInstanceValid(zombie)) return;
            if (Mode == "selfdestruct")
            {
                if (_triggered) return;
                var plant = CharReflect.FindNearest(zombie, "Plant", 70.0);
                if (plant != null) { _triggered = true; SelfDestruct(zombie); }
            }
            else if (Mode == "ranged")
            {
                _tick -= delta;
                if (_tick > 0) return;
                _tick = 2.0;
                var plant = CharReflect.FindNearest(zombie, "Plant", 700.0);
                if (plant != null) TryFireProjectile(zombie, Bullet);
            }
        }
        catch (Exception ex) { Bootstrap.Log("僵尸攻击异常: " + ex.Message); }
    }

    
    void SelfDestruct(Node2D zombie)
    {
        try
        {
            var ce = zombie.GetType().GetMethod("CreateEffect", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (ce != null) { try { ce.Invoke(zombie, null); } catch { } }
            var list = new List<Node2D>();
            CharReflect.WalkCollect(zombie, 90.0, "Plant", list);
            int hurt = 0;
            foreach (var p in list)
                if (p != null && GodotObject.IsInstanceValid(p) && (Node2D)p != zombie)
                    if (TryExplodeHurt(p, Damage)) hurt++;
            Bootstrap.Log("僵尸自爆: 范围伤害 " + Damage + " 命中植物 " + hurt + "/" + list.Count + " CreateEffect=" + (ce != null));
            try { zombie.QueueFree(); } catch { }
        }
        catch (Exception ex) { Bootstrap.Log("僵尸自爆异常: " + ex.Message); }
    }

    
    static bool TryExplodeHurt(Node2D p, double dmg)
    {
        try
        {
            var em = FindMethodFirstParam(p.GetType(), "ExplodeHurt", typeof(double));
            if (em != null)
            {
                var ps = em.GetParameters();
                var args = new object[ps.Length];
                args[0] = dmg;
                for (int i = 1; i < ps.Length; i++) args[i] = Type.Missing;
                em.Invoke(p, args);
                return true;
            }
            var hm = FindMethodFirstParam(p.GetType(), "Hurt", typeof(double));
            if (hm != null)
            {
                var ps = hm.GetParameters();
                var args = new object[ps.Length];
                args[0] = dmg;
                for (int i = 1; i < ps.Length; i++) args[i] = Type.Missing;
                hm.Invoke(p, args);
                return true;
            }
        }
        catch { }
        return false;
    }

    static MethodInfo FindMethodFirstParam(Type t, string name, Type first)
    {
        foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (m.Name != name) continue;
            var ps = m.GetParameters();
            if (ps.Length >= 1 && ps[0].ParameterType == first) return m;
        }
        return null;
    }

    
    
    static bool TryFireProjectile(Node2D zombie, string bullet)
    {
        try
        {
            if (string.IsNullOrEmpty(bullet)) bullet = "Pea";
            var pdataType = CharReflect.FindType("TowerDefenseProjectileCreateData");
            if (pdataType == null) { LogProjFail("无 TowerDefenseProjectileCreateData 类型"); return false; }
            var ctor = pdataType.GetConstructor(new Type[] { typeof(StringName) });
            if (ctor == null) { LogProjFail("无 TowerDefenseProjectileCreateData(StringName) 构造"); return false; }
            object pdata;
            try { pdata = ctor.Invoke(new object[] { new StringName(bullet) }); }
            catch { LogProjFail("创建子弹数据失败 " + bullet); return false; }
            var evType = CharReflect.FindType("TowerDefenseCharacterEventProjectileCreate");
            if (evType == null) { LogProjFail("无 TowerDefenseCharacterEventProjectileCreate"); return false; }
            MethodInfo run = null;
            foreach (var m in evType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (m.Name != "Run") continue;
                var ps = m.GetParameters();
                if (ps.Length >= 2 && ps[0].ParameterType.Name == "TowerDefenseCharacter") { run = m; break; }
            }
            if (run == null) { LogProjFail("无 Run 静态方法"); return false; }
            object camp = ResolveCampZombie();
            var rp = run.GetParameters();
            var args = new object[rp.Length];
            args[0] = zombie;      
            args[1] = pdata;       
            args[2] = 1;           
            for (int i = 3; i < rp.Length; i++) args[i] = Type.Missing;
            if (camp != null && rp.Length >= 8) args[7] = camp;   
            run.Invoke(null, args);
            if (!_projLogged)
            {
                _projLogged = true;
                Bootstrap.Log("僵尸远程攻击: 发射子弹 " + bullet + " camp=" + (camp != null ? "ZOMBIE" : "默认(ALL,有误伤风险)") + " Run=" + run);
            }
            return true;
        }
        catch (Exception ex) { LogProjFail(ex.Message); return false; }
    }

    static void LogProjFail(string why)
    {
        if (_projFailLogged) return;
        _projFailLogged = true;
        Bootstrap.Log("僵尸远程攻击: 子弹创建未命中 → " + why);
    }

    static object _campZombie;
    static object ResolveCampZombie()
    {
        if (_campZombie != null) return _campZombie;
        try
        {
            var et = CharReflect.FindType("TowerDefenseEnum");
            if (et == null) return null;
            var nested = et.GetNestedType("CHARACTER_CAMP");
            if (nested == null) return null;
            _campZombie = Enum.Parse(nested, "ZOMBIE");
        }
        catch { _campZombie = null; }
        return _campZombie;
    }
}


public sealed class ZombieSpecialController : Node
{
    public string Mode = "none";
    public double Value = 0;
    double _tick;
    double _splitTick;
    double _auraTick;
    bool _splitDone;
    string _summonId;
    static bool _summonLogged, _splitLogged, _buffLogged, _freezeLogged, _healLogged;
    static readonly Dictionary<ulong, double> _atkBase = new();
    static readonly HashSet<ulong> _hpBuffed = new();

    public override void _Process(double delta)
    {
        try
        {
            var zombie = GetParent() as Node2D;
            if (zombie == null || !GodotObject.IsInstanceValid(zombie)) return;
            if (Mode == "summon" || Mode == "buff") Tick(delta);
            else if (Mode == "split") CheckSplit(zombie, delta);
            else if (Mode == "freezeaura") DoFreezeAura(zombie, delta);
            else if (Mode == "heal") DoHeal(zombie, delta);
        }
        catch (Exception ex) { Bootstrap.Log("僵尸特殊异常: " + ex.Message); }
    }

    
    
    void DoFreezeAura(Node2D zombie, double delta)
    {
        _auraTick -= delta;
        if (_auraTick > 0) return;
        _auraTick = 0.3;
        var list = new List<Node2D>();
        CharReflect.WalkCollect(zombie, 260.0, "Plant", list);
        int slowed = 0;
        foreach (var p in list)
        {
            if (p == null || !GodotObject.IsInstanceValid(p)) continue;
            if (CharReflect.GetNumField(p, "moveSpeed").HasValue || CharReflect.GetNumField(p, "speed").HasValue)
                CharReflect.SetMoveSpeedScale(p, 0.5);
            CharReflect.SetFireIntervalScale(p, 1.4);
            slowed++;
        }
        if (!_freezeLogged && slowed > 0)
        {
            _freezeLogged = true;
            Bootstrap.Log("冰霜光环: 半径260 内植物 " + slowed + " 减速（moveSpeed×0.5 / fireInterval×1.4）");
        }
    }

    
    void DoHeal(Node2D zombie, double delta)
    {
        _auraTick -= delta;
        if (_auraTick > 0) return;
        _auraTick = 0.3;
        double heal = Value > 0 ? Value : 20.0;
        var list = new List<Node2D>();
        CharReflect.WalkCollect(zombie, 260.0, "Zombie", list);
        int healed = 0;
        foreach (var z in list)
        {
            if (z == null || !GodotObject.IsInstanceValid(z)) continue;
            var hp = CharReflect.GetNumField(z, "hp");
            if (!hp.HasValue) continue;
            var maxHp = CharReflect.GetNumField(z, "maxHp");
            double cap = maxHp.HasValue && maxHp.Value > 0 ? maxHp.Value : hp.Value + heal;
            CharReflect.SetNumField(z, "hp", Math.Min(hp.Value + heal, cap));
            healed++;
        }
        if (!_healLogged && healed > 0)
        {
            _healLogged = true;
            Bootstrap.Log("治疗光环: 半径260 内僵尸 " + healed + " 回血 +" + heal);
        }
    }

    
    void Tick(double delta)
    {
        double interval = Value > 0 ? Value : 8.0;
        _tick -= delta;
        if (_tick > 0) return;
        _tick = interval;
        var zombie = GetParent() as Node2D;
        if (zombie == null || !GodotObject.IsInstanceValid(zombie)) return;
        if (Mode == "summon") TrySummon(zombie);
        else if (Mode == "buff") DoBuff(zombie);
    }

    
    void TrySummon(Node2D zombie)
    {
        try
        {
            if (string.IsNullOrEmpty(_summonId))
            {
                _summonId = FindZombieId("Imp") ?? "";
                if (string.IsNullOrEmpty(_summonId)) _summonId = FindZombieId("ZombieNormal") ?? "";
                if (string.IsNullOrEmpty(_summonId)) _summonId = FindZombieId("Zombie") ?? "";
            }
            if (string.IsNullOrEmpty(_summonId))
            {
                if (!_summonLogged) { _summonLogged = true; Bootstrap.Log("僵尸召唤: 未找到小鬼 id（GetPacketIds 无 Imp/Zombie 匹配）"); }
                return;
            }
            var grid = ReadGridPos(zombie);
            bool ok = GameCheats.SpawnCharacter(_summonId, grid);
            if (!_summonLogged) { _summonLogged = true; Bootstrap.Log("僵尸召唤: " + _summonId + " grid=" + grid + " ok=" + ok); }
        }
        catch (Exception ex) { Bootstrap.Log("僵尸召唤异常: " + ex.Message); }
    }

    
    void DoBuff(Node2D zombie)
    {
        try
        {
            var list = new List<Node2D>();
            CharReflect.WalkCollect(zombie, 260.0, "Zombie", list);
            foreach (var z in list)
            {
                if (z == null || !GodotObject.IsInstanceValid(z)) continue;
                ulong id = z.GetInstanceId();
                var atk = CharReflect.GetNumField(z, "attackInterval");
                if (atk.HasValue && atk.Value > 0)
                {
                    double b;
                    if (!_atkBase.TryGetValue(id, out b)) { b = atk.Value; _atkBase[id] = b; }
                    CharReflect.SetNumField(z, "attackInterval", b * 0.7);
                }
                if (!_hpBuffed.Contains(id))
                {
                    _hpBuffed.Add(id);
                    var hp = CharReflect.GetNumField(z, "hp");
                    if (hp.HasValue)
                    {
                        CharReflect.SetNumField(z, "hp", hp.Value + 100);
                        CharReflect.SetNumField(z, "maxHp", hp.Value + 100);
                    }
                }
            }
            if (!_buffLogged) { _buffLogged = true; Bootstrap.Log("僵尸buff: 半径260 内僵尸 " + list.Count + " 攻速×0.7 + 血量+100"); }
        }
        catch (Exception ex) { Bootstrap.Log("僵尸buff异常: " + ex.Message); }
    }

    
    void CheckSplit(Node2D zombie, double delta)
    {
        if (_splitDone) return;
        _splitTick -= delta;
        if (_splitTick > 0) return;
        _splitTick = 0.1;
        object die = ReadField(zombie, "die");
        if (die is bool b && b)
        {
            _splitDone = true;
            string id = FindZombieId("ZombieNormal") ?? "";
            if (string.IsNullOrEmpty(id)) id = FindZombieId("Imp") ?? "";
            if (string.IsNullOrEmpty(id))
            {
                if (!_splitLogged) { _splitLogged = true; Bootstrap.Log("僵尸分裂: 未找到小僵尸 id"); }
                return;
            }
            var grid = ReadGridPos(zombie);
            int n = 0;
            for (int i = 0; i < 2; i++)
                try { if (GameCheats.SpawnCharacter(id, grid)) n++; } catch { }
            if (!_splitLogged) { _splitLogged = true; Bootstrap.Log("僵尸分裂: " + id + " x" + n + " grid=" + grid); }
        }
    }

    
    static string FindZombieId(string kw)
    {
        try
        {
            var ids = GameCheats.GetPacketIds(false);
            if (ids == null) return null;
            foreach (var id in ids)
                if (!string.IsNullOrEmpty(id) && id.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return id;
        }
        catch { }
        return null;
    }

    
    static Vector2I ReadGridPos(Node2D zombie)
    {
        try
        {
            var f = zombie.GetType().GetField("gridPos", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null && f.GetValue(zombie) is Vector2I v) return v;
        }
        catch { }
        var g = zombie.GlobalPosition;
        return new Vector2I(1 + (int)(g.X / 80.0), 1 + (int)(g.Y / 100.0));
    }

    
    static object ReadField(object obj, string name)
    {
        try
        {
            var t = obj.GetType();
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            while (t != null)
            {
                var f = t.GetField(name, flags | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(obj);
                t = t.BaseType;
            }
        }
        catch { }
        return null;
    }
}
