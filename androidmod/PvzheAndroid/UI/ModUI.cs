using Godot;

namespace PvzheMod
{
    
    
    
    
    public static class ModUI
    {
        private static CanvasLayer _uiLayer;
        private static Button _btn;
        private static bool _uiHidden;      
        private static bool _volPrev;       
        private static Label _uiHint;       
        private static Label _consoleHint;  
        private static bool _dragging;
        private static Vector2 _dragOffset;
        private static string[] _skinCards = new string[0];   
        private static PanelContainer _panel;
        private static bool _panelDragging;
        private static Vector2 _panelDragOffset;
        
        private static ScrollContainer _scrollDragTarget;   
        private static float _scrollDragStartY;             
        private static int _scrollDragStartVal;             
        private static float _scrollDragScale = 1f;         
        
        private static readonly System.Collections.Generic.List<ScrollContainer> _pages = new();
        private static readonly System.Collections.Generic.List<Button> _navButtons = new();
        private static int _pageIndex;
        private static bool _pageAnimating;              
        private static Control _pagesHost;                  
        private static VBoxContainer _navBox;               
        
        private static ScrollContainer _touchScroll;
        private static ScrollContainer _navScroll;          
        private static bool _touchDown;
        private static float _touchStartY;
        private static int _touchStartVal;
        private static LineEdit _danmakuEdit;
        private static LineEdit _trickPoolEdit;
        private static Vector2 _lastSize;
        private static Vector2 _btnRel = new Vector2(0.5f, 0.15f);   

        private static CanvasLayer _toastLayer;                       
        private static readonly System.Collections.Generic.List<PanelContainer> _toastStack = new(); 
        private static float _toastHue;                               
        private static readonly System.Collections.Generic.HashSet<ulong> _toastHooked = new(); 
        private static int _toastHookTimer;                           
        private const float _toastStep = 56f;                         
        
        private static readonly System.Collections.Generic.HashSet<string> _toastExclude = new()
        {
            "彩虹","红金","蓝紫","霓虹","粉彩","青绿","纯白","火焰","薄荷","樱花","紫罗兰","海洋","日落","极光","森林","柠檬",
            "关于","文字","趣味","皮肤",
            "-","+"
        };

        
        static void ShowFuncToast(string name, bool on)
        {
            ShowToastText(name + (on ? " 已开启" : " 已关闭"));
        }

        
        static void ShowToastText(string text)
        {
            try
            {
                if (_toastLayer == null || !GodotObject.IsInstanceValid(_toastLayer))
                {
                    Node parent = (_uiLayer != null && GodotObject.IsInstanceValid(_uiLayer)) ? _uiLayer : null;
                    if (parent == null)
                    {
                        var tree = Godot.Engine.GetMainLoop() as SceneTree;
                        parent = tree != null ? tree.Root : null;
                    }
                    if (parent == null) { Bootstrap.Log("弹窗: 父节点为空，无法显示"); return; }
                    _toastLayer = new CanvasLayer();
                    _toastLayer.Name = "FuncToast";
                    _toastLayer.Layer = 150;
                    _toastLayer.ProcessMode = Node.ProcessModeEnum.Always;
                    parent.AddChild(_toastLayer);
                }
                
                float y = 16f + _toastStack.Count * _toastStep;
                var panel = new PanelContainer();
                var sb = new StyleBoxFlat();
                sb.BgColor = new Color(0.93f, 0.97f, 1f, 0.16f);   
                sb.SetBorderWidthAll(1);
                sb.BorderColor = new Color(1f, 1f, 1f, 0.5f);
                sb.SetCornerRadiusAll(12);
                sb.ShadowColor = new Color(0f, 0f, 0f, 0.35f);
                sb.ShadowSize = 12;
                sb.SetContentMarginAll(14);
                panel.AddThemeStyleboxOverride("panel", sb);
                panel.MouseFilter = Control.MouseFilterEnum.Ignore;   
                panel.CustomMinimumSize = new Vector2(0f, 46f);       
                var label = new Label();
                label.Text = text;
                label.AddThemeFontSizeOverride("font_size", 17);
                label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.65f));
                label.AddThemeConstantOverride("shadow_offset_x", 1);
                label.AddThemeConstantOverride("shadow_offset_y", 1);
                panel.AddChild(label);
                _toastLayer.AddChild(panel);
                _toastStack.Add(panel);
                var start = new Vector2(-320f, y);
                var end = new Vector2(16f, y);
                panel.Position = start;
                var tween = panel.CreateTween();
                tween.TweenProperty(panel, "position", end, 0.35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                tween.TweenInterval(1.0f);
                tween.TweenProperty(panel, "position", start, 0.35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
                tween.TweenCallback(Callable.From(() => RemoveToast(panel)));
                Bootstrap.Log("弹窗: " + text);
            }
            catch (System.Exception ex) { Bootstrap.Log("弹窗异常: " + ex.Message); }
        }

        
        static void RemoveToast(PanelContainer panel)
        {
            try
            {
                _toastStack.Remove(panel);
                if (GodotObject.IsInstanceValid(panel)) panel.QueueFree();
                float y = 16f;
                for (int i = 0; i < _toastStack.Count; i++)
                {
                    var p = _toastStack[i];
                    if (p == null || !GodotObject.IsInstanceValid(p)) { _toastStack.RemoveAt(i); i--; continue; }
                    float ny = y;
                    y += _toastStep;
                    if (Mathf.Abs(p.Position.Y - ny) > 1f)
                    {
                        var tw = p.CreateTween();
                        tw.TweenProperty(p, "position:y", ny, 0.28f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                    }
                }
            }
            catch { }
        }

        
        static void HookToastTree(Node node)
        {
            try
            {
                int hooked = 0;
                foreach (var child in node.GetChildren())
                {
                    if (child is CheckButton cb)
                    {
                        var id = cb.GetInstanceId();
                        if (_toastHooked.Add(id)) { cb.Toggled += v => { ShowFuncToast(cb.Text, v); ModSettings.Save(); }; hooked++; }
                    }
                    else if (child is Button bt)
                    {
                        
                        if (!IsToastExcluded(bt))
                        {
                            var id = bt.GetInstanceId();
                            if (_toastHooked.Add(id)) { bt.Pressed += () => ShowToastText(bt.Text + " 已执行"); hooked++; }
                        }
                    }
                    HookToastTree(child);
                }
                if (hooked > 0) Bootstrap.Log("弹窗hook: 新订阅 " + hooked + " 个");
            }
            catch (System.Exception ex) { Bootstrap.Log("弹窗hook异常: " + ex.Message); }
        }

        
        static bool IsToastExcluded(Button bt)
        {
            try
            {
                var t = bt.Text;
                if (string.IsNullOrEmpty(t)) return true;
                if (t.StartsWith("MOD")) return true;      
                if (t.Contains("B站")) return true;        
                if (_toastExclude.Contains(t)) return true;  
                return false;
            }
            catch { return true; }
        }

        
        public static void TickToast(Node root)
        {
            try
            {
                CheckUIToggle();   
                
                if (_toastStack.Count > 0)
                {
                    _toastHue += 0.022f;
                    if (_toastHue > 1f) _toastHue -= 1f;
                    var c = Color.FromHsv(_toastHue, 1f, 1f);
                    for (int i = 0; i < _toastStack.Count; i++)
                    {
                        var p = _toastStack[i];
                        if (p == null || !GodotObject.IsInstanceValid(p)) continue;
                        if (p.GetChildCount() > 0 && p.GetChild(0) is Label lb)
                            lb.AddThemeColorOverride("font_color", c);
                    }
                }
                if (++_toastHookTimer % 15 != 0) return;
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                HookToastTree(_uiLayer);
            }
            catch { }
        }

        
        
        static void CheckUIToggle()
        {
            try
            {
                bool k = Input.IsPhysicalKeyPressed(Key.Volumeup) || Input.IsKeyPressed(Key.Volumeup);
                if (k && !_volPrev) ToggleUI();
                _volPrev = k;
            }
            catch { }
        }

        
        static void ToggleUI()
        {
            _uiHidden = !_uiHidden;
            if (_uiLayer != null && GodotObject.IsInstanceValid(_uiLayer))
                _uiLayer.Visible = !_uiHidden;
            Bootstrap.Log("ModUI: 悬浮窗 " + (_uiHidden ? "已隐藏" : "已显示") + "（音量+）");
        }

        public static void Ensure(Node root)
        {
            try
            {
                if (root == null || !GodotObject.IsInstanceValid(root)) return;
                var tree = root.GetTree();
                if (tree == null || tree.Root == null) return;

                
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer))
                {
                    _uiLayer = new CanvasLayer();
                    _uiLayer.Name = "PvzModUI";
                    _uiLayer.Layer = 100;
                    
                    
                    _uiLayer.ProcessMode = Godot.Node.ProcessModeEnum.Always;
                    tree.Root.AddChild(_uiLayer);
                }
                
                var rect = tree.Root.GetViewport().GetVisibleRect();
                var vsize = rect.Size;
                
                if (_uiHint == null || !GodotObject.IsInstanceValid(_uiHint))
                {
                    _uiHint = new Label();
                    _uiHint.Text = "按 音量+ 开关悬浮窗";
                    _uiHint.Position = new Vector2(vsize.X - 170, 6);
                    _uiHint.AddThemeFontSizeOverride("font_size", 12);
                    _uiHint.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.4f, 0.95f));
                    _uiHint.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
                    _uiHint.AddThemeConstantOverride("shadow_offset_x", 1);
                    _uiHint.AddThemeConstantOverride("shadow_offset_y", 1);
                    _uiLayer.AddChild(_uiHint);
                }

                
                if (_consoleHint == null || !GodotObject.IsInstanceValid(_consoleHint))
                {
                    _consoleHint = new Label();
                    _consoleHint.Text = "控制台：音量- 开关";
                    _consoleHint.Position = new Vector2(vsize.X - 200, 26);
                    _consoleHint.AddThemeFontSizeOverride("font_size", 12);
                    _consoleHint.AddThemeColorOverride("font_color", new Color(0.7f, 1f, 0.8f, 0.95f));
                    _consoleHint.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
                    _consoleHint.AddThemeConstantOverride("shadow_offset_x", 1);
                    _consoleHint.AddThemeConstantOverride("shadow_offset_y", 1);
                    _uiLayer.AddChild(_consoleHint);
                }

                if (_btn != null && GodotObject.IsInstanceValid(_btn))
                {
                    
                    if (_lastSize != vsize)
                    {
                        _lastSize = vsize;
                        _btn.Position = new Vector2(vsize.X * _btnRel.X - 75, vsize.Y * _btnRel.Y);
                    }
                    return;
                }

                var btn = new Button();
                btn.Name = "ModSettingsBtn";
                btn.Text = "MOD v" + ModSettings.Version;
                
                btn.Position = new Vector2(vsize.X * _btnRel.X - 85, vsize.Y * _btnRel.Y);
                btn.Size = new Vector2(170, 44);
                
