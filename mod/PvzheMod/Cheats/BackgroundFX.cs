using Godot;

namespace PvzheMod
{
    
    
    
    
    
    
    public static class BackgroundFX
    {
        private static CanvasLayer _layer;
        private static ColorRect _rect;
        private static double _lastSwitch;
        private static float _hue;
        private static bool _broken;

        public static void OnFrame(Node root)
        {
            try
            {
                if (_broken) return;
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;

                if (ModSettings.BGEnabled)
                {
                    if (_layer == null || !GodotObject.IsInstanceValid(_layer))
                        Ensure(tree.Root);
                    if (_layer != null && GodotObject.IsInstanceValid(_layer))
                    {
                        var size = tree.Root.Size;
                        if (_rect.Size != size) _rect.Size = size;
                        
                        var now = Time.GetTicksMsec() / 1000.0;
                        if (now - _lastSwitch >= 0.5)
                        {
                            _lastSwitch = now;
                            _hue += 0.03f;
                            if (_hue >= 1f) _hue -= 1f;
                            var c = Color.FromHsv(_hue, 0.6f, 1f);
                            _rect.Color = new Color(c.R, c.G, c.B, 0.06f);   
                        }
                    }
                }
                else
                {
                    Destroy();
                }
            }
            catch { }
        }

        static void Ensure(Node root)
        {
            try
            {
                if (_layer != null && GodotObject.IsInstanceValid(_layer)) return;
                _layer = new CanvasLayer();
                _layer.Name = "PvzBGFX";
                _layer.Layer = -10;   
                root.AddChild(_layer);

                _rect = new ColorRect();
                _rect.MouseFilter = Control.MouseFilterEnum.Ignore;
                var vp = root.GetViewport();
                _rect.Size = vp != null ? vp.GetVisibleRect().Size : new Vector2(1280, 720);
                _rect.Color = new Color(1f, 0.5f, 0.2f, 0.06f);
                _layer.AddChild(_rect);
                _lastSwitch = Time.GetTicksMsec() / 1000.0;
                Bootstrap.Log("背景彩虹已启用(ColorRect)");
            }
            catch (System.Exception ex)
            {
                _broken = true;   
                Bootstrap.Log("背景彩虹异常: " + ex.Message);
            }
        }

        static void Destroy()
        {
            if (_layer != null && GodotObject.IsInstanceValid(_layer)) _layer.QueueFree();
            _layer = null;
            _rect = null;
        }
    }
}
