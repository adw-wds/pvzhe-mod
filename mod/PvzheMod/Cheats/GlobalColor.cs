using System;
using System.Collections.Generic;
using Godot;

namespace PvzheMod
{
    
    
    
    
    
    public static class GlobalColor
    {
        private static float _t;
        private static float _tq;               
        private static int _refresh;
        private static int _btnTimer;
        private static bool _logged;
        private static Node _collectedScene;
        private static readonly List<Control> _labels = new List<Control>();   
        private static readonly List<Control> _buttons = new List<Control>();  
        private static Shader _shader;
        private static ShaderMaterial _sharedMat;   
        private static float _lastSpeed = -1f;      
        private static float _lastStyle = -1f;      
        private static int _mountTimer;             
        private const string ColorMetaKey = "pzmColorCache";   

        static string ShaderCode()
        {
            return "shader_type canvas_item;\n"
                + "uniform float time = 0.0;\n"
                + "uniform float speed = 1.0;\n"
                + "uniform float sat : hint_range(0.0, 1.0) = 0.85;\n"
                + "uniform float style : hint_range(0.0, 15.0) = 0.0;\n"
                + "vec3 hsv2rgb(vec3 c){\n"
                + "  vec4 K = vec4(1.0, 2.0/3.0, 1.0/3.0, 3.0);\n"
                + "  vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);\n"
                + "  return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);\n"
                + "}\n"
                + "void fragment(){\n"
                + "  float h = fract(VERTEX.x * 0.01 + time * speed);\n"
                + "  vec3 col;\n"
                + "  if (style < 0.5) col = hsv2rgb(vec3(h, sat, 1.0));\n"
                + "  else if (style < 1.5) col = hsv2rgb(vec3(0.03 + h * 0.05, 0.95, 1.0));\n"
                + "  else if (style < 2.5) col = hsv2rgb(vec3(0.58 + h * 0.10, 0.90, 1.0));\n"
                + "  else if (style < 3.5) col = hsv2rgb(vec3(h * 2.0, 1.0, 1.0));\n"
                + "  else if (style < 4.5) col = hsv2rgb(vec3(0.90 + h * 0.04, 0.50, 1.0));\n"
                + "  else if (style < 5.5) col = hsv2rgb(vec3(0.42 + h * 0.05, 0.55, 1.0));\n"
                + "  else if (style < 6.5) col = vec3(0.92);\n"
                + "  else if (style < 7.5) col = hsv2rgb(vec3(h * 0.10, 1.0, 1.0));\n"
                + "  else if (style < 8.5) col = hsv2rgb(vec3(0.33 + h * 0.06, 0.80, 1.0));\n"
                + "  else if (style < 9.5) col = hsv2rgb(vec3(0.90 + h * 0.08, 0.70, 1.0));\n"
                + "  else if (style < 10.5) col = hsv2rgb(vec3(0.75 + h * 0.07, 0.75, 1.0));\n"
                + "  else if (style < 11.5) col = hsv2rgb(vec3(0.52 + h * 0.06, 0.85, 1.0));\n"
                + "  else if (style < 12.5) col = hsv2rgb(vec3(0.05 + h * 0.12, 0.90, 1.0));\n"
                + "  else if (style < 13.5) col = hsv2rgb(vec3(0.35 + h * 0.12, 0.80, 1.0));\n"
                + "  else if (style < 14.5) col = hsv2rgb(vec3(0.20 + h * 0.05, 0.85, 0.95));\n"
                + "  else col = hsv2rgb(vec3(0.13 + h * 0.05, 0.95, 1.0));\n"
                + "  COLOR = vec4(col, COLOR.a);\n"
                + "}\n";
        }

        
        public static void Tick(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                
                if (!ModSettings.Enabled) return;
                if (!_logged) { _logged = true; Bootstrap.Log("OnFrame 运行中"); }

                _t += 0.02f * ModSettings.Speed;
                _tq = (float)Math.Round(_t * 5f) / 5f;   

                if (_shader == null)
                {
                    _shader = new Shader();
                    _shader.Code = ShaderCode();
                    _sharedMat = new ShaderMaterial();
                    _sharedMat.Shader = _shader;
                }

                var tree = root.GetTree();
                
                Node target = tree != null && tree.Root != null ? tree.Root : root;

                
                
                if (_collectedScene != target || ++_refresh >= (ModSettings.PerfMode ? 360 : 120))
                {
                    _refresh = 0;
                    _collectedScene = target;
                    _labels.Clear();
                    _buttons.Clear();
                    CollectControls(target);
                    
                    if (ModSettings.TextColorMode != 0 || _labels.Count > 200)
                    {
                        foreach (var l in _labels) _buttons.Add(l);
                        _labels.Clear();
                    }
                }

                
                _sharedMat.SetShaderParameter("time", _t);
                if (_lastSpeed != ModSettings.Speed) { _lastSpeed = ModSettings.Speed; _sharedMat.SetShaderParameter("speed", _lastSpeed); }
                if (_lastStyle != (float)ModSettings.Style) { _lastStyle = (float)ModSettings.Style; _sharedMat.SetShaderParameter("style", _lastStyle); }
                if (_sharedMat.GetShaderParameter("sat").VariantType == Variant.Type.Nil) _sharedMat.SetShaderParameter("sat", 0.6f);

                
                if (_labels.Count > 0 && ++_mountTimer >= 20)
                {
                    _mountTimer = 0;
                    for (int i = 0; i < _labels.Count; i++)
                    {
                        var c = _labels[i];
                        if (!GodotObject.IsInstanceValid(c)) continue;
                        if (c.Material != _sharedMat)
                        {
                            c.Material = _sharedMat;
                            c.AddThemeConstantOverride("outline_size", 0);
                            c.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0f));
                        }
                    }
                }

                
                
