using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;

namespace PvzheRemote
{
    
    public partial class ToggleSwitch : UserControl
    {
        public static readonly DependencyProperty IsOnProperty =
            DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(ToggleSwitch),
                new PropertyMetadata(false, OnIsOnChanged));

        public static readonly DependencyProperty CommandProperty =
            DependencyProperty.Register(nameof(Command), typeof(Action<bool>), typeof(ToggleSwitch));

        public bool IsOn
        {
            get => (bool)GetValue(IsOnProperty);
            set => SetValue(IsOnProperty, value);
        }

        
        public Action<bool> Command
        {
            get => (Action<bool>)GetValue(CommandProperty);
            set => SetValue(CommandProperty, value);
        }

        
        
        static readonly Brush TrackOn = Solid(0xFF0078D4);
        static readonly Brush TrackOff = Solid(0xFFFFFFFF);
        static readonly Brush BorderOn = Solid(0xFF0078D4);
        static readonly Brush BorderOff = Solid(0xFF8A8A8A);
        static readonly Brush KnobOn = Solid(0xFFFFFFFF);
        static readonly Brush KnobOff = Solid(0xFF8A8A8A);

        static Brush Solid(uint rgb)
        {
            var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            b.Freeze();
            return b;
        }

        public ToggleSwitch()
        {
            InitializeComponent();
            ApplyTrack();
        }

        void ApplyTrack()
        {
            Track.Background = IsOn ? TrackOn : TrackOff;
            Track.BorderBrush = IsOn ? BorderOn : BorderOff;
            if (Knob != null) Knob.Fill = IsOn ? KnobOn : KnobOff;
        }

        static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ToggleSwitch)d).UpdateVisual();
        }

        void UpdateVisual()
        {
            ApplyTrack();
            
            var to = new Thickness(IsOn ? 24 : 4, 0, 0, 0);
            Knob.BeginAnimation(MarginProperty,
                new ThicknessAnimation(to, TimeSpan.FromMilliseconds(150)));
        }

        DateTime _lastToggle = DateTime.MinValue;

        void OnToggle(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;   
            if ((DateTime.Now - _lastToggle).TotalMilliseconds < 260) return;   
            _lastToggle = DateTime.Now;
            IsOn = !IsOn;
            Command?.Invoke(IsOn);
        }

        
        public void SetSilently(bool on)
        {
            IsOn = on;
        }
    }
}
