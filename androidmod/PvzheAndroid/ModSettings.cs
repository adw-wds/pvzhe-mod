namespace PvzheMod
{
    
    public static class ModSettings
    {
        public static bool Enabled = true;    
        public static float Speed = 0.4f;     
        public static int Style = 0;          
        public static bool FunEnabled = true;  
        public static bool BGEnabled = true;   
        public static float GameSpeed = 1.0f;  
        public static string CustomMessages = "";  
        public static bool InfiniteSun = false; 
        public static bool InfiniteCoin = false; 
        public static bool ESPEnabled = false;   
        public static bool ESPZombie = true;     
        public static bool ESPPlant = false;     
        public static float ZombieScale = 1.0f;  
        public static float PlantScale = 1.0f;   
        public static bool VaseESP = true;       
        public static float DanmakuSpeed = 1.0f; 
        public static bool NoCooldown = false;    
        public static bool AlmanacAll = false;     
        public static bool PlantOverlap = true;    
        public static bool IgnoreTerrain = true;   
        public static bool IgnorePurple = false;   
        public static float PlantAttackSpeed = 1.0f;   
        public static float ZombieAttackSpeed = 1.0f;  
        public static float PlantHP = 1.0f;            
        public static float ZombieHP = 1.0f;           
        public static bool PlantInvincible = false;    
        public static bool ZombieInvincible = false;   
        public static bool CharmPlant = false;         
        public static bool CharmZombie = false;        
        public static bool BulletTrack = false;         
        public static bool BulletFollowMouse = false;    
        public static bool BulletRandom = false;         
        public static string BulletType = "";           
        public static bool PlantAutoFire = false;        
        public static bool FogESP = false;              
        
        
        public static bool PerfDiag = true;
        public static bool PlantColumn = false;         
        public static bool NoSleep = false;             
        public static bool ChomperFastSwallow = false;   
        public static bool InstantGrow = false;          
        public static bool ClearCrater = false;         
        public static bool ConveyorFast = false;          
        public static bool RainFast = false;               
        public static bool VaseRandom = false;             
        public static bool SeedBankRandom = false;         
        public static bool ZombieColor = false;         
        public static bool ZombieDance = false;         
        public static bool PlantNoAttack = false;        
        public static bool ZombieNoAttack = false;       
        public static bool ZombieNoMove = false;         
        public static bool GloveMode = false;            
        public static bool NoFlicker = true;             
        public static bool BossNoBow = false;            
        public static bool CanChooseAll = false;         
        public static bool UnlockPackets = false;          
        public static bool NoCostRise = false;           
        public static bool NoThrowImp = false;           
        public static bool NoZombieSpawn = false;        
        public static bool CustomLevelActive = false;    
        public static bool PerfMode = false;             
        public static bool PlantTriple = false;          
        public static int TextColorMode = 0;             
        public static bool ZeroCost = false;             
        public static bool CannonNoCooldown = false;     
        public static bool IgnoreHouse = false;          
        public static bool IgnoreWarningLine = false;    
        public static bool PlantSquash = false;          
        public static bool JellyMode = false;            
        public static bool ForceRain = false;            
        public static bool ForceFog = false;             
        public static bool IgnoreRedLine = false;        
        public static bool SeedBankRandomZombie = false; 
        public static bool ShovelCherry = false;         
        public static bool BloverClearAll = false;       
        public static int CannonMultiShot = 1;           
        public static bool PlantFullRange = false;       
        public static bool CrystalInfinite = false;       
        public static bool WavePaused = false;            
        public static int SpawnMultiplier = 1;             
        public static bool BungiFastGrab = false;           
        public static bool BungiIgnoreUmbrella = false;     
        public static bool JackboxFastBomb = false;         
        public static bool ZombiesFollowMouse = false;      
        public static bool BungiSpawnJackbox = false;       
        public static bool GlobalOverridesEnabled = false;  
        public static bool ConsoleEnabled = true;           
        
        public static bool TrickEnabled = false;       
        public static bool TrickBox = false;           
        public static bool TrickRain = false;          
        public static bool TrickConveyor = false;      
        public static bool TrickFixedOnly = false;     
        public static string TrickPool = "";          
        public static bool SeedBankEveryFrame = true;  

        
        
        private static readonly string SavePath = "user://modsettings.txt";
        public static readonly string SaveDir = "user://";   

        
        public static void Save()
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("PlantAttackSpeed=" + PlantAttackSpeed.ToString("0.###"));
                sb.AppendLine("ZombieAttackSpeed=" + ZombieAttackSpeed.ToString("0.###"));
                sb.AppendLine("PlantHP=" + PlantHP.ToString("0.###"));
                sb.AppendLine("ZombieHP=" + ZombieHP.ToString("0.###"));
                sb.AppendLine("PlantInvincible=" + PlantInvincible);
                sb.AppendLine("ZombieInvincible=" + ZombieInvincible);
                sb.AppendLine("CharmPlant=" + CharmPlant);
                sb.AppendLine("CharmZombie=" + CharmZombie);
                sb.AppendLine("BulletTrack=" + BulletTrack);
                sb.AppendLine("BulletFollowMouse=" + BulletFollowMouse);
                sb.AppendLine("BulletRandom=" + BulletRandom);
                sb.AppendLine("BulletType=" + BulletType);
                sb.AppendLine("PlantAutoFire=" + PlantAutoFire);
                sb.AppendLine("PlantColumn=" + PlantColumn);
                sb.AppendLine("NoSleep=" + NoSleep);
                sb.AppendLine("ClearCrater=" + ClearCrater);
                sb.AppendLine("ConveyorFast=" + ConveyorFast);
                sb.AppendLine("RainFast=" + RainFast);
                sb.AppendLine("VaseRandom=" + VaseRandom);
                sb.AppendLine("SeedBankRandom=" + SeedBankRandom);
                sb.AppendLine("PlantOverlap=" + PlantOverlap);
                sb.AppendLine("IgnoreTerrain=" + IgnoreTerrain);
                sb.AppendLine("IgnorePurple=" + IgnorePurple);
                sb.AppendLine("FogESP=" + FogESP);
                sb.AppendLine("ZombieColor=" + ZombieColor);
                sb.AppendLine("ZombieDance=" + ZombieDance);
                sb.AppendLine("PlantNoAttack=" + PlantNoAttack);
                sb.AppendLine("ZombieNoAttack=" + ZombieNoAttack);
                sb.AppendLine("ZombieNoMove=" + ZombieNoMove);
                sb.AppendLine("GloveMode=" + GloveMode);
                sb.AppendLine("NoFlicker=" + NoFlicker);
                sb.AppendLine("BossNoBow=" + BossNoBow);
                sb.AppendLine("CanChooseAll=" + CanChooseAll);
                sb.AppendLine("UnlockPackets=" + UnlockPackets);
                sb.AppendLine("NoCostRise=" + NoCostRise);
                sb.AppendLine("NoThrowImp=" + NoThrowImp);
                sb.AppendLine("NoZombieSpawn=" + NoZombieSpawn);
                sb.AppendLine("PerfMode=" + PerfMode);
                sb.AppendLine("PlantTriple=" + PlantTriple);
                sb.AppendLine("TextColorMode=" + TextColorMode);
                sb.AppendLine("ZeroCost=" + ZeroCost);
                sb.AppendLine("GameSpeed=" + GameSpeed.ToString("0.###"));
                sb.AppendLine("NoCooldown=" + NoCooldown);
                sb.AppendLine("AlmanacAll=" + AlmanacAll);
                sb.AppendLine("CannonNoCooldown=" + CannonNoCooldown);
                sb.AppendLine("IgnoreHouse=" + IgnoreHouse);
                sb.AppendLine("IgnoreWarningLine=" + IgnoreWarningLine);
                sb.AppendLine("PlantSquash=" + PlantSquash);
                sb.AppendLine("JellyMode=" + JellyMode);
                sb.AppendLine("ForceRain=" + ForceRain);
                sb.AppendLine("ForceFog=" + ForceFog);
                sb.AppendLine("IgnoreRedLine=" + IgnoreRedLine);
                sb.AppendLine("SeedBankRandomZombie=" + SeedBankRandomZombie);
                sb.AppendLine("ShovelCherry=" + ShovelCherry);
                sb.AppendLine("BloverClearAll=" + BloverClearAll);
                sb.AppendLine("CannonMultiShot=" + CannonMultiShot);
                sb.AppendLine("PlantFullRange=" + PlantFullRange);
                sb.AppendLine("CrystalInfinite=" + CrystalInfinite);
                sb.AppendLine("WavePaused=" + WavePaused);
                sb.AppendLine("SpawnMultiplier=" + SpawnMultiplier);
                sb.AppendLine("BungiFastGrab=" + BungiFastGrab);
                sb.AppendLine("BungiIgnoreUmbrella=" + BungiIgnoreUmbrella);
                sb.AppendLine("JackboxFastBomb=" + JackboxFastBomb);
                sb.AppendLine("ZombiesFollowMouse=" + ZombiesFollowMouse);
                sb.AppendLine("BungiSpawnJackbox=" + BungiSpawnJackbox);
                sb.AppendLine("GlobalOverridesEnabled=" + GlobalOverridesEnabled);
                sb.AppendLine("ConsoleEnabled=" + ConsoleEnabled);
                sb.AppendLine("TrickEnabled=" + TrickEnabled);
                sb.AppendLine("TrickBox=" + TrickBox);
                sb.AppendLine("TrickRain=" + TrickRain);
                sb.AppendLine("TrickConveyor=" + TrickConveyor);
                sb.AppendLine("TrickFixedOnly=" + TrickFixedOnly);
                sb.AppendLine("TrickPool=" + TrickPool);
                sb.AppendLine("SeedBankEveryFrame=" + SeedBankEveryFrame);
                
                sb.AppendLine("Enabled=" + Enabled);
                sb.AppendLine("FunEnabled=" + FunEnabled);
                sb.AppendLine("BGEnabled=" + BGEnabled);
                sb.AppendLine("InfiniteSun=" + InfiniteSun);
                sb.AppendLine("InfiniteCoin=" + InfiniteCoin);
                sb.AppendLine("ESPEnabled=" + ESPEnabled);
                sb.AppendLine("ESPZombie=" + ESPZombie);
                sb.AppendLine("ESPPlant=" + ESPPlant);
                sb.AppendLine("VaseESP=" + VaseESP);
                sb.AppendLine("ChomperFastSwallow=" + ChomperFastSwallow);
                sb.AppendLine("Speed=" + Speed.ToString("0.###"));
                sb.AppendLine("Style=" + Style);
                sb.AppendLine("ZombieScale=" + ZombieScale.ToString("0.###"));
                sb.AppendLine("PlantScale=" + PlantScale.ToString("0.###"));
                sb.AppendLine("DanmakuSpeed=" + DanmakuSpeed.ToString("0.###"));
                sb.AppendLine("CustomMessages=" + CustomMessages);
                
                var fa = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
                if (fa != null)
                {
                    fa.StoreString(sb.ToString());
                    fa.Close();
                }
            }
            catch { }
        }

        
        public static void Load()
        {
            try
            {
                if (!Godot.FileAccess.FileExists(SavePath)) return;
                var fa = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Read);
                if (fa == null) return;
                string all = fa.GetAsText();
                fa.Close();
                foreach (var line in all.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.None))
                {
                    var idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = line.Substring(0, idx).Trim();
                    string v = line.Substring(idx + 1).Trim();
                    bool b; float f;
                    switch (k)
                    {
                        case "PlantAttackSpeed": if (float.TryParse(v, out f)) PlantAttackSpeed = f; break;
                        case "ZombieAttackSpeed": if (float.TryParse(v, out f)) ZombieAttackSpeed = f; break;
                        case "PlantHP": if (float.TryParse(v, out f)) PlantHP = f; break;
                        case "ZombieHP": if (float.TryParse(v, out f)) ZombieHP = f; break;
                        case "PlantInvincible": if (bool.TryParse(v, out b)) PlantInvincible = b; break;
                        case "ZombieInvincible": if (bool.TryParse(v, out b)) ZombieInvincible = b; break;
                        case "CharmPlant": if (bool.TryParse(v, out b)) CharmPlant = b; break;
                        case "CharmZombie": if (bool.TryParse(v, out b)) CharmZombie = b; break;
                        case "BulletTrack": if (bool.TryParse(v, out b)) BulletTrack = b; break;
                        case "BulletFollowMouse": if (bool.TryParse(v, out b)) BulletFollowMouse = b; break;
                        case "BulletRandom": if (bool.TryParse(v, out b)) BulletRandom = b; break;
                        case "BulletType": BulletType = v; break;
                        case "PlantAutoFire": if (bool.TryParse(v, out b)) PlantAutoFire = b; break;
                        case "PlantColumn": if (bool.TryParse(v, out b)) PlantColumn = b; break;
                        case "NoSleep": if (bool.TryParse(v, out b)) NoSleep = b; break;
                        case "ClearCrater": if (bool.TryParse(v, out b)) ClearCrater = b; break;
                        case "ConveyorFast": if (bool.TryParse(v, out b)) ConveyorFast = b; break;
                        case "RainFast": if (bool.TryParse(v, out b)) RainFast = b; break;
                        case "VaseRandom": if (bool.TryParse(v, out b)) VaseRandom = b; break;
                        case "SeedBankRandom": if (bool.TryParse(v, out b)) SeedBankRandom = b; break;
                        case "PlantOverlap": if (bool.TryParse(v, out b)) PlantOverlap = b; break;
                        case "IgnoreTerrain": if (bool.TryParse(v, out b)) IgnoreTerrain = b; break;
                        case "IgnorePurple": if (bool.TryParse(v, out b)) IgnorePurple = b; break;
                        case "FogESP": if (bool.TryParse(v, out b)) FogESP = b; break;
                        case "ZombieColor": if (bool.TryParse(v, out b)) ZombieColor = b; break;
                        case "ZombieDance": if (bool.TryParse(v, out b)) ZombieDance = b; break;
                        case "PlantNoAttack": if (bool.TryParse(v, out b)) PlantNoAttack = b; break;
                        case "ZombieNoAttack": if (bool.TryParse(v, out b)) ZombieNoAttack = b; break;
                        case "ZombieNoMove": if (bool.TryParse(v, out b)) ZombieNoMove = b; break;
                        case "GloveMode": if (bool.TryParse(v, out b)) GloveMode = b; break;
                        case "NoFlicker": if (bool.TryParse(v, out b)) NoFlicker = b; break;
                        case "BossNoBow": if (bool.TryParse(v, out b)) BossNoBow = b; break;
                        case "CanChooseAll": if (bool.TryParse(v, out b)) CanChooseAll = b; break;
                        case "UnlockPackets": if (bool.TryParse(v, out b)) UnlockPackets = b; break;
                        case "NoCostRise": if (bool.TryParse(v, out b)) NoCostRise = b; break;
                        case "NoThrowImp": if (bool.TryParse(v, out b)) NoThrowImp = b; break;
                        case "NoZombieSpawn": if (bool.TryParse(v, out b)) NoZombieSpawn = b; break;
                        case "PerfMode": if (bool.TryParse(v, out b)) PerfMode = b; break;
                        case "PlantTriple": if (bool.TryParse(v, out b)) PlantTriple = b; break;
                        case "TextColorMode": if (int.TryParse(v, out var iv)) TextColorMode = iv; break;
                        case "ZeroCost": if (bool.TryParse(v, out b)) ZeroCost = b; break;
                        case "GameSpeed": if (float.TryParse(v, out f)) GameSpeed = f; break;
                        case "NoCooldown": if (bool.TryParse(v, out b)) NoCooldown = b; break;
                        case "AlmanacAll": if (bool.TryParse(v, out b)) AlmanacAll = b; break;
                        case "CannonNoCooldown": if (bool.TryParse(v, out b)) CannonNoCooldown = b; break;
                        case "IgnoreHouse": if (bool.TryParse(v, out b)) IgnoreHouse = b; break;
                        case "IgnoreWarningLine": if (bool.TryParse(v, out b)) IgnoreWarningLine = b; break;
                        case "PlantSquash": if (bool.TryParse(v, out b)) PlantSquash = b; break;
                        case "JellyMode": if (bool.TryParse(v, out b)) JellyMode = b; break;
                        case "ForceRain": if (bool.TryParse(v, out b)) ForceRain = b; break;
                        case "ForceFog": if (bool.TryParse(v, out b)) ForceFog = b; break;
                        case "IgnoreRedLine": if (bool.TryParse(v, out b)) IgnoreRedLine = b; break;
                        case "SeedBankRandomZombie": if (bool.TryParse(v, out b)) SeedBankRandomZombie = b; break;
                        case "ShovelCherry": if (bool.TryParse(v, out b)) ShovelCherry = b; break;
                        case "BloverClearAll": if (bool.TryParse(v, out b)) BloverClearAll = b; break;
                        case "CannonMultiShot": if (int.TryParse(v, out var cm)) CannonMultiShot = cm; break;
                        case "PlantFullRange": if (bool.TryParse(v, out b)) PlantFullRange = b; break;
                        case "CrystalInfinite": if (bool.TryParse(v, out b)) CrystalInfinite = b; break;
                        case "WavePaused": if (bool.TryParse(v, out b)) WavePaused = b; break;
                        case "SpawnMultiplier": if (int.TryParse(v, out var sm)) SpawnMultiplier = sm; break;
                        case "BungiFastGrab": if (bool.TryParse(v, out b)) BungiFastGrab = b; break;
                        case "BungiIgnoreUmbrella": if (bool.TryParse(v, out b)) BungiIgnoreUmbrella = b; break;
                        case "JackboxFastBomb": if (bool.TryParse(v, out b)) JackboxFastBomb = b; break;
                        case "ZombiesFollowMouse": if (bool.TryParse(v, out b)) ZombiesFollowMouse = b; break;
                        case "BungiSpawnJackbox": if (bool.TryParse(v, out b)) BungiSpawnJackbox = b; break;
                        case "GlobalOverridesEnabled": if (bool.TryParse(v, out b)) GlobalOverridesEnabled = b; break;
                        case "ConsoleEnabled": if (bool.TryParse(v, out b)) ConsoleEnabled = b; break;
                        case "TrickEnabled": if (bool.TryParse(v, out b)) TrickEnabled = b; break;
                        case "TrickBox": if (bool.TryParse(v, out b)) TrickBox = b; break;
                        case "TrickRain": if (bool.TryParse(v, out b)) TrickRain = b; break;
                        case "TrickConveyor": if (bool.TryParse(v, out b)) TrickConveyor = b; break;
                        case "TrickFixedOnly": if (bool.TryParse(v, out b)) TrickFixedOnly = b; break;
                        case "TrickPool": TrickPool = v; break;
                        case "SeedBankEveryFrame": if (bool.TryParse(v, out b)) SeedBankEveryFrame = b; break;
                        case "Enabled": if (bool.TryParse(v, out b)) Enabled = b; break;
                        case "FunEnabled": if (bool.TryParse(v, out b)) FunEnabled = b; break;
                        case "BGEnabled": if (bool.TryParse(v, out b)) BGEnabled = b; break;
                        case "InfiniteSun": if (bool.TryParse(v, out b)) InfiniteSun = b; break;
                        case "InfiniteCoin": if (bool.TryParse(v, out b)) InfiniteCoin = b; break;
                        case "ESPEnabled": if (bool.TryParse(v, out b)) ESPEnabled = b; break;
                        case "ESPZombie": if (bool.TryParse(v, out b)) ESPZombie = b; break;
                        case "ESPPlant": if (bool.TryParse(v, out b)) ESPPlant = b; break;
                        case "VaseESP": if (bool.TryParse(v, out b)) VaseESP = b; break;
                        case "ChomperFastSwallow": if (bool.TryParse(v, out b)) ChomperFastSwallow = b; break;
                        case "Speed": if (float.TryParse(v, out f)) Speed = f; break;
                        case "Style": if (int.TryParse(v, out var st)) Style = st; break;
                        case "ZombieScale": if (float.TryParse(v, out f)) ZombieScale = f; break;
                        case "PlantScale": if (float.TryParse(v, out f)) PlantScale = f; break;
                        case "DanmakuSpeed": if (float.TryParse(v, out f)) DanmakuSpeed = f; break;
                        case "CustomMessages": CustomMessages = v; break;
                    }
                }
            }
            catch { }
        }

        
        
        
        public static bool AnyModActive()
        {
            return InfiniteSun || InfiniteCoin || NoCooldown || AlmanacAll || IgnorePurple ||
                   FogESP || ClearCrater || ConveyorFast || RainFast || VaseRandom || SeedBankRandom ||
                   ZombieColor || ZombieDance || BulletFollowMouse || PlantAutoFire ||
                   BulletTrack || BulletRandom ||
                   PlantAttackSpeed != 1f || ZombieAttackSpeed != 1f || PlantHP != 1f || ZombieHP != 1f ||
                   PlantInvincible || ZombieInvincible || CharmPlant || CharmZombie ||
                   PlantNoAttack || ZombieNoAttack || ZombieNoMove || GloveMode || PlantTriple ||
                   NoCostRise || ZeroCost || BulletType.Length > 0 || CanChooseAll || UnlockPackets ||
                   NoZombieSpawn || BossNoBow || NoThrowImp || CannonNoCooldown || IgnoreHouse ||
                   IgnoreWarningLine || PlantSquash || JellyMode || ForceRain || ForceFog || IgnoreRedLine ||
                   SeedBankRandomZombie || ShovelCherry || BloverClearAll || CannonMultiShot > 1 ||
                   PlantFullRange || CrystalInfinite || WavePaused || SpawnMultiplier > 1 ||
                   BungiFastGrab || BungiIgnoreUmbrella || JackboxFastBomb || ZombiesFollowMouse || BungiSpawnJackbox ||
                   GlobalOverridesEnabled || ConsoleEnabled || TrickEnabled || TrickBox || TrickRain || TrickConveyor;
        }

        
        public const string Version = "26.12.23";   
        public const string GameVersion = "0.35";   
    }
}
