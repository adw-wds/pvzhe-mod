using System;
using System.Reflection;
using Godot;

namespace PvzheMod
{
    
    public class ConsoleInputCatcher : Godot.Node
    {
        public override void _Input(Godot.InputEvent e)
        {
            try
            {
                if (e is Godot.InputEventKey k && k.Pressed && !k.Echo)
                {
                    if (k.PhysicalKeycode == Godot.Key.Volumedown || k.Keycode == Godot.Key.Volumedown
                        || k.PhysicalKeycode == Godot.Key.Volumeup || k.Keycode == Godot.Key.Volumeup)
                        GameCheats.ToggleConsoleIfIdle();
                }
            }
            catch { }
        }
    }

    
    
    
    
}