                int btnEvery = ModSettings.PerfMode ? 30 : (_labels.Count + _buttons.Count > 100 ? 12 : 8);
                if ((_labels.Count > 0 || _buttons.Count > 0) && ++_btnTimer >= btnEvery)
                {
                    _btnTimer = 0;
                    Color bcolor;
                    if (ModSettings.TextColorMode == 1) bcolor = Colors.White;
                    else if (ModSettings.TextColorMode == 2) bcolor = Colors.Black;
                    else { var bc = HsvToRgb((_tq % 1f + 1f) % 1f, 0.45f, 1f); bcolor = new Color(bc.r, bc.g, bc.b, 1f); }
                    ApplyColor(_labels, bcolor);
                    ApplyColor(_buttons, bcolor);
                }
            }
            catch (Exception ex)
            {
                Bootstrap.Log("全局彩色异常: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        
        static void ApplyColor(List<Control> list, Color c)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var ctl = list[i];
                if (!GodotObject.IsInstanceValid(ctl)) continue;
                if (ctl.HasMeta(ColorMetaKey))
                {
                    Color pc;
                    try { pc = (Color)ctl.GetMeta(ColorMetaKey); } catch { pc = new Color(-1f, -1f, -1f, -1f); }
                    if (pc == c) continue;   
                }
                ctl.SetMeta(ColorMetaKey, c);
                ctl.AddThemeColorOverride("font_color", c);
                if (ctl is Button)
                {
                    ctl.AddThemeColorOverride("font_hover_color", c);
                    ctl.AddThemeColorOverride("font_pressed_color", c);
                }
                if (!ctl.HasMeta("pzmInit"))
                {
                    ctl.SetMeta("pzmInit", true);
                    ctl.AddThemeConstantOverride("outline_size", 0);
                    ctl.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0f));
                }
            }
        }

        static (float r, float g, float b) HsvToRgb(float h, float s, float v)
        {
            int i = (int)(h * 6f);
            float f = h * 6f - i;
            float p = v * (1f - s);
            float q = v * (1f - f * s);
            float t = v * (1f - (1f - f) * s);
            switch (i % 6)
            {
                case 0: return (v, t, p);
                case 1: return (q, v, p);
                case 2: return (p, v, t);
                case 3: return (p, q, v);
                case 4: return (t, p, v);
                default: return (v, p, q);
            }
        }

        
        
        static void CollectControls(Node node)
        {
            foreach (var child in node.GetChildren(true))
            {
                try
                {
                    if (child is Label || child is RichTextLabel)
                        _labels.Add((Control)child);
                    else if (child is Button || child is ItemList || child is Tree)
                        _buttons.Add((Control)child);
                }
                catch { }
                CollectControls(child);
            }
        }
    }
}