                var bsb = new StyleBoxFlat();
                bsb.BgColor = new Color(0.05f, 0.08f, 0.055f, 0.62f);
                bsb.BorderColor = new Color(1f, 1f, 1f, 0.25f);
                bsb.SetBorderWidthAll(1);
                bsb.SetCornerRadiusAll(22);
                bsb.ShadowColor = new Color(0f, 0f, 0f, 0.4f);
                bsb.ShadowSize = 10;
                btn.AddThemeStyleboxOverride("normal", bsb);
                btn.AddThemeStyleboxOverride("hover", bsb);
                btn.AddThemeStyleboxOverride("pressed", bsb);
                btn.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
                btn.AddThemeColorOverride("font_color", new Color(0.9f, 1f, 0.8f));
                btn.GuiInput += OnBtnGuiInput;
                btn.Pressed += OnSettingsPressed;
                _uiLayer.AddChild(btn);
                _btn = btn;
                _lastSize = vsize;
                Bootstrap.Log("ModUI: 按钮已创建 视口=" + vsize.X + "x" + vsize.Y);
            }
            catch (System.Exception ex) { Bootstrap.Log("ModUI 异常: " + ex.Message); }
        }

        
        static void CheckWindowSize(Vector2 size)
        {
            try
            {
                if (_lastSize == size) return;
                _lastSize = size;
                
                if (_btn != null && GodotObject.IsInstanceValid(_btn))
                {
                    
                    _btn.Position = new Vector2(
                        Mathf.Max(0, Mathf.Min(_btn.Position.X, size.X - _btn.Size.X)),
                        Mathf.Max(0, Mathf.Min(_btn.Position.Y, size.Y - _btn.Size.Y)));
                }
                
                if (_panel != null && GodotObject.IsInstanceValid(_panel))
                {
                    _panel.Position = new Vector2(
                        Mathf.Max(0, Mathf.Min(_panel.Position.X, size.X - _panel.Size.X)),
                        Mathf.Max(0, Mathf.Min(_panel.Position.Y, size.Y - _panel.Size.Y)));
                }
            }
            catch { }
        }

        
        
        static void StartSkinScan(OptionButton cardSel, OptionButton skinSel, Button scanBtn)
        {
            try
            {
                if (scanBtn != null && GodotObject.IsInstanceValid(scanBtn)) { scanBtn.Text = "扫描中..."; scanBtn.Disabled = true; }
                GameCheats.OnSkinScanDone = res =>
                {
                    try
                    {
                        _skinCards = res;
                        if (cardSel != null && GodotObject.IsInstanceValid(cardSel))
                        {
                            cardSel.Clear();
                            cardSel.AddItem("（" + res.Length + " 张卡有皮肤）", 0);
                            for (int i = 0; i < res.Length; i++)
                                cardSel.AddItem(GameCheats.GetPacketDisplayName(res[i]), i + 1);
                        }
                        if (skinSel != null && GodotObject.IsInstanceValid(skinSel)) { skinSel.Clear(); skinSel.AddItem("（先选卡牌）", 0); }
                        if (scanBtn != null && GodotObject.IsInstanceValid(scanBtn)) { scanBtn.Text = "重新扫描卡牌皮肤"; scanBtn.Disabled = false; }
                        Bootstrap.Log("ModUI: 扫描到 " + res.Length + " 张卡牌有皮肤");
                    }
                    catch { }
                };
                GameCheats.StartSkinScanFrameByFrame();
            }
            catch (System.Exception ex) { Bootstrap.Log("ModUI 启动皮肤扫描异常: " + ex.Message); }
        }

        
        static void OnBtnGuiInput(InputEvent @event)
        {
            try
            {
                if (_btn == null || !GodotObject.IsInstanceValid(_btn)) return;
                if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
                {
                    _dragging = mb.Pressed;
                    if (_dragging)
                        _dragOffset = _btn.Position - _btn.GetGlobalMousePosition();
                }
                else if (@event is InputEventMouseMotion motion && _dragging)
                {
                    
                    _btn.Position += motion.Relative;
                    var tree = _btn.GetTree();
                    if (tree != null && tree.Root != null)
                    {
                        var vs = tree.Root.GetViewport().GetVisibleRect().Size;
                        if (vs.X > 1 && vs.Y > 1)
                            _btnRel = new Vector2(_btn.Position.X / vs.X, _btn.Position.Y / vs.Y);
                    }
                }
                else if (@event is InputEventScreenTouch st)
                {
                    
                    _dragging = st.Pressed;
                    if (_dragging)
                        _dragOffset = _btn.Position - st.Position;
                }
                else if (@event is InputEventScreenDrag sd && _dragging)
                {
                    
                    var tree = _btn.GetTree();
                    if (tree != null && tree.Root != null)
                    {
                        var vp = tree.Root.GetViewport();
                        var vs = vp.GetVisibleRect().Size;
                        var win = vp.GetWindow();
                        var ws = win != null ? win.Size : vs;
                        float sx = vs.X / Mathf.Max(1, ws.X), sy = vs.Y / Mathf.Max(1, ws.Y);
                        _btn.Position += new Vector2(sd.Relative.X * sx, sd.Relative.Y * sy);
                        GD.Print("PZM drag sd=" + sd.Position.X.ToString("0") + "," + sd.Position.Y.ToString("0")
                            + " rel=" + sd.Relative.X.ToString("0") + "," + sd.Relative.Y.ToString("0")
                            + " btn=" + _btn.Position.X.ToString("0") + "," + _btn.Position.Y.ToString("0")
                            + " vs=" + vs.X.ToString("0") + "," + vs.Y.ToString("0")
                            + " ws=" + ws.X.ToString("0") + "," + ws.Y.ToString("0"));
                        if (vs.X > 1 && vs.Y > 1)
                            _btnRel = new Vector2(_btn.Position.X / vs.X, _btn.Position.Y / vs.Y);
                    }
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("ModUI 拖动异常: " + ex.Message); }
        }

        static void OnSettingsPressed()
        {
            try
            {
                Bootstrap.Log("ModUI: 面板构建开始");
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                if (_panel != null && GodotObject.IsInstanceValid(_panel))
                {
                    _panel.QueueFree(); _panel = null; _danmakuEdit = null;
                    ShowFloatingBtn();   
                    return;   
                }
                HideFloatingBtn();   

                
                var pc = new PanelContainer();
                pc.Name = "ModSettingsPanel";
                Vector2 vsz2 = new Vector2(1, 1);
                try { vsz2 = _uiLayer.GetTree().Root.GetViewport().GetVisibleRect().Size; } catch { }
                
                Vector2 psize = new Vector2(vsz2.X * 0.92f, vsz2.Y * 0.90f);
                Vector2 ppos = new Vector2((vsz2.X - psize.X) / 2f, Mathf.Max(8, (vsz2.Y - psize.Y) / 2f - 10));
                pc.Position = ppos;
                pc.Size = psize;
                pc.GuiInput += OnPanelGuiInput;   
                _uiLayer.AddChild(pc);
                _panel = pc;

                
                try
                {
                    var theme = new Godot.Theme();
                    
                    var psb = new StyleBoxFlat();
                    psb.BgColor = new Color(0.015f, 0.015f, 0.018f, 0.985f);
                    psb.BorderColor = new Color(1f, 1f, 1f, 0.22f);
                    psb.SetBorderWidthAll(1);
                    psb.SetCornerRadiusAll(16);
                    psb.ShadowColor = new Color(0f, 0f, 0f, 0.6f);
                    psb.ShadowSize = 16;
                    psb.ShadowOffset = new Vector2(0, 6);
                    pc.AddThemeStyleboxOverride("panel", psb);
                    
                    var fg = new Color(0.8f, 0.97f, 0.65f);
                    theme.SetColor("font_color", "Label", fg);
                    theme.SetColor("font_color", "Button", new Color(0.92f, 1f, 0.85f));
                    theme.SetColor("font_color", "CheckButton", new Color(0.86f, 0.98f, 0.72f));
                    theme.SetColor("font_color", "OptionButton", new Color(0.86f, 0.98f, 0.72f));
                    theme.SetColor("font_color", "TabContainer", fg);
                    theme.SetColor("font_color", "LineEdit", new Color(0.9f, 1f, 0.8f));
                    theme.SetColor("font_hover_color", "Button", new Color(1f, 1f, 0.9f));
                    theme.SetColor("font_pressed_color", "Button", new Color(0.8f, 1f, 0.6f));
                    
                    theme.SetStylebox("normal", "Button", MakeBtnBox(new Color(0.13f, 0.19f, 0.11f), new Color(0.3f, 0.52f, 0.24f)));
                    theme.SetStylebox("hover", "Button", MakeBtnBox(new Color(0.2f, 0.3f, 0.16f), new Color(0.4f, 0.65f, 0.3f)));
                    theme.SetStylebox("pressed", "Button", MakeBtnBox(new Color(0.09f, 0.13f, 0.08f), new Color(0.25f, 0.42f, 0.2f)));
                    theme.SetStylebox("focus", "Button", new StyleBoxEmpty());
                    
                    theme.SetStylebox("toggle_on", "CheckButton", MakeBtnBox(new Color(0.3f, 0.55f, 0.25f), new Color(0.5f, 0.85f, 0.4f)));
                    theme.SetStylebox("toggle_off", "CheckButton", MakeBtnBox(new Color(0.13f, 0.17f, 0.13f), new Color(0.3f, 0.35f, 0.28f)));
                    theme.SetStylebox("focus", "CheckButton", new StyleBoxEmpty());
                    
                    theme.SetStylebox("tab_selected", "TabContainer", MakeBtnBox(new Color(0.1f, 0.15f, 0.09f), new Color(0.35f, 0.6f, 0.28f)));
                    theme.SetStylebox("tab_unselected", "TabContainer", MakeBtnBox(new Color(0.06f, 0.09f, 0.06f), new Color(0.2f, 0.3f, 0.18f)));
                    
                    var tabPanel = new StyleBoxFlat();
                    tabPanel.BgColor = new Color(0.04f, 0.06f, 0.04f, 0.45f);
                    tabPanel.SetCornerRadiusAll(12);
                    theme.SetStylebox("panel", "TabContainer", tabPanel);
                    pc.Theme = theme;
                }
                catch { }

                
                try
                {
                    var targetPos = pc.Position;
                    pc.Position = new Vector2(targetPos.X, targetPos.Y - 240);
                    pc.Scale = new Vector2(0.6f, 0.6f);
                    pc.PivotOffset = new Vector2(pc.Size.X / 2f, 10);
                    var tw = pc.CreateTween();
                    tw.SetParallel(true);
                    tw.TweenProperty(pc, "position", targetPos, 0.3f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                    tw.TweenProperty(pc, "scale", Vector2.One, 0.32f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                }
                catch { }

                
                _pages.Clear(); _navButtons.Clear(); _pageIndex = 0; _pagesHost = null; _navBox = null;
                var rootBox = new VBoxContainer();
                rootBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                rootBox.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                rootBox.AddThemeConstantOverride("separation", 6);
                pc.AddChild(rootBox);

                
                var titleBar = new HBoxContainer();
                titleBar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                titleBar.AddThemeConstantOverride("separation", 8);
                rootBox.AddChild(titleBar);
                
                var logo = new TextureRect();
                logo.CustomMinimumSize = new Vector2(52, 52);
                logo.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                logo.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
                try
                {
                    var limg = Image.LoadFromFile("res://ModLogo.png");
                    if (limg != null)
                    {
                        var ltex = ImageTexture.CreateFromImage(limg);
                        logo.Texture = ltex;
                    }
                }
                catch { }
                titleBar.AddChild(logo);
                var titleLabel = new Label();
                titleLabel.Text = "杂交MOD 设置";
                titleLabel.VerticalAlignment = VerticalAlignment.Center;
                titleLabel.AddThemeFontSizeOverride("font_size", 16);
                titleLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.4f));
                titleBar.AddChild(titleLabel);
                
                var spacer = new Control();
                spacer.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                titleBar.AddChild(spacer);
                var closeBtn = new Button();
                closeBtn.Text = "✕";
                closeBtn.CustomMinimumSize = new Vector2(48, 48);
                closeBtn.Pressed += OnSettingsPressed;   
                titleBar.AddChild(closeBtn);

                
                var body = new HBoxContainer();
                body.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                body.AddThemeConstantOverride("separation", 0);
                rootBox.AddChild(body);

                
                var navScroll = new ScrollContainer();
                navScroll.CustomMinimumSize = new Vector2(94, 0);
                navScroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
                navScroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                navScroll.GuiInput += ev => OnScrollGuiInput(navScroll, ev);   
                body.AddChild(navScroll);
                _navScroll = navScroll;
                var nav = new VBoxContainer();
                nav.CustomMinimumSize = new Vector2(94, 0);
                nav.AddThemeConstantOverride("separation", 10);
                nav.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                navScroll.AddChild(nav);
                _navBox = nav;

                
                var pages = new Control();
                pages.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                pages.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                pages.ClipContents = true;   
                body.AddChild(pages);
                _pagesHost = pages;

                
                var vbAbout = MakePage("关于");
                vbAbout.AddChild(Section("快捷开关"));
                var chkNoFlicker = new CheckButton();
                chkNoFlicker.Text = "禁止闪屏";
                chkNoFlicker.ButtonPressed = ModSettings.NoFlicker;
                chkNoFlicker.Toggled += OnNoFlickerToggled;
                vbAbout.AddChild(chkNoFlicker);
                var chkGlove = new CheckButton();
                chkGlove.Text = "手套挪动";
                chkGlove.ButtonPressed = ModSettings.GloveMode;
                chkGlove.Toggled += OnGloveToggled;
                vbAbout.AddChild(chkGlove);
                vbAbout.AddChild(new HSeparator());
                
                var saveCfgBtn = new Button();
                saveCfgBtn.Text = "💾 保存当前配置";
                saveCfgBtn.Pressed += () =>
                {
                    ModSettings.Save();
                    ShowToastText("配置已保存");
                    Bootstrap.Log("ModUI: 已保存当前配置");
                };
                vbAbout.AddChild(saveCfgBtn);
                vbAbout.AddChild(Section("Mod 信息"));
                var info = new Label();
                info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                info.Text = GetAboutText();
                vbAbout.AddChild(info);
                
                var biliBtn = new Button();
                biliBtn.Text = "杂交MOD";
                biliBtn.Pressed += () => { try { Godot.OS.ShellOpen("https://www.bilibili.com/video/BV1Gx8g6cEyx"); } catch { } };
                vbAbout.AddChild(biliBtn);

                
                var vb = MakePage("文字");
                vb.AddChild(Section("文字效果"));
                var chk = new CheckButton();
                chk.Text = "启用彩色";
                chk.ButtonPressed = ModSettings.Enabled;
                chk.Toggled += OnToggled;
                vb.AddChild(chk);

                var spdLabel = new Label();
                spdLabel.Text = "渐变速度";
                vb.AddChild(spdLabel);
                var speedRow = new HBoxContainer();
                speedRow.AddThemeConstantOverride("separation", 12);
                vb.AddChild(speedRow);
                var speed = MakeSlider();
                speed.MinValue = 0.1; speed.MaxValue = 4.0; speed.Step = 0.1;
                speed.Value = ModSettings.Speed;
                speed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                speed.ValueChanged += OnSpeedChanged;
                speedRow.AddChild(speed);
                var speedVal = new Label();
                speedVal.Text = ModSettings.Speed.ToString("0.0");
                speedVal.AddThemeFontSizeOverride("font_size", 13);
                speedVal.CustomMinimumSize = new Vector2(48, 0);
                speed.ValueChanged += v => speedVal.Text = v.ToString("0.0");
                speedRow.AddChild(speedVal);

                var stLabel = new Label();
                stLabel.Text = "颜色风格";
                vb.AddChild(stLabel);
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 12);
                vb.AddChild(row);
                var b0 = new Button(); b0.Text = "彩虹"; b0.Pressed += OnStyle0; row.AddChild(b0);
                var b1 = new Button(); b1.Text = "红金"; b1.Pressed += OnStyle1; row.AddChild(b1);
                var b2 = new Button(); b2.Text = "蓝紫"; b2.Pressed += OnStyle2; row.AddChild(b2);
                var b3 = new Button(); b3.Text = "霓虹"; b3.Pressed += OnStyle3; row.AddChild(b3);
                var b4 = new Button(); b4.Text = "粉彩"; b4.Pressed += OnStyle4; row.AddChild(b4);
                var b5 = new Button(); b5.Text = "青绿"; b5.Pressed += OnStyle5; row.AddChild(b5);
                var b6 = new Button(); b6.Text = "纯白"; b6.Pressed += OnStyle6; row.AddChild(b6);
                var b7 = new Button(); b7.Text = "火焰"; b7.Pressed += OnStyle7; row.AddChild(b7);
                var b8 = new Button(); b8.Text = "薄荷"; b8.Pressed += OnStyle8; row.AddChild(b8);
                var b9 = new Button(); b9.Text = "樱花"; b9.Pressed += OnStyle9; row.AddChild(b9);
                var b10 = new Button(); b10.Text = "紫罗兰"; b10.Pressed += OnStyle10; row.AddChild(b10);
                var b11 = new Button(); b11.Text = "海洋"; b11.Pressed += OnStyle11; row.AddChild(b11);
                var b12 = new Button(); b12.Text = "日落"; b12.Pressed += OnStyle12; row.AddChild(b12);
                var b13 = new Button(); b13.Text = "极光"; b13.Pressed += OnStyle13; row.AddChild(b13);
                var b14 = new Button(); b14.Text = "森林"; b14.Pressed += OnStyle14; row.AddChild(b14);
                var b15 = new Button(); b15.Text = "柠檬"; b15.Pressed += OnStyle15; row.AddChild(b15);

                var chkBG = new CheckButton();
                chkBG.Text = "背景彩虹";
                chkBG.ButtonPressed = ModSettings.BGEnabled;
                chkBG.Toggled += OnBGToggled;
                vb.AddChild(chkBG);

                
                var vbGame = MakePage("游戏");
                vbGame.AddChild(Section("游戏修改"));
                var chkSun = new CheckButton();
                chkSun.Text = "无限阳光";
                chkSun.ButtonPressed = ModSettings.InfiniteSun;
                chkSun.Toggled += OnSunToggled;
                vbGame.AddChild(chkSun);
                
                vbGame.AddChild(Section("阳光数量"));
                var sunRow = new HBoxContainer();
                sunRow.AddThemeConstantOverride("separation", 8);
                vbGame.AddChild(sunRow);
                var sunVal = new Label();
                sunVal.Text = "当前: ?";
                sunVal.CustomMinimumSize = new Vector2(90, 0);
                sunVal.AddThemeFontSizeOverride("font_size", 15);
                sunRow.AddChild(sunVal);
                var sunR200 = new Button(); sunR200.Text = "-200";
                var sunR20 = new Button(); sunR20.Text = "-20";
                var sunP20 = new Button(); sunP20.Text = "+20";
                var sunP200 = new Button(); sunP200.Text = "+200";
                sunR200.Pressed += () => { long n = GameCheats.AddSun(-200); if (n >= 0) sunVal.Text = "当前: " + n; };
                sunR20.Pressed += () => { long n = GameCheats.AddSun(-20); if (n >= 0) sunVal.Text = "当前: " + n; };
                sunP20.Pressed += () => { long n = GameCheats.AddSun(20); if (n >= 0) sunVal.Text = "当前: " + n; };
                sunP200.Pressed += () => { long n = GameCheats.AddSun(200); if (n >= 0) sunVal.Text = "当前: " + n; };
                sunRow.AddChild(sunR200); sunRow.AddChild(sunR20); sunRow.AddChild(sunP20); sunRow.AddChild(sunP200);
                
                var sunEdit = new LineEdit();
                sunEdit.Text = "100";
                sunEdit.PlaceholderText = "输入阳光数";
                sunEdit.CustomMinimumSize = new Vector2(130, 0);
                sunEdit.AddThemeFontSizeOverride("font_size", 15);
                var sunSetBtn = new Button();
                sunSetBtn.Text = "设为";
                System.Action setSun = () =>
                {
                    if (long.TryParse(sunEdit.Text.Trim(), out var target))
                    {
                        long cur = GameCheats.GetSunCount();
                        if (cur < 0) cur = 0;
                        long n = GameCheats.AddSun(target - cur);
                        if (n >= 0) sunVal.Text = "当前: " + n;
                    }
                };
                sunSetBtn.Pressed += () => setSun();
                sunEdit.TextSubmitted += _ => setSun();
                var sunEditRow = new HBoxContainer();
                sunEditRow.AddThemeConstantOverride("separation", 6);
                sunEditRow.AddChild(sunEdit);
                sunEditRow.AddChild(sunSetBtn);
                vbGame.AddChild(sunEditRow);
                var chkCoin = new CheckButton();
                chkCoin.Text = "无限金币";
                chkCoin.ButtonPressed = ModSettings.InfiniteCoin;
                chkCoin.Toggled += OnCoinToggled;
                vbGame.AddChild(chkCoin);
                var chkNc = new CheckButton();
                chkNc.Text = "卡片无冷却";
                chkNc.ButtonPressed = ModSettings.NoCooldown;
                chkNc.Toggled += OnNcToggled;
                vbGame.AddChild(chkNc);
                AddSwitch(vbGame, "炮类无冷却", ModSettings.CannonNoCooldown, OnCannonToggled, "玉米加农炮等连发");
                AddSwitch(vbGame, "无视僵尸进家", ModSettings.IgnoreHouse, OnHouseToggled, "僵尸进家不失败");
                AddSwitch(vbGame, "无视警戒线", ModSettings.IgnoreWarningLine, OnWarnToggled, "僵尸碰到警戒线不失败");
                var chkPurple = new CheckButton();
                chkPurple.Text = "无视紫卡限制";
                chkPurple.ButtonPressed = ModSettings.IgnorePurple;
                chkPurple.Toggled += OnPurpleToggled;
                vbGame.AddChild(chkPurple);
                AddSwitch(vbGame, "全植物全图射程", ModSettings.PlantFullRange, on => { ModSettings.PlantFullRange = on; Bootstrap.Log("ModUI: 全图射程=" + on); }, "任何位置都能攻击全图");
                AddSwitch(vbGame, "无限水晶", ModSettings.CrystalInfinite, on => { ModSettings.CrystalInfinite = on; Bootstrap.Log("ModUI: 无限水晶=" + on); }, "在线关卡兑换货币 CrystalNum=10亿");
                AddSwitch(vbGame, "波次暂停", ModSettings.WavePaused, on => { ModSettings.WavePaused = on; Bootstrap.Log("ModUI: 波次暂停=" + on); }, "波次时间不推进");
                var fillBtn = new Button();
                fillBtn.Text = "刷全场";
                fillBtn.Pressed += () =>
                {
                    int p = GameCheats.SpawnAllField("plant");
                    int z = GameCheats.SpawnAllField("zombie");
                    int pr = GameCheats.SpawnAllField("prop");
                    int g = GameCheats.SpawnAllField("grave");
                    Bootstrap.Log("刷全场完成: 植物" + p + " 僵尸" + z + " 道具" + pr + " 墓碑" + g);
                };
                vbGame.AddChild(fillBtn);
                var netBtn = new Button();
                netBtn.Text = "联机面板（建房 / 加入 / 房主设置）";
                netBtn.Pressed += () => NetUI.Toggle();
                vbGame.AddChild(netBtn);
                var fillSelBtn = new Button();
                fillSelBtn.Text = "刷全场自选卡";
                fillSelBtn.Pressed += OnSpawnUI;
                vbGame.AddChild(fillSelBtn);
                
                AddSwitch(vbGame, "Boss不鞠躬", ModSettings.BossNoBow, on => { ModSettings.BossNoBow = on; Bootstrap.Log("ModUI: Boss不鞠躬=" + on); }, "Boss出场不鞠躬");
                AddSwitch(vbGame, "禁止投小鬼", ModSettings.NoThrowImp, on => { ModSettings.NoThrowImp = on; Bootstrap.Log("ModUI: 禁止投小鬼=" + on); }, "僵尸不投掷小鬼");
                AddSwitch(vbGame, "禁止出僵尸", ModSettings.NoZombieSpawn, on => { ModSettings.NoZombieSpawn = on; Bootstrap.Log("ModUI: 禁止出僵尸=" + on); }, "场上僵尸全部删除");
                AddSwitch(vbGame, "三倍种植", ModSettings.PlantTriple, on => { ModSettings.PlantTriple = on; Bootstrap.Log("ModUI: 三倍种植=" + on); }, "种一个，相邻两行也种");
                AddSwitch(vbGame, "所有关卡可选卡", ModSettings.CanChooseAll, on => { ModSettings.CanChooseAll = on; Bootstrap.Log("ModUI: 所有关卡可选卡=" + on); }, "任意关卡自由选卡");
                AddSwitch(vbGame, "强制种子雨", ModSettings.ForceRain, on => { ModSettings.ForceRain = on; Bootstrap.Log("ModUI: 强制种子雨=" + on); }, "任何关卡都掉植物卡");
                AddSwitch(vbGame, "强制迷雾", ModSettings.ForceFog, on => { ModSettings.ForceFog = on; Bootstrap.Log("ModUI: 强制迷雾=" + on); }, "任何关卡都开迷雾");
                AddSwitch(vbGame, "无视红线", ModSettings.IgnoreRedLine, on => { ModSettings.IgnoreRedLine = on; Bootstrap.Log("ModUI: 无视红线=" + on); }, "红线区也能种植物/僵尸");
                AddSwitch(vbGame, "铲子生成樱桃", ModSettings.ShovelCherry, on => { ModSettings.ShovelCherry = on; Bootstrap.Log("ModUI: 铲子生成樱桃=" + on); }, "铲植物时随机僵尸脚下生成樱桃");
                AddSwitch(vbGame, "三叶草吹飞僵尸", ModSettings.BloverClearAll, on => { ModSettings.BloverClearAll = on; Bootstrap.Log("ModUI: 三叶草吹飞=" + on); }, "种三叶草时吹飞场上所有僵尸");
                AddSwitch(vbGame, "成长植物秒熟", ModSettings.InstantGrow, on => { ModSettings.InstantGrow = on; Bootstrap.Log("ModUI: 成长植物秒熟=" + on); }, "阳光菇/小喷菇等成长计时拉满，直接到最大形态");
                
                AddSwitch(vbGame, "飞贼秒偷", ModSettings.BungiFastGrab, on => { ModSettings.BungiFastGrab = on; Bootstrap.Log("ModUI: 飞贼秒偷=" + on); }, "飞贼一出现立即偷走最近植物");
                AddSwitch(vbGame, "飞贼无视保护伞", ModSettings.BungiIgnoreUmbrella, on => { ModSettings.BungiIgnoreUmbrella = on; Bootstrap.Log("ModUI: 飞贼无视保护伞=" + on); }, "保护伞挡不住飞贼");
                AddSwitch(vbGame, "小丑秒炸", ModSettings.JackboxFastBomb, on => { ModSettings.JackboxFastBomb = on; Bootstrap.Log("ModUI: 小丑秒炸=" + on); }, "小丑瞬移到目标面前立即爆炸");
                AddSwitch(vbGame, "全场僵尸吸附鼠标", ModSettings.ZombiesFollowMouse, on => { ModSettings.ZombiesFollowMouse = on; Bootstrap.Log("ModUI: 僵尸吸附鼠标=" + on); }, "僵尸被拉向鼠标位置");
                AddSwitch(vbGame, "飞贼偷后生成小丑", ModSettings.BungiSpawnJackbox, on => { ModSettings.BungiSpawnJackbox = on; Bootstrap.Log("ModUI: 偷后生成小丑=" + on); }, "飞贼偷完原地生成快炸小丑");
                var btnGrabAll = new Button();
                btnGrabAll.Text = "全图生成飞贼";
                btnGrabAll.Pressed += () => { int b = GameCheats.SpawnBungiAllField(); Bootstrap.Log("ModUI: 全图生成飞贼 x" + b); };
                vbGame.AddChild(btnGrabAll);
                
                try
                {
                    var hbC = new HBoxContainer();
                    var l1 = new Label(); l1.Text = "炮类一次发射:"; l1.AddThemeFontSizeOverride("font_size", 14);
                    var bm = new Button(); bm.Text = "-";
                    var lv = new Label(); lv.Text = ModSettings.CannonMultiShot.ToString(); lv.AddThemeFontSizeOverride("font_size", 15); lv.CustomMinimumSize = new Vector2(30, 0); lv.HorizontalAlignment = HorizontalAlignment.Center;
                    var bp = new Button(); bp.Text = "+";
                    bm.Pressed += () => { ModSettings.CannonMultiShot = System.Math.Max(1, ModSettings.CannonMultiShot - 1); lv.Text = ModSettings.CannonMultiShot.ToString(); Bootstrap.Log("ModUI: 炮类发射数量=" + ModSettings.CannonMultiShot); };
                    bp.Pressed += () => { ModSettings.CannonMultiShot = System.Math.Min(10, ModSettings.CannonMultiShot + 1); lv.Text = ModSettings.CannonMultiShot.ToString(); Bootstrap.Log("ModUI: 炮类发射数量=" + ModSettings.CannonMultiShot); };
                    hbC.AddChild(l1); hbC.AddChild(bm); hbC.AddChild(lv); hbC.AddChild(bp);
                    vbGame.AddChild(hbC);
                }
                catch { }
                AddSwitch(vbGame, "卡价不涨价", ModSettings.NoCostRise, on => { ModSettings.NoCostRise = on; Bootstrap.Log("ModUI: 卡价不涨价=" + on); }, "金卡/重复购买不涨价");
                AddSwitch(vbGame, "零消费", ModSettings.ZeroCost, on => { ModSettings.ZeroCost = on; Bootstrap.Log("ModUI: 零消费=" + on); }, "所有卡牌免费");
                AddSwitch(vbGame, "性能模式", ModSettings.PerfMode, on => { ModSettings.PerfMode = on; Bootstrap.Log("ModUI: 性能模式=" + on); }, "降低渲染/遍历开销，卡顿时开");
                
                vbGame.AddChild(new Label { Text = "文字颜色模式" });
                var cmRow = new HBoxContainer();
                cmRow.AddThemeConstantOverride("separation", 12);
                vbGame.AddChild(cmRow);
                string[] cmLabels = { "彩虹律动", "纯白", "纯黑" };
                int cmCur = ModSettings.TextColorMode > 2 ? 0 : ModSettings.TextColorMode;
                for (int ci = 0; ci < 3; ci++)
                {
                    int captured = ci;
                    var cb = new Button();
                    cb.Text = cmLabels[ci];
                    cb.ToggleMode = true;
                    cb.ButtonPressed = (cmCur == ci);
                    cb.Pressed += () =>
                    {
                        ModSettings.TextColorMode = captured;
                        for (int k = 0; k < cmRow.GetChildCount(); k++)
                            if (cmRow.GetChild(k) is Button kb) kb.ButtonPressed = (k == captured);
                        Bootstrap.Log("ModUI: 文字颜色模式=" + ModSettings.TextColorMode);
                    };
                    cmRow.AddChild(cb);
                }
                var killBtn = new Button();
                killBtn.Text = "杀光当前僵尸";
                killBtn.Pressed += OnKillZombies;
                vbGame.AddChild(killBtn);
                var killPlantBtn = new Button();
                killPlantBtn.Text = "杀光当前植物";
                killPlantBtn.Pressed += OnKillPlants;
                vbGame.AddChild(killPlantBtn);
                var spawnBtn = new Button();
                spawnBtn.Text = "刷怪/刷卡选择栏";
                spawnBtn.Pressed += OnSpawnUI;
                vbGame.AddChild(spawnBtn);
                var winBtn = new Button();
                winBtn.Text = "立即胜利";
                winBtn.Pressed += OnInstantWin;
                vbGame.AddChild(winBtn);
                var allBtn = new Button();
                allBtn.Text = "一键通关全部";
                allBtn.Pressed += OnCompleteAll;
                vbGame.AddChild(allBtn);
                var dailyBtn = new Button();
                dailyBtn.Text = "一键通关每日挑战";
                dailyBtn.Pressed += OnCompleteDaily;
                vbGame.AddChild(dailyBtn);
                
                var modeRow = new HBoxContainer();
                modeRow.AddThemeConstantOverride("separation", 12);
                vbGame.AddChild(modeRow);
                string[] modes = { "Adventure", "Challenge", "MiniGame", "PuzzleGame", "Survival", "IZM2" };
                string[] modeNames = { "冒险", "挑战", "小游戏", "拼图", "生存", "IZM2" };
                for (int mi = 0; mi < modes.Length; mi++)
                {
                    var mb = new Button();
                    mb.Text = "通关" + modeNames[mi];
                    string m = modes[mi];
                    mb.Pressed += () => GameCheats.CompleteMode(m);
                    modeRow.AddChild(mb);
                }
                var shopBtn = new Button();
                shopBtn.Text = "商店全部物品";
                shopBtn.Pressed += OnShopAll;
                vbGame.AddChild(shopBtn);
                var fxRow = new HBoxContainer();
                fxRow.AddThemeConstantOverride("separation", 12);
                vbGame.AddChild(fxRow);
                var resetBrainBtn = new Button();
                resetBrainBtn.Text = "重置脑子";
                resetBrainBtn.Pressed += OnResetBrain;
                fxRow.AddChild(resetBrainBtn);
                var rainBtn = new Button(); rainBtn.Text = "下雨"; rainBtn.Pressed += () => GameCheats.ToggleScreenEffect("Rain", true); fxRow.AddChild(rainBtn);
                var cancelRainBtn = new Button(); cancelRainBtn.Text = "停雨"; cancelRainBtn.Pressed += () => GameCheats.ToggleScreenEffect("Rain", false); fxRow.AddChild(cancelRainBtn);
                var stormBtn = new Button(); stormBtn.Text = "风暴"; stormBtn.Pressed += () => GameCheats.ToggleScreenEffect("Storm", true); fxRow.AddChild(stormBtn);
                var cancelStormBtn = new Button(); cancelStormBtn.Text = "停风暴"; cancelStormBtn.Pressed += () => GameCheats.ToggleScreenEffect("Storm", false); fxRow.AddChild(cancelStormBtn);
                var skipBtn = new Button();
                skipBtn.Text = "跳过波次等待";
                skipBtn.Pressed += OnSkipWait;
                vbGame.AddChild(skipBtn);
                var finalBtn = new Button();
                finalBtn.Text = "跳到最终波";
                finalBtn.Pressed += OnSkipFinal;
                vbGame.AddChild(finalBtn);
                var unlockBtn = new Button();
                unlockBtn.Text = "解锁全部功能";
                unlockBtn.Pressed += OnUnlockAll;
                vbGame.AddChild(unlockBtn);
                var mowerBtn = new Button();
                mowerBtn.Text = "一键启动小推车";
                mowerBtn.Pressed += OnLaunchMowers;
                vbGame.AddChild(mowerBtn);
                var restoreMowerBtn = new Button();
                restoreMowerBtn.Text = "恢复小推车";
                restoreMowerBtn.Pressed += OnRestoreMowers;
                vbGame.AddChild(restoreMowerBtn);

                vbGame.AddChild(new HSeparator());
                vbGame.AddChild(Section("生成货币"));
                vbGame.AddChild(new Label { Text = "数量" });
                var curNumRow = new HBoxContainer();
                curNumRow.AddThemeConstantOverride("separation", 12);
                vbGame.AddChild(curNumRow);
                var curNum = MakeSlider();
                curNum.MinValue = 1; curNum.MaxValue = 100; curNum.Step = 1;
                curNum.Value = _currencyNum;
                curNum.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                curNum.ValueChanged += OnCurNumChanged;
                curNumRow.AddChild(curNum);
                var curNumVal = new Label();
                curNumVal.Text = _currencyNum.ToString();
                curNumVal.AddThemeFontSizeOverride("font_size", 13);
                curNumVal.CustomMinimumSize = new Vector2(48, 0);
                curNum.ValueChanged += v => curNumVal.Text = ((int)v).ToString();
                curNumRow.AddChild(curNumVal);
                var curRow = new HBoxContainer();
                curRow.AddThemeConstantOverride("separation", 12);
                vbGame.AddChild(curRow);
                var bYB = new Button(); bYB.Text = "银币"; bYB.Pressed += OnCurYB; curRow.AddChild(bYB);
                var bCoin = new Button(); bCoin.Text = "金币"; bCoin.Pressed += OnCurCoin; curRow.AddChild(bCoin);
                var bGold = new Button(); bGold.Text = "钻石"; bGold.Pressed += OnCurGold; curRow.AddChild(bGold);
                var bBag = new Button(); bBag.Text = "钱袋"; bBag.Pressed += OnCurBag; curRow.AddChild(bBag);
                var bCup = new Button(); bCup.Text = "奖杯"; bCup.Pressed += OnCurCup; curRow.AddChild(bCup);

                var almanacBtn = new CheckButton();
                almanacBtn.Text = "图鉴全解";
                almanacBtn.ButtonPressed = ModSettings.AlmanacAll;
                almanacBtn.Toggled += OnAlmanacToggled;
                vbGame.AddChild(almanacBtn);

                var consoleBtn = new CheckButton();
                consoleBtn.Text = "游戏控制台（原生作弊）";
                consoleBtn.ButtonPressed = ModSettings.ConsoleEnabled;
                consoleBtn.Toggled += OnConsoleToggled;
                vbGame.AddChild(consoleBtn);

                var openConsoleBtn = new Button();
                openConsoleBtn.Text = "打开控制台";
                openConsoleBtn.Pressed += () => GameCheats.OpenConsolePanel();
                vbGame.AddChild(openConsoleBtn);

                var gsLabel = new Label();
                gsLabel.Text = "游戏速度";
                vbGame.AddChild(gsLabel);
                var gsRow = new HBoxContainer();
                gsRow.AddThemeConstantOverride("separation", 12);
                vbGame.AddChild(gsRow);
                
                
                
                bool gsLocked = CheatPolicy.IsLockedForUi;
                var gs = MakeSlider();
                gs.MinValue = 0.5; gs.MaxValue = 20.0; gs.Step = 0.5;
                gs.Value = gsLocked ? 1.0 : ModSettings.GameSpeed;
                gs.Editable = !gsLocked;
                gs.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                gs.ValueChanged += OnGameSpeedChanged;
                gsRow.AddChild(gs);
                var gsVal = new Label();
                gsVal.Text = gsLocked ? "锁定" : ModSettings.GameSpeed.ToString("0.0");
                gsVal.AddThemeFontSizeOverride("font_size", 13);
                gsVal.CustomMinimumSize = new Vector2(48, 0);
                gs.ValueChanged += v => gsVal.Text = v.ToString("0.0") + "x";
                gsRow.AddChild(gsVal);
                if (gsLocked)
                {
                    var gsHint = new Label();
                    gsHint.Text = "联机中已禁用加速（避免同步失败）";
                    gsHint.AddThemeFontSizeOverride("font_size", 12);
                    gsHint.Modulate = new Color(0.75f, 0.82f, 0.88f);
                    vbGame.AddChild(gsHint);
                }

                
                var vbEsp = MakePage("透视");
                vbEsp.AddChild(Section("透视 / 大小"));
                var chkESP = new CheckButton();
                chkESP.Text = "开启透视框";
                chkESP.ButtonPressed = ModSettings.ESPEnabled;
                chkESP.Toggled += OnESPToggled;
                vbEsp.AddChild(chkESP);
                var chkESPZ = new CheckButton();
                chkESPZ.Text = "僵尸透视";
                chkESPZ.ButtonPressed = ModSettings.ESPZombie;
                chkESPZ.Toggled += OnESPZToggled;
                vbEsp.AddChild(chkESPZ);
                var chkESPP = new CheckButton();
                chkESPP.Text = "植物透视";
                chkESPP.ButtonPressed = ModSettings.ESPPlant;
                chkESPP.Toggled += OnESPPToggled;
                vbEsp.AddChild(chkESPP);
                var chkVase = new CheckButton();
                chkVase.Text = "透视罐子";
                chkVase.ButtonPressed = ModSettings.VaseESP;
                chkVase.Toggled += OnVaseToggled;
                vbEsp.AddChild(chkVase);
                var chkFog = new CheckButton();
                chkFog.Text = "迷雾透视";
                chkFog.ButtonPressed = ModSettings.FogESP;
                chkFog.Toggled += OnFogToggled;
                vbEsp.AddChild(chkFog);

                var zsLabel = new Label();
                zsLabel.Text = "僵尸大小";
                vbEsp.AddChild(zsLabel);
                var zsRow = new HBoxContainer();
                zsRow.AddThemeConstantOverride("separation", 12);
                vbEsp.AddChild(zsRow);
                var zs = MakeSlider();
                zs.MinValue = 0.5; zs.MaxValue = 3.0; zs.Step = 0.1;
                zs.Value = ModSettings.ZombieScale;
                zs.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                zs.ValueChanged += OnZombieScaleChanged;
                zsRow.AddChild(zs);
                var zsVal = new Label();
                zsVal.Text = ModSettings.ZombieScale.ToString("0.0");
                zsVal.AddThemeFontSizeOverride("font_size", 13);
                zsVal.CustomMinimumSize = new Vector2(48, 0);
                zs.ValueChanged += v => zsVal.Text = v.ToString("0.0") + "x";
                zsRow.AddChild(zsVal);

                var psLabel = new Label();
                psLabel.Text = "植物大小";
                vbEsp.AddChild(psLabel);
                var psRow = new HBoxContainer();
                psRow.AddThemeConstantOverride("separation", 12);
                vbEsp.AddChild(psRow);
                var ps = MakeSlider();
                ps.MinValue = 0.5; ps.MaxValue = 3.0; ps.Step = 0.1;
                ps.Value = ModSettings.PlantScale;
                ps.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                ps.ValueChanged += OnPlantScaleChanged;
                psRow.AddChild(ps);
                var psVal = new Label();
                psVal.Text = ModSettings.PlantScale.ToString("0.0");
                psVal.AddThemeFontSizeOverride("font_size", 13);
                psVal.CustomMinimumSize = new Vector2(48, 0);
                ps.ValueChanged += v => psVal.Text = v.ToString("0.0") + "x";
                psRow.AddChild(psVal);

                
                var vbCombat = MakePage("战斗");
                
                vbCombat.AddChild(Section("常用"));
                AddSwitch(vbCombat, "无限阳光", ModSettings.InfiniteSun, OnSunToggled, "阳光不减少，随意种");
                AddSwitch(vbCombat, "无限金币", ModSettings.InfiniteCoin, OnCoinToggled, "金币不减少，随便买");
                AddSwitch(vbCombat, "卡片无冷却", ModSettings.NoCooldown, OnNcToggled, "卡牌秒放，不用等");
                AddSwitch(vbCombat, "植物无敌", ModSettings.PlantInvincible, OnPInvToggled, "植物不受伤");
                AddSwitch(vbCombat, "僵尸无敌", ModSettings.ZombieInvincible, OnZInvToggled, "僵尸不受伤");
                AddSwitch(vbCombat, "自动开火", ModSettings.PlantAutoFire, on => { ModSettings.PlantAutoFire = on; Bootstrap.Log("ModUI: 自动开火=" + on); }, "全图植物自动打僵尸");
                AddSwitch(vbCombat, "子弹追踪", ModSettings.BulletTrack, OnTrackToggled, "子弹自动追僵尸");
                AddSwitch(vbCombat, "随机子弹", ModSettings.BulletRandom, on => { ModSettings.BulletRandom = on; if (!on) GameCheats.StopAllTracking(); Bootstrap.Log("ModUI: 随机子弹=" + on); }, "子弹随机变种类");
                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("种植"));
                var chkOv = new CheckButton();
                chkOv.Text = "植物重叠种植";
                chkOv.ButtonPressed = ModSettings.PlantOverlap;
                chkOv.Toggled += OnOverlapToggled;
                vbCombat.AddChild(chkOv);
                var chkTer = new CheckButton();
                chkTer.Text = "无视地形";
                chkTer.ButtonPressed = ModSettings.IgnoreTerrain;
                chkTer.Toggled += OnTerrainToggled;
                vbCombat.AddChild(chkTer);
                var chkChomp = new CheckButton();
                chkChomp.Text = "大嘴花秒吞咽";
                chkChomp.ButtonPressed = ModSettings.ChomperFastSwallow;
                chkChomp.Toggled += on => { ModSettings.ChomperFastSwallow = on; Bootstrap.Log("ModUI: 大嘴花秒吞咽=" + on); };
                vbCombat.AddChild(chkChomp);

                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("攻速"));
                vbCombat.AddChild(new Label { Text = "植物攻速" });
                var pasRow = new HBoxContainer();
                pasRow.AddThemeConstantOverride("separation", 12);
                vbCombat.AddChild(pasRow);
                var pas = MakeSlider();
                pas.MinValue = 1.0; pas.MaxValue = 1000.0; pas.Step = 0.5;
                pas.Value = ModSettings.PlantAttackSpeed;
                pas.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                pas.ValueChanged += OnPlantASChanged;
                pasRow.AddChild(pas);
                var pasVal = new Label();
                pasVal.Text = ModSettings.PlantAttackSpeed.ToString("0.0");
                pasVal.AddThemeFontSizeOverride("font_size", 13);
                pasVal.CustomMinimumSize = new Vector2(48, 0);
                pas.ValueChanged += v => pasVal.Text = v.ToString("0.0") + "x";
                pasRow.AddChild(pasVal);
                vbCombat.AddChild(new Label { Text = "僵尸攻速" });
                var zasRow = new HBoxContainer();
                zasRow.AddThemeConstantOverride("separation", 12);
                vbCombat.AddChild(zasRow);
                var zas = MakeSlider();
                zas.MinValue = 1.0; zas.MaxValue = 1000.0; zas.Step = 0.5;
                zas.Value = ModSettings.ZombieAttackSpeed;
                zas.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                zas.ValueChanged += OnZombieASChanged;
                zasRow.AddChild(zas);
                var zasVal = new Label();
                zasVal.Text = ModSettings.ZombieAttackSpeed.ToString("0.0");
                zasVal.AddThemeFontSizeOverride("font_size", 13);
                zasVal.CustomMinimumSize = new Vector2(48, 0);
                zas.ValueChanged += v => zasVal.Text = v.ToString("0.0") + "x";
                zasRow.AddChild(zasVal);
                vbCombat.AddChild(new Label { Text = "刷怪倍数" });
                var smRow = new HBoxContainer();
                smRow.AddThemeConstantOverride("separation", 12);
                vbCombat.AddChild(smRow);
                var sm = MakeSlider();
                sm.MinValue = 1; sm.MaxValue = 10; sm.Step = 1;
                sm.Value = ModSettings.SpawnMultiplier;
                sm.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                sm.ValueChanged += OnSpawnMultChanged;
                smRow.AddChild(sm);
                var smVal = new Label();
                smVal.Text = ModSettings.SpawnMultiplier.ToString() + "x";
                smVal.AddThemeFontSizeOverride("font_size", 13);
                smVal.CustomMinimumSize = new Vector2(48, 0);
                sm.ValueChanged += v => smVal.Text = ((int)v).ToString() + "x";
                smRow.AddChild(smVal);

                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("血量 / 无敌"));
                vbCombat.AddChild(new Label { Text = "植物血量倍率（1~100）" });
                var phpRow = new HBoxContainer();
                phpRow.AddThemeConstantOverride("separation", 12);
                vbCombat.AddChild(phpRow);
                var php = MakeSlider();
                php.MinValue = 1.0; php.MaxValue = 100.0; php.Step = 1.0;
                php.Value = ModSettings.PlantHP;
                php.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                php.ValueChanged += OnPlantHPChanged;
                phpRow.AddChild(php);
                var phpVal = new Label();
                phpVal.Text = ModSettings.PlantHP.ToString("0.0");
                phpVal.AddThemeFontSizeOverride("font_size", 13);
                phpVal.CustomMinimumSize = new Vector2(48, 0);
                php.ValueChanged += v => phpVal.Text = v.ToString("0.0") + "x";
                phpRow.AddChild(phpVal);
                vbCombat.AddChild(new Label { Text = "僵尸血量倍率（1~100）" });
                var zhpRow = new HBoxContainer();
                zhpRow.AddThemeConstantOverride("separation", 12);
                vbCombat.AddChild(zhpRow);
                var zhp = MakeSlider();
                zhp.MinValue = 1.0; zhp.MaxValue = 100.0; zhp.Step = 1.0;
                zhp.Value = ModSettings.ZombieHP;
                zhp.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                zhp.ValueChanged += OnZombieHPChanged;
                zhpRow.AddChild(zhp);
                var zhpVal = new Label();
                zhpVal.Text = ModSettings.ZombieHP.ToString("0.0");
                zhpVal.AddThemeFontSizeOverride("font_size", 13);
                zhpVal.CustomMinimumSize = new Vector2(48, 0);
                zhp.ValueChanged += v => zhpVal.Text = v.ToString("0.0") + "x";
                zhpRow.AddChild(zhpVal);
                var chkPInv = new CheckButton();
                chkPInv.Text = "植物无敌";
                chkPInv.ButtonPressed = ModSettings.PlantInvincible;
                chkPInv.Toggled += OnPInvToggled;
                vbCombat.AddChild(chkPInv);
                var chkZInv = new CheckButton();
                chkZInv.Text = "僵尸无敌";
                chkZInv.ButtonPressed = ModSettings.ZombieInvincible;
                chkZInv.Toggled += OnZInvToggled;
                vbCombat.AddChild(chkZInv);

                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("禁止行动"));
                var chkPNoAtk = new CheckButton();
                chkPNoAtk.Text = "植物无法攻击";
                chkPNoAtk.ButtonPressed = ModSettings.PlantNoAttack;
                chkPNoAtk.Toggled += OnPNoAttackToggled;
                vbCombat.AddChild(chkPNoAtk);
                var chkZNoAtk = new CheckButton();
                chkZNoAtk.Text = "僵尸无法攻击";
                chkZNoAtk.ButtonPressed = ModSettings.ZombieNoAttack;
                chkZNoAtk.Toggled += OnZNoAttackToggled;
                vbCombat.AddChild(chkZNoAtk);
                var chkZNoMove = new CheckButton();
                chkZNoMove.Text = "僵尸无法移动";
                chkZNoMove.ButtonPressed = ModSettings.ZombieNoMove;
                chkZNoMove.Toggled += OnZNoMoveToggled;
                vbCombat.AddChild(chkZNoMove);
                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("魅惑"));
                var btnCharmP = new Button();
                btnCharmP.Text = "魅惑所有植物";
                btnCharmP.Pressed += OnCharmPlants;
                vbCombat.AddChild(btnCharmP);
                var btnCharmZ = new Button();
                btnCharmZ.Text = "魅惑所有僵尸";
                btnCharmZ.Pressed += OnCharmZombies;
                vbCombat.AddChild(btnCharmZ);
                var chkCharmZ = new CheckButton();
                chkCharmZ.Text = "魅惑僵尸";
                chkCharmZ.ButtonPressed = ModSettings.CharmZombie;
                chkCharmZ.Toggled += on => { ModSettings.CharmZombie = on; Bootstrap.Log("ModUI: 魅惑僵尸(持续)=" + on); };
                vbCombat.AddChild(chkCharmZ);
                var btnUncharm = new Button();
                btnUncharm.Text = "还原全部魅惑";
                btnUncharm.Pressed += OnUncharmAll;
                vbCombat.AddChild(btnUncharm);

                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("其他"));
                var clearLockBtn = new Button();
                clearLockBtn.Text = "清除锁定卡牌";
                clearLockBtn.Pressed += () =>
                {
                    var tree = _uiLayer != null && GodotObject.IsInstanceValid(_uiLayer) ? _uiLayer.GetTree() : null;
                    var root = tree != null ? tree.Root : null;
                    if (root != null) GameCheats.ForceUnlockPackets(root);
                    ShowToastText("已清除卡牌锁定");
                };
                vbCombat.AddChild(clearLockBtn);
                var clearBankBtn = new Button();
                clearBankBtn.Text = "清空卡槽";
                clearBankBtn.Pressed += () =>
                {
                    var tree = _uiLayer != null && GodotObject.IsInstanceValid(_uiLayer) ? _uiLayer.GetTree() : null;
                    var root = tree != null ? tree.Root : null;
                    if (root != null) GameCheats.ClearSeedBankAll(root);
                };
                vbCombat.AddChild(clearBankBtn);
                var chkAutoFire = new CheckButton();
                chkAutoFire.Text = "自动开火";
                chkAutoFire.ButtonPressed = ModSettings.PlantAutoFire;
                chkAutoFire.Toggled += on => { ModSettings.PlantAutoFire = on; Bootstrap.Log("ModUI: 自动开火=" + on); };
                vbCombat.AddChild(chkAutoFire);
                
                var chkTrack = new CheckButton();
                chkTrack.Text = "子弹追踪";
                chkTrack.ButtonPressed = ModSettings.BulletTrack;
                chkTrack.Toggled += OnTrackToggled;
                vbCombat.AddChild(chkTrack);
                var chkMouse = new CheckButton();
                chkMouse.Text = "子弹跟随鼠标";
                chkMouse.ButtonPressed = ModSettings.BulletFollowMouse;
                chkMouse.Toggled += on => { ModSettings.BulletFollowMouse = on; if (!on) GameCheats.StopAllTracking(); Bootstrap.Log("ModUI: 子弹跟随鼠标=" + on); };
                vbCombat.AddChild(chkMouse);
                var chkBulletRnd = new CheckButton();
                chkBulletRnd.Text = "随机子弹";
                chkBulletRnd.ButtonPressed = ModSettings.BulletRandom;
                chkBulletRnd.Toggled += on => { ModSettings.BulletRandom = on; if (!on) GameCheats.StopAllTracking(); Bootstrap.Log("ModUI: 随机子弹=" + on); };
                vbCombat.AddChild(chkBulletRnd);
                
                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("子弹类型修改"));
                var btLabel = new Label();
                btLabel.Text = "把植物子弹改成：";
                vbCombat.AddChild(btLabel);
                var btRow = new HFlowContainer();
                btRow.AddThemeConstantOverride("h_separation", 12);
                btRow.AddThemeConstantOverride("v_separation", 12);
                vbCombat.AddChild(btRow);
                
                var btOff = new Button();
                btOff.Text = "关闭";
                btOff.ToggleMode = true;
                btOff.ButtonPressed = (ModSettings.BulletType.Length == 0);
                btOff.Pressed += () =>
                {
                    ModSettings.BulletType = "";
                    for (int k = 0; k < btRow.GetChildCount(); k++)
                        if (btRow.GetChild(k) is Button kb) kb.ButtonPressed = (k == 0);
                    Bootstrap.Log("ModUI: 自定义子弹类型=关闭");
                };
                btRow.AddChild(btOff);
                string[] bkeys = GameCheats.GetProjectileKeys();
                if (bkeys.Length == 0)
                    btLabel.Text = "子弹列表为空：请进入战斗场景后重开面板自动加载";
                for (int i = 0; i < bkeys.Length; i++)
                {
                    string key = bkeys[i];
                    var b = new Button();
                    b.Text = GameCheats.TranslateBulletName(key);
                    b.ToggleMode = true;
                    b.ButtonPressed = (key == ModSettings.BulletType);
                    b.Pressed += () =>
                    {
                        ModSettings.BulletType = key;
                        string curName = GameCheats.TranslateBulletName(key);
                        for (int k = 0; k < btRow.GetChildCount(); k++)
                            if (btRow.GetChild(k) is Button kb) kb.ButtonPressed = (kb.Text == "关闭" ? key.Length == 0 : kb.Text == curName);
                        Bootstrap.Log("ModUI: 自定义子弹类型=" + ModSettings.BulletType);
                    };
                    btRow.AddChild(b);
                }
                var chkCol = new CheckButton();
                chkCol.Text = "种一个出一列";
                chkCol.ButtonPressed = ModSettings.PlantColumn;
                chkCol.Toggled += OnColumnToggled;
                vbCombat.AddChild(chkCol);
                var chkNoSleep = new CheckButton();
                chkNoSleep.Text = "蘑菇白天不睡";
                chkNoSleep.ButtonPressed = ModSettings.NoSleep;
                chkNoSleep.Toggled += OnNoSleepToggled;
                vbCombat.AddChild(chkNoSleep);
                var chkConv = new CheckButton();
                chkConv.Text = "传送带加速送卡";
                chkConv.ButtonPressed = ModSettings.ConveyorFast;
                chkConv.Toggled += OnConveyorToggled;
                vbCombat.AddChild(chkConv);
                var chkRain = new CheckButton();
                chkRain.Text = "种子雨加速掉落";
                chkRain.ButtonPressed = ModSettings.RainFast;
                chkRain.Toggled += OnRainToggled;
                vbCombat.AddChild(chkRain);
                var chkCrater = new CheckButton();
                chkCrater.Text = "清除弹坑";
                chkCrater.ButtonPressed = ModSettings.ClearCrater;
                chkCrater.Toggled += OnCraterToggled;
                vbCombat.AddChild(chkCrater);
                var chkVaseRandom = new CheckButton();
                chkVaseRandom.Text = "罐子内物品随机";
                chkVaseRandom.ButtonPressed = ModSettings.VaseRandom;
                chkVaseRandom.Toggled += OnVaseRandomToggled;
                vbCombat.AddChild(chkVaseRandom);
                var chkSbRandom = new CheckButton();
                chkSbRandom.Text = "卡槽卡牌随机";
                chkSbRandom.ButtonPressed = ModSettings.SeedBankRandom;
                chkSbRandom.Toggled += OnSbRandomToggled;
                vbCombat.AddChild(chkSbRandom);
                var chkSbZombie = new CheckButton();
                chkSbZombie.Text = "卡槽随机成僵尸卡";
                chkSbZombie.ButtonPressed = ModSettings.SeedBankRandomZombie;
                chkSbZombie.Toggled += on => { ModSettings.SeedBankRandomZombie = on; Bootstrap.Log("ModUI: 卡槽随机成僵尸=" + on); };
                vbCombat.AddChild(chkSbZombie);
                var chkSbFrame = new CheckButton();
                chkSbFrame.Text = "卡槽1帧1刷";
                chkSbFrame.ButtonPressed = ModSettings.SeedBankEveryFrame;
                chkSbFrame.Toggled += on => { ModSettings.SeedBankEveryFrame = on; Bootstrap.Log("ModUI: 卡槽1帧1刷=" + on); };
                vbCombat.AddChild(chkSbFrame);

                
                vbCombat.AddChild(new HSeparator());
                vbCombat.AddChild(Section("刷出物篡改"));
                var trickTip = new Label();
                trickTip.Text = "把 老虎机盲盒 / 种子雨 / 传送带 自动刷出的卡，换成你指定的植物/僵尸。\n目标卡池=植物/僵尸卡 id（逗号分隔），如：PlantPeaShooterSingle,PlantSnowPea";
                trickTip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                trickTip.AddThemeFontSizeOverride("font_size", 12);
                vbCombat.AddChild(trickTip);
                AddSwitch(vbCombat, "篡改总开关", ModSettings.TrickEnabled, on => { ModSettings.TrickEnabled = on; Bootstrap.Log("ModUI: 篡改总开关=" + on); }, "下面三类自动刷出内容改为目标池");
                AddSwitch(vbCombat, "篡改礼盒盲盒", ModSettings.TrickBox, on => { ModSettings.TrickBox = on; Bootstrap.Log("ModUI: 篡改礼盒盲盒=" + on); }, "礼盒/抽奖盒开出 = 目标池（含僵尸）");
                AddSwitch(vbCombat, "篡改种子雨", ModSettings.TrickRain, on => { ModSettings.TrickRain = on; Bootstrap.Log("ModUI: 篡改种子雨=" + on); }, "掉落卡 = 目标池（掉阳光型不适用）");
                AddSwitch(vbCombat, "篡改传送带", ModSettings.TrickConveyor, on => { ModSettings.TrickConveyor = on; Bootstrap.Log("ModUI: 篡改传送带=" + on); }, "传送带送的卡 = 目标池");
                AddSwitch(vbCombat, "固定第1张卡", ModSettings.TrickFixedOnly, on => { ModSettings.TrickFixedOnly = on; Bootstrap.Log("ModUI: 固定第1张=" + on); }, "目标池多张时只固定出第一张");
                var tpLabel = new Label();
                tpLabel.Text = "目标卡池（卡id，逗号分隔）";
                tpLabel.AddThemeFontSizeOverride("font_size", 13);
                vbCombat.AddChild(tpLabel);
                _trickPoolEdit = new LineEdit();
                _trickPoolEdit.Text = ModSettings.TrickPool;
                _trickPoolEdit.PlaceholderText = "如：PlantPeaShooterSingle,PlantWallnut";
                vbCombat.AddChild(_trickPoolEdit);
                var saveTp = new Button();
                saveTp.Text = "保存目标卡池";
                saveTp.Pressed += () => { ModSettings.TrickPool = _trickPoolEdit.Text.Trim(); ModSettings.Save(); ShowToastText("目标卡池已保存"); };
                vbCombat.AddChild(saveTp);

                
                var vbBoard = MakePage("布阵");
                vbBoard.AddChild(Section("布阵器"));
                var bdTip = new Label();
                bdTip.Text = "把整个战场存成快照（与电脑版同一格式，文件可互导）。\n关卡内点「加载」直接铺开；主菜单点「加载」自动进同一关。";
                bdTip.AddThemeFontSizeOverride("font_size", 12);
                vbBoard.AddChild(bdTip);

                var bdNameEdit = new LineEdit();
                bdNameEdit.PlaceholderText = "阵型名字（留空 = 按时间自动命名）";
                bdNameEdit.AddThemeFontSizeOverride("font_size", 15);
                vbBoard.AddChild(bdNameEdit);

                
                string[,] bdDefs = {
                    { "map", "地图" }, { "plant", "植物" }, { "plantst", "植状态" }, { "zombie", "僵尸" },
                    { "zombiest", "僵状态" }, { "sun", "阳光" }, { "wave", "波次" }, { "mower", "推车" },
                };
                var bdChecks = new System.Collections.Generic.Dictionary<string, CheckButton>();
                var bdGrid = new GridContainer();
                bdGrid.Columns = 4;
                bdGrid.AddThemeConstantOverride("h_separation", 6);
                bdGrid.AddThemeConstantOverride("v_separation", 2);
                vbBoard.AddChild(bdGrid);
                for (int bi = 0; bi < bdDefs.GetLength(0); bi++)
                {
                    var cb = new CheckButton();
                    cb.Text = bdDefs[bi, 1];
                    cb.ButtonPressed = true;
                    cb.AddThemeFontSizeOverride("font_size", 12);
                    bdChecks[bdDefs[bi, 0]] = cb;
                    bdGrid.AddChild(cb);
                }

                System.Func<string> bdParts = () =>
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var kv in bdChecks)
                    {
                        if (!kv.Value.ButtonPressed) continue;
                        if (sb.Length > 0) sb.Append(',');
                        sb.Append(kv.Key);
                    }
                    return sb.ToString();
                };

                var bdList = new VBoxContainer();
                bdList.AddThemeConstantOverride("separation", 4);
                vbBoard.AddChild(bdList);

                var bdStatus = new Label();
                bdStatus.Text = "就绪。保存 / 加载结果会显示在这里。";
                bdStatus.AddThemeFontSizeOverride("font_size", 12);
                bdStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                vbBoard.AddChild(bdStatus);

                System.Action refreshBd = null;
                refreshBd = () =>
                {
                    foreach (var ch in bdList.GetChildren()) { if (ch is Node cn) cn.QueueFree(); }
                    var parsed = Godot.Json.ParseString(GameCheats.BoardListJson());
                    if (parsed.VariantType != Variant.Type.Array)
                    {
                        var bad = new Label();
                        bad.Text = "（读不到阵型列表）";
                        bad.AddThemeFontSizeOverride("font_size", 12);
                        bdList.AddChild(bad);
                        return;
                    }
                    var arr = parsed.AsGodotArray();
                    if (arr.Count == 0)
                    {
                        var none = new Label();
                        none.Text = "（还没有保存过阵型）";
                        none.AddThemeFontSizeOverride("font_size", 12);
                        bdList.AddChild(none);
                        return;
                    }
                    foreach (var item in arr)
                    {
                        if (item.VariantType != Variant.Type.Dictionary) continue;
                        var d = item.AsGodotDictionary();
                        var file = d.ContainsKey("file") ? d["file"].AsString() : "";
                        if (string.IsNullOrEmpty(file)) continue;
                        var nm = d.ContainsKey("name") ? d["name"].AsString() : "";
                        if (string.IsNullOrEmpty(nm)) nm = file;
                        var row = new HBoxContainer();
                        row.AddThemeConstantOverride("separation", 6);
                        var lab = new Label();
                        lab.Text = nm + "\n植物 " + (d.ContainsKey("plants") ? d["plants"].AsInt32() : 0)
                                 + " · 僵尸 " + (d.ContainsKey("zombies") ? d["zombies"].AsInt32() : 0)
                                 + " · " + (d.ContainsKey("time") ? d["time"].AsString() : "");
                        lab.AddThemeFontSizeOverride("font_size", 12);
                        lab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                        row.AddChild(lab);
                        var f = file;
                        var bLoad = new Button(); bLoad.Text = "加载";
                        bLoad.Pressed += () => { ShowToastText(GameCheats.BoardLoadUi(f, bdParts())); refreshBd(); };
                        row.AddChild(bLoad);
                        var bDel = new Button(); bDel.Text = "删除";
                        bDel.Pressed += () => { ShowToastText(GameCheats.BoardDelete(f)); refreshBd(); };
                        row.AddChild(bDel);
                        bdList.AddChild(row);
                    }
                };

                var bdSave = new Button();
                bdSave.Text = "保存当前战场";
                bdSave.Pressed += () =>
                {
                    var r = GameCheats.BoardSaveUi(bdNameEdit.Text.Trim(), bdParts());
                    bdStatus.Text = r;
                    ShowToastText(r);
                    refreshBd();
                };
                vbBoard.AddChild(bdSave);

                var bdRefresh = new Button();
                bdRefresh.Text = "刷新列表";
                bdRefresh.Pressed += () => { refreshBd(); bdStatus.Text = "已刷新"; };
                vbBoard.AddChild(bdRefresh);
                refreshBd();

                
                var vbFun = MakePage("趣味");
                vbFun.AddChild(Section("趣味"));
                var chkFun = new CheckButton();
                chkFun.Text = "趣味弹幕";
                chkFun.ButtonPressed = ModSettings.FunEnabled;
                chkFun.Toggled += OnFunToggled;
                vbFun.AddChild(chkFun);
                var chkZC = new CheckButton();
                chkZC.Text = "僵尸变色";
                chkZC.ButtonPressed = ModSettings.ZombieColor;
                chkZC.Toggled += OnZombieColorToggled;
                vbFun.AddChild(chkZC);
                var chkZD = new CheckButton();
                chkZD.Text = "僵尸跳舞";
                chkZD.ButtonPressed = ModSettings.ZombieDance;
                chkZD.Toggled += OnZombieDanceToggled;
                vbFun.AddChild(chkZD);
                AddSwitch(vbFun, "Q弹模式", ModSettings.PlantSquash, OnSquashToggled, "植物有节奏压扁/拉扁");
                AddSwitch(vbFun, "果冻模式", ModSettings.JellyMode, on => { ModSettings.JellyMode = on; Bootstrap.Log("ModUI: 果冻模式=" + on); }, "Q弹基础上加左右摇摆抽搐");

                var danLabel = new Label();
                danLabel.Text = "自定义弹幕";
                vbFun.AddChild(danLabel);
                _danmakuEdit = new LineEdit();
                _danmakuEdit.Text = ModSettings.CustomMessages;
                _danmakuEdit.PlaceholderText = "如：僵尸来啦,加油,冲鸭";
                vbFun.AddChild(_danmakuEdit);
                var saveBtn = new Button();
                saveBtn.Text = "保存弹幕";
                saveBtn.Pressed += OnSaveDanmaku;
                vbFun.AddChild(saveBtn);

                var dsLabel = new Label();
                dsLabel.Text = "弹幕速度";
                vbFun.AddChild(dsLabel);
                var dsRow = new HBoxContainer();
                dsRow.AddThemeConstantOverride("separation", 12);
                vbFun.AddChild(dsRow);
                var ds = MakeSlider();
                ds.MinValue = 0.5; ds.MaxValue = 3.0; ds.Step = 0.1;
                ds.Value = ModSettings.DanmakuSpeed;
                ds.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                ds.ValueChanged += OnDanmakuSpeedChanged;
                dsRow.AddChild(ds);
                var dsVal = new Label();
                dsVal.Text = ModSettings.DanmakuSpeed.ToString("0.0");
                dsVal.AddThemeFontSizeOverride("font_size", 13);
                dsVal.CustomMinimumSize = new Vector2(48, 0);
                ds.ValueChanged += v => dsVal.Text = v.ToString("0.0") + "x";
                dsRow.AddChild(dsVal);

                
                var vbSkin = MakePage("皮肤");
                vbSkin.AddChild(Section("皮肤解锁"));
                var skinInfo = new Label();
                skinInfo.Text = "选卡牌 + 皮肤后点『启用该皮肤』；皮肤全解 = 所有卡牌随机启用一个皮肤（写游戏存档，图鉴/选卡可见）";
                skinInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                vbSkin.AddChild(skinInfo);
                var cardSel = new OptionButton();
                cardSel.AddItem("（未扫描）", 0);
                var skinSel = new OptionButton();
                skinSel.AddItem("（先选卡牌）", 0);
                skinSel.Disabled = true;
                var scanBtn = new Button();
                scanBtn.Text = "重新扫描卡牌皮肤";
                scanBtn.Pressed += () => StartSkinScan(cardSel, skinSel, scanBtn);
                vbSkin.AddChild(scanBtn);
                vbSkin.AddChild(cardSel);
                vbSkin.AddChild(skinSel);
                
                
                cardSel.ItemSelected += idx =>
                {
                    int ci = (int)idx - 1;
                    skinSel.Clear();
                    if (ci < 0 || ci >= _skinCards.Length) { skinSel.AddItem("（先选卡牌）", 0); return; }
                    var skins = GameCheats.GetPacketSkins(_skinCards[ci]);
                    skinSel.Disabled = skins.Length == 0;
                    skinSel.AddItem("（" + skins.Length + " 个皮肤）", 0);
                    for (int i = 0; i < skins.Length; i++)
                        skinSel.AddItem(GameCheats.TranslateBulletName(skins[i]), i + 1);
                };
                var applySkinBtn = new Button();
                applySkinBtn.Text = "启用该皮肤";
                applySkinBtn.Pressed += () =>
                {
                    int ci = cardSel.Selected - 1;
                    int si = skinSel.Selected - 1;
                    if (ci < 0 || ci >= _skinCards.Length) return;
                    var skins = GameCheats.GetPacketSkins(_skinCards[ci]);
                    if (si < 0 || si >= skins.Length) return;
                    bool ok = GameCheats.UnlockSkin(_skinCards[ci], skins[si]);
                    Bootstrap.Log("ModUI: 启用皮肤 " + _skinCards[ci] + "/" + skins[si] + " → " + ok);
                };
                vbSkin.AddChild(applySkinBtn);
                var allSkinBtn = new Button();
                allSkinBtn.Text = "皮肤全解";
                allSkinBtn.Pressed += () =>
                {
                    int n = GameCheats.UnlockAllSkins();
                    Bootstrap.Log("ModUI: 皮肤全解完成 " + n + " 个");
                };
                vbSkin.AddChild(allSkinBtn);

                
                var vbGarden = MakePage("花园");
                vbGarden.AddChild(Section("禅境花园"));
                var gTip = new Label();
                gTip.Text = "进花园后改动即时生效；没进花园时写入存档，下次进花园生效。刷植物前请先进入一次花园或关卡（植物目录需要游戏加载）。";
                gTip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                vbGarden.AddChild(gTip);

                void GardenBtn(string text, System.Func<string> act)
                {
                    var b = new Button();
                    b.Text = text;
                    b.Pressed += () =>
                    {
                        string r = "err";
                        try { r = act(); } catch (System.Exception ex) { r = "异常: " + ex.Message; }
                        Bootstrap.Log("ModUI 花园: " + text + " -> " + r);
                        ShowToastText("花园：" + text + (r.StartsWith("ok") ? " 已完成" : (r.StartsWith("err") ? " 失败" : "")));
                    };
                    vbGarden.AddChild(b);
                }

                GardenBtn("解锁全部花园（含蜗牛）", () => GameCheats.GardenUnlockAll());
                GardenBtn("肥料/杀虫剂/巧克力/树食 10 亿", () => GameCheats.GardenSupplies(1000000000));
                GardenBtn("植物全部满级（成年+开心）", () => GameCheats.GardenMaxPlants());
                GardenBtn("智慧树 10 亿米", () => GameCheats.GardenTreeHeight(1000000000));
                GardenBtn("一键填满当前花园", () => GameCheats.GardenFill("", 999));

                var gardenIdEdit = new LineEdit();
                gardenIdEdit.PlaceholderText = "花园植物 id（例如 PlantMarigold）";
                vbGarden.AddChild(gardenIdEdit);
                GardenBtn("自定义刷出这个植物", () => GameCheats.GardenFill((gardenIdEdit.Text ?? "").Trim(), 1));

                Bootstrap.Log("ModUI: 设置面板已打开（分类标签页）");
            }
            catch (System.Exception ex) { Bootstrap.Log("ModUI 面板异常: " + ex.Message); }
        }

        
        static void HideFloatingBtn() { try { if (_btn != null && GodotObject.IsInstanceValid(_btn)) _btn.Visible = false; } catch { } }
        
        static void ShowFloatingBtn() { try { if (_btn != null && GodotObject.IsInstanceValid(_btn)) _btn.Visible = true; } catch { } }

        
        static HSlider MakeSlider()
        {
            var s = new HSlider();
            s.CustomMinimumSize = new Vector2(0, 46);
            return s;
        }

        
        
        static void ClampToScreen(Control c)
        {
            try
            {
                if (c == null || !GodotObject.IsInstanceValid(c)) return;
                var vs = c.GetViewport().GetVisibleRect().Size;
                var p = c.Position;
                if (p.X + c.Size.X < 0 || p.X > vs.X || p.Y + c.Size.Y < 0 || p.Y > vs.Y)
                {
                    c.Position = new Vector2(
                        Mathf.Clamp(p.X, 0, Mathf.Max(0, vs.X - c.Size.X)),
                        Mathf.Clamp(p.Y, 0, Mathf.Max(0, vs.Y - c.Size.Y)));
                }
            }
            catch { }
        }

        
        
        static void OnScrollGuiInput(ScrollContainer scroll, InputEvent @event)
        {
            try
            {
                if (@event is InputEventScreenTouch st)
                {
                    if (st.Pressed)
                    {
                        _scrollDragTarget = scroll;
                        _scrollDragStartY = st.Position.Y;
                        _scrollDragStartVal = scroll.ScrollVertical;
                        var vp = scroll.GetViewport();
                        var vs = vp.GetVisibleRect().Size;
                        var win = vp.GetWindow();
                        var ws = win != null ? win.Size : vs;
                        _scrollDragScale = vs.Y / Mathf.Max(1, ws.Y);
                    }
                    else
                    {
                        _scrollDragTarget = null;
                    }
                    scroll.AcceptEvent();   
                }
                else if (@event is InputEventScreenDrag sd && _scrollDragTarget == scroll)
                {
                    
                    float dy = (sd.Position.Y - _scrollDragStartY) * _scrollDragScale;
                    scroll.ScrollVertical = _scrollDragStartVal - (int)dy;
                    scroll.AcceptEvent();
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("滚动异常: " + ex.Message); }
        }

        
        
        internal static void RouteTouch(InputEvent @event)
        {
            try
            {
                if (@event is InputEventScreenTouch st)
                {
                    if (st.Pressed)
                    {
                        _touchScroll = FindScrollAt(st.Position);
                        if (_touchScroll != null)
                        {
                            _touchDown = true;
                            _touchStartY = st.Position.Y;
                            _touchStartVal = _touchScroll.ScrollVertical;
                        }
                        else _touchDown = false;
                    }
                    else _touchDown = false;
                }
                else if (@event is InputEventScreenDrag sd && _touchDown && _touchScroll != null && GodotObject.IsInstanceValid(_touchScroll))
                {
                    
                    float dy = (sd.Position.Y - _touchStartY);
                    _touchScroll.ScrollVertical = _touchStartVal - (int)dy;
                }
            }
            catch { }
        }

        
        static ScrollContainer FindScrollAt(Vector2 pos)
        {
            try
            {
                for (int i = _pages.Count - 1; i >= 0; i--)
                {
                    var s = _pages[i];
                    if (s != null && GodotObject.IsInstanceValid(s) && s.Visible && s.GetGlobalRect().HasPoint(pos)) return s;
                }
                if (_navScroll != null && GodotObject.IsInstanceValid(_navScroll) && _navScroll.GetGlobalRect().HasPoint(pos)) return _navScroll;
            }
            catch { }
            return null;
        }

        static void OnPanelGuiInput(InputEvent @event)
        {
            try
            {
                if (_panel == null || !GodotObject.IsInstanceValid(_panel)) return;
                if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
                {
                    _panelDragging = mb.Pressed;
                    if (_panelDragging)
                        _panelDragOffset = _panel.Position - _panel.GetGlobalMousePosition();
                }
                else if (@event is InputEventMouseMotion motion && _panelDragging)
                {
                    _panel.Position += motion.Relative;
                }
                else if (@event is InputEventScreenTouch st)
                {
                    _panelDragging = st.Pressed;
                    if (_panelDragging)
                        _panelDragOffset = _panel.Position - st.Position;
                }
                else if (@event is InputEventScreenDrag sd && _panelDragging)
                {
                    var vp = _panel.GetViewport();
                    var vs = vp.GetVisibleRect().Size;
                    var win = vp.GetWindow();
                    var ws = win != null ? win.Size : vs;
                    float sx = vs.X / Mathf.Max(1, ws.X), sy = vs.Y / Mathf.Max(1, ws.Y);
                    _panel.Position += new Vector2(sd.Relative.X * sx, sd.Relative.Y * sy);
                }
            }
            catch (System.Exception ex) { Bootstrap.Log("ModUI 面板拖动异常: " + ex.Message); }
        }

        
        static Label Section(string text)
        {
            var l = new Label();
            l.Text = text;
            l.AddThemeFontSizeOverride("font_size", 16);
            l.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.3f));
            return l;
        }

        
        static VBoxContainer MakePage(string title)
        {
            var scroll = new ScrollContainer();
            scroll.Name = title;
            scroll.SetAnchorsPreset(Control.LayoutPreset.FullRect);   
            scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
            scroll.GuiInput += ev => OnScrollGuiInput(scroll, ev);   
            
            try
            {
                var vsb = scroll.GetVScrollBar();
                vsb.CustomMinimumSize = new Vector2(24, 0);
                vsb.AddThemeConstantOverride("grabber_width", 20);
                var grab = new StyleBoxFlat();
                grab.BgColor = new Color(0.35f, 0.62f, 0.3f, 0.95f);
                grab.SetCornerRadiusAll(7);
                var grabHi = new StyleBoxFlat();
                grabHi.BgColor = new Color(0.55f, 0.85f, 0.5f, 1f);
                grabHi.SetCornerRadiusAll(7);
                vsb.AddThemeStyleboxOverride("grabber", grab);
                vsb.AddThemeStyleboxOverride("grabber_highlight", grabHi);
                vsb.AddThemeStyleboxOverride("grabber_pressed", grabHi);
                var track = new StyleBoxFlat();
                track.BgColor = new Color(1f, 1f, 1f, 0.1f);
                track.SetCornerRadiusAll(7);
                vsb.AddThemeStyleboxOverride("track", track);
                var trackHi = new StyleBoxFlat();
                trackHi.BgColor = new Color(1f, 1f, 1f, 0.16f);
                trackHi.SetCornerRadiusAll(7);
                vsb.AddThemeStyleboxOverride("track_highlight", trackHi);
            }
            catch { }
            if (_pagesHost != null) _pagesHost.AddChild(scroll);
            int idx = _pages.Count;
            _pages.Add(scroll);
            
            var btn = new Button();
            btn.Text = title;
            btn.ToggleMode = true;
            btn.ButtonPressed = (idx == 0);
            btn.CustomMinimumSize = new Vector2(0, 42);
            if (_navBox != null) _navBox.AddChild(btn);
            int captured = idx;
            btn.Pressed += () => SwitchPage(captured);
            _navButtons.Add(btn);
            scroll.Visible = (idx == 0);   
            
            var contentMargin = new MarginContainer();
            contentMargin.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            contentMargin.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            contentMargin.AddThemeConstantOverride("margin_right", 30);
            scroll.AddChild(contentMargin);
            var vb = new VBoxContainer();
            vb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            vb.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            vb.AddThemeConstantOverride("separation", 18);   
            contentMargin.AddChild(vb);
            return vb;
        }

        
        static void SwitchPage(int idx)
        {
            try
            {
                if (_pageAnimating) return;   
                if (_pages.Count == 0 || idx < 0 || idx >= _pages.Count || idx == _pageIndex) return;
                int from = _pageIndex;
                _pageIndex = idx;
                var oldPage = _pages[from];
                var newPage = _pages[idx];
                if (oldPage == null || newPage == null || oldPage == newPage) return;
                _pageAnimating = true;
                float h = Mathf.Max(oldPage.Size.Y, 240f);
                
                oldPage.MouseFilter = Control.MouseFilterEnum.Ignore;
                newPage.MouseFilter = Control.MouseFilterEnum.Ignore;
                oldPage.Visible = true;
                newPage.Visible = true;
                newPage.Position = new Vector2(0, h);   
                
                var tw = newPage.CreateTween();
                tw.SetParallel(true);
                tw.SetTrans(Tween.TransitionType.Quad);
                tw.SetEase(Tween.EaseType.Out);
                tw.TweenProperty(newPage, "position:y", 0f, 0.2f);
                tw.TweenProperty(oldPage, "position:y", -h, 0.2f);
                tw.Chain().TweenCallback(Callable.From(() =>
                {
                    try
                    {
                        if (oldPage != null && GodotObject.IsInstanceValid(oldPage))
                        {
                            oldPage.Visible = false;
                            oldPage.Position = new Vector2(0, 0);
                            oldPage.MouseFilter = Control.MouseFilterEnum.Stop;
                        }
                        if (newPage != null && GodotObject.IsInstanceValid(newPage))
                            newPage.MouseFilter = Control.MouseFilterEnum.Stop;
                    }
                    catch { }
                    _pageAnimating = false;
                }));
                
                for (int i = 0; i < _navButtons.Count; i++)
                    if (_navButtons[i] != null && GodotObject.IsInstanceValid(_navButtons[i])) _navButtons[i].ButtonPressed = (i == idx);
            }
            catch { _pageAnimating = false; }
        }

        
        
        
        static string GetAboutText()
        {
            try
            {
                string pid = "";
                string path = "";
                string proc = "未知";
                string gameVer = ModSettings.GameVersion;
                try { pid = OS.GetProcessId().ToString(); } catch { }
                try { path = OS.GetExecutablePath(); } catch { }
                try
                {
                    if (path.Length > 0)
                        proc = System.IO.Path.GetFileNameWithoutExtension(path);
                }
                catch { }
                return "类型：DLL 注入型辅助 Mod\n\n"
                    + "游戏：植物大战僵尸杂交版 " + gameVer + "\n"
                    + "进程：" + proc + "\n"
                    + "PID：" + pid + "\n"
                    + "路径：" + path + "\n\n"
                    + "Mod 版本：" + ModSettings.Version + "\n\n"
                    + "感谢使用该MOD！\n"
                    + "杂交MOD（搜索关注）";
            }
            catch { return "类型：DLL 注入型辅助 Mod\n版本：" + ModSettings.Version; }
        }

        
        static void AddSwitch(VBoxContainer vb, string name, bool val, Godot.BaseButton.ToggledEventHandler toggled, string hint)
        {
            try
            {
                var cb = new CheckButton();
                cb.Text = name;
                cb.ButtonPressed = val;
                cb.Toggled += toggled;
                vb.AddChild(cb);
                if (!string.IsNullOrEmpty(hint))
                {
                    var h = new Label();
                    h.Text = hint;
                    h.Modulate = new Color(0.62f, 0.82f, 0.52f);
                    h.AddThemeFontSizeOverride("font_size", 12);
                    vb.AddChild(h);
                }
            }
            catch { }
        }

        
        static StyleBoxFlat MakeBtnBox(Color bg, Color border)
        {
            var sb = new StyleBoxFlat();
            sb.BgColor = bg;
            sb.BorderColor = border;
            sb.SetBorderWidthAll(1);
            sb.SetCornerRadiusAll(6);
            return sb;
        }

        static void OnToggled(bool on) { ModSettings.Enabled = on; Bootstrap.Log("ModUI: 启用=" + on); }
        static void OnFunToggled(bool on) { ModSettings.FunEnabled = on; Bootstrap.Log("ModUI: 弹幕=" + on); }
        static void OnBGToggled(bool on) { ModSettings.BGEnabled = on; Bootstrap.Log("ModUI: 背景=" + on); }
        static void OnSunToggled(bool on) { ModSettings.InfiniteSun = on; Bootstrap.Log("ModUI: 无限阳光=" + on); }
        static void OnCoinToggled(bool on) { ModSettings.InfiniteCoin = on; Bootstrap.Log("ModUI: 无限金币=" + on); }
        static void OnNcToggled(bool on) { ModSettings.NoCooldown = on; Bootstrap.Log("ModUI: 无冷却=" + on); }
        static void OnCannonToggled(bool on) { ModSettings.CannonNoCooldown = on; Bootstrap.Log("ModUI: 炮类无冷却=" + on); }
        static void OnHouseToggled(bool on) { ModSettings.IgnoreHouse = on; Bootstrap.Log("ModUI: 无视进家=" + on); }
        static void OnPurpleToggled(bool on) { ModSettings.IgnorePurple = on; Bootstrap.Log("ModUI: 无视紫卡=" + on); }
        static void OnInstantWin() { GameCheats.InstantWinAll(); Bootstrap.Log("ModUI: 已触发立即胜利（跳关）"); }
        static void OnCompleteAll() { GameCheats.CompleteAllLevels(); }
        static void OnCompleteDaily() { GameCheats.CompleteAllDailyLevels(); }
        static void OnShopAll() { GameCheats.GetShopAllItems(); }
        static void OnResetBrain() { GameCheats.ResetAllBrains(); }
        static void OnOverlapToggled(bool on) { ModSettings.PlantOverlap = on; Bootstrap.Log("ModUI: 植物重叠=" + on); }
        static void OnTerrainToggled(bool on) { ModSettings.IgnoreTerrain = on; Bootstrap.Log("ModUI: 无视地形=" + on); }
        static void OnGloveToggled(bool on) { ModSettings.GloveMode = on; Bootstrap.Log("ModUI: 手套挪动=" + on); }
        static void OnNoFlickerToggled(bool on) { ModSettings.NoFlicker = on; Bootstrap.Log("ModUI: 禁止闪屏=" + on); }
        static void OnPlantASChanged(double v) { ModSettings.PlantAttackSpeed = (float)v; }
        static void OnZombieASChanged(double v) { ModSettings.ZombieAttackSpeed = (float)v; }
        static void OnSpawnMultChanged(double v) { ModSettings.SpawnMultiplier = (int)v; Bootstrap.Log("ModUI: 刷怪倍数=" + (int)v + "x"); }
        static void OnPlantHPChanged(double v) { ModSettings.PlantHP = (float)v; }
        static void OnZombieHPChanged(double v) { ModSettings.ZombieHP = (float)v; }
        static void OnPInvToggled(bool on) { ModSettings.PlantInvincible = on; Bootstrap.Log("ModUI: 植物无敌=" + on); }
        static void OnZInvToggled(bool on) { ModSettings.ZombieInvincible = on; Bootstrap.Log("ModUI: 僵尸无敌=" + on); }
        static void OnPNoAttackToggled(bool on) { ModSettings.PlantNoAttack = on; Bootstrap.Log("ModUI: 植物无法攻击=" + on); }
        static void OnZNoAttackToggled(bool on) { ModSettings.ZombieNoAttack = on; Bootstrap.Log("ModUI: 僵尸无法攻击=" + on); }
        static void OnZNoMoveToggled(bool on) { ModSettings.ZombieNoMove = on; Bootstrap.Log("ModUI: 僵尸无法移动=" + on); }
        static void OnCharmPlants() { CharmClick("Plant"); }
        static void OnCharmZombies() { CharmClick("Zombie"); }
        static void CharmClick(string camp)
        {
            try
            {
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                GameCheats.CharmAll(tree.Root, camp);
                Bootstrap.Log("ModUI: 魅惑" + (camp == "Plant" ? "植物" : "僵尸") + "（点按）");
            }
            catch (System.Exception ex) { Bootstrap.Log("魅惑异常: " + ex.Message); }
        }
        static void OnUncharmAll()
        {
            try
            {
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                GameCheats.UncharmAll(tree.Root);
                Bootstrap.Log("ModUI: 还原全部魅惑（点按）");
            }
            catch (System.Exception ex) { Bootstrap.Log("还原魅惑异常: " + ex.Message); }
        }
        static void OnTrackToggled(bool on) { ModSettings.BulletTrack = on; if (!on) GameCheats.StopAllTracking(); Bootstrap.Log("ModUI: 子弹追踪=" + on); }
        static void OnFogToggled(bool on) { ModSettings.FogESP = on; Bootstrap.Log("ModUI: 迷雾透视=" + on); }
        static void OnColumnToggled(bool on) { ModSettings.PlantColumn = on; Bootstrap.Log("ModUI: 种一列出列=" + on); }
        static void OnNoSleepToggled(bool on) { ModSettings.NoSleep = on; Bootstrap.Log("ModUI: 蘑菇不睡=" + on); }
        static void OnConveyorToggled(bool on) { ModSettings.ConveyorFast = on; Bootstrap.Log("ModUI: 传送带加速=" + on); }
        static void OnRainToggled(bool on) { ModSettings.RainFast = on; Bootstrap.Log("ModUI: 种子雨加速=" + on); }
        static void OnVaseRandomToggled(bool on) { ModSettings.VaseRandom = on; Bootstrap.Log("ModUI: 罐子自动随机=" + on); }
        static void OnSbRandomToggled(bool on) { ModSettings.SeedBankRandom = on; Bootstrap.Log("ModUI: 卡槽卡牌随机=" + on); }
        static void OnCraterToggled(bool on) { ModSettings.ClearCrater = on; Bootstrap.Log("ModUI: 清除弹坑=" + on); }
        static void OnZombieColorToggled(bool on) { ModSettings.ZombieColor = on; Bootstrap.Log("ModUI: 僵尸变色=" + on); }
        static void OnZombieDanceToggled(bool on) { ModSettings.ZombieDance = on; Bootstrap.Log("ModUI: 僵尸跳舞=" + on); }
        static void OnWarnToggled(bool on) { ModSettings.IgnoreWarningLine = on; Bootstrap.Log("ModUI: 无视警戒线=" + on); }
        static void OnSquashToggled(bool on) { ModSettings.PlantSquash = on; Bootstrap.Log("ModUI: Q弹模式=" + on); }
        static void OnSpawnUI()
        {
            try
            {
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                SpawnUI.Toggle(tree.Root);
            }
            catch (System.Exception ex) { Bootstrap.Log("SpawnUI 打开异常: " + ex.Message); }
        }
        static void OnKillZombies()
        {
            try
            {
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                GameCheats.KillAllZombies(tree.Root);
                Bootstrap.Log("ModUI: 已尝试杀光僵尸");
            }
            catch (System.Exception ex) { Bootstrap.Log("杀僵尸异常: " + ex.Message); }
        }
        static void OnKillPlants() { int n = GameCheats.KillAllPlants(); Bootstrap.Log("ModUI: 已杀光植物 " + n + " 个"); }
        static void OnSkipWait() { GameCheats.SkipWaveWait(); Bootstrap.Log("ModUI: 跳过波次等待"); }
        static void OnSkipFinal() { GameCheats.SkipFinalWave(); Bootstrap.Log("ModUI: 跳到最终波"); }
        static void OnUnlockAll() { GameCheats.UnlockAllFeatures(); }
        static void OnLaunchMowers()
        {
            try
            {
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                GameCheats.LaunchAllMowers();
                GameCheats.DiagnoseMowers(tree.Root);   
            }
            catch (System.Exception ex) { Bootstrap.Log("启动小推车异常: " + ex.Message); }
        }
        static void OnRestoreMowers()
        {
            try
            {
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                
                GameCheats.RestoreAllMowers();
                Bootstrap.Log("ModUI: 已恢复小推车");
            }
            catch (System.Exception ex) { Bootstrap.Log("恢复小推车异常: " + ex.Message); }
        }
        static int _currencyNum = 10;
        static void OnCurNumChanged(double v) { _currencyNum = (int)v; }
        static void OnCurYB() { GameCheats.CreateCurrency("Silver", _currencyNum); }
        static void OnCurCoin() { GameCheats.CreateCurrency("Gold", _currencyNum); }
        static void OnCurGold() { GameCheats.CreateCurrency("Diamond", _currencyNum); }
        static void OnCurBag() { GameCheats.SpawnAward("get_TOWER_DEFENSE_AWARD_PURSE", ""); }    
        static void OnCurCup() { GameCheats.SpawnAward("get_TOWER_DEFENSE_AWARD_TROPHY", ""); }  
        static void OnESPToggled(bool on) { ModSettings.ESPEnabled = on; Bootstrap.Log("ModUI: 透视=" + on); }
        static void OnESPZToggled(bool on) { ModSettings.ESPZombie = on; }
        static void OnESPPToggled(bool on) { ModSettings.ESPPlant = on; }
        static void OnVaseToggled(bool on) { ModSettings.VaseESP = on; }
        static void OnAlmanacToggled(bool on)
        {
            try
            {
                ModSettings.AlmanacAll = on;
                Bootstrap.Log("ModUI: 图鉴全解=" + on);
                if (!on) return;
                if (_uiLayer == null || !GodotObject.IsInstanceValid(_uiLayer)) return;
                var tree = _uiLayer.GetTree();
                if (tree == null || tree.Root == null) return;
                
                GameCheats.SetAlmanacAllNow(tree.Root);
            }
            catch (System.Exception ex) { Bootstrap.Log("图鉴全解异常: " + ex.Message); }
        }
        static void OnZombieScaleChanged(double v) { ModSettings.ZombieScale = (float)v; }
        static void OnPlantScaleChanged(double v) { ModSettings.PlantScale = (float)v; }
        static void OnDanmakuSpeedChanged(double v) { ModSettings.DanmakuSpeed = (float)v; }
        static void OnSpeedChanged(double v) { ModSettings.Speed = (float)v; }
        static void OnGameSpeedChanged(double v)
        {
            
            
            if (CheatPolicy.IsLockedForUi && (float)v != 1.0f)
            {
                ShowToastText("联机中已禁用游戏加速（避免同步失败）");
                return;
            }
            ModSettings.GameSpeed = (float)v;
            Bootstrap.Log("ModUI: 游戏速度=" + v);
        }
        static void OnConsoleToggled(bool on) { ModSettings.ConsoleEnabled = on; Bootstrap.Log("ModUI: 游戏控制台=" + on); }
        static void OnSaveDanmaku()
        {
            try
            {
                if (_danmakuEdit == null || !GodotObject.IsInstanceValid(_danmakuEdit)) return;
                ModSettings.CustomMessages = _danmakuEdit.Text;
                System.IO.File.WriteAllText(@"mod\custom_danmaku.txt",
                    ModSettings.CustomMessages, System.Text.Encoding.UTF8);
                Bootstrap.Log("自定义弹幕已保存: " + ModSettings.CustomMessages);
            }
            catch (System.Exception ex) { Bootstrap.Log("保存弹幕异常: " + ex.Message); }
        }
        static void OnStyle0() { ModSettings.Style = 0; Bootstrap.Log("ModUI: 风格=彩虹"); }
        static void OnStyle1() { ModSettings.Style = 1; Bootstrap.Log("ModUI: 风格=红金"); }
        static void OnStyle2() { ModSettings.Style = 2; Bootstrap.Log("ModUI: 风格=蓝紫"); }
        static void OnStyle3() { ModSettings.Style = 3; Bootstrap.Log("ModUI: 风格=霓虹"); }
        static void OnStyle4() { ModSettings.Style = 4; Bootstrap.Log("ModUI: 风格=粉彩"); }
        static void OnStyle5() { ModSettings.Style = 5; Bootstrap.Log("ModUI: 风格=青绿"); }
        static void OnStyle6() { ModSettings.Style = 6; Bootstrap.Log("ModUI: 风格=纯白"); }
        static void OnStyle7() { ModSettings.Style = 7; Bootstrap.Log("ModUI: 风格=火焰"); }
        static void OnStyle8() { ModSettings.Style = 8; Bootstrap.Log("ModUI: 风格=薄荷"); }
        static void OnStyle9() { ModSettings.Style = 9; Bootstrap.Log("ModUI: 风格=樱花粉"); }
        static void OnStyle10() { ModSettings.Style = 10; Bootstrap.Log("ModUI: 风格=紫罗兰"); }
        static void OnStyle11() { ModSettings.Style = 11; Bootstrap.Log("ModUI: 风格=海洋"); }
        static void OnStyle12() { ModSettings.Style = 12; Bootstrap.Log("ModUI: 风格=日落"); }
        static void OnStyle13() { ModSettings.Style = 13; Bootstrap.Log("ModUI: 风格=极光"); }
        static void OnStyle14() { ModSettings.Style = 14; Bootstrap.Log("ModUI: 风格=森林"); }
        static void OnStyle15() { ModSettings.Style = 15; Bootstrap.Log("ModUI: 风格=柠檬"); }
    }

    
    
    public class ModTouchRouter : Godot.Node
    {
        public ModTouchRouter() : base() { }
        public override void _Input(Godot.InputEvent @event)
        {
            ModUI.RouteTouch(@event);
        }
    }
}
