using System;
using System.Media;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Azkari;

public partial class PopupWindow : Window
{
    readonly Settings _settings;
    readonly Func<Dhikr?> _next;
    readonly DispatcherTimer _dismiss;
    Dhikr _dhikr;
    int _count;
    bool _closing;

    public PopupWindow(Dhikr dhikr, Settings settings, Func<Dhikr?> next)
    {
        InitializeComponent();
        _settings = settings;
        _next = next;
        _dhikr = dhikr;

        _dismiss = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(4, _settings.PopupSeconds)) };
        _dismiss.Tick += (_, _) => Dismiss();

        Render(dhikr);

        Loaded += OnLoaded;
        SizeChanged += (_, _) => { if (IsLoaded) PositionWindow(); };
        MouseEnter += (_, _) => _dismiss.Stop();          // don't vanish while reading
        MouseLeave += (_, _) => Restart();
        CloseBtn.Click += (_, _) => Dismiss();
        NextBtn.Click += (_, _) => { var d = _next(); if (d != null) { Render(d); Restart(); } };
        TextBlockMain.MouseLeftButtonUp += (_, _) => Tap();
        TasbihChip.MouseLeftButtonUp += (_, _) => Tap();
    }

    void Render(Dhikr d)
    {
        _dhikr = d;
        _count = 0;
        TextBlockMain.Text = d.Text;
        TransBlock.Text = d.Translation ?? "";
        TransBlock.Visibility = _settings.ShowTranslationInPopup && !string.IsNullOrWhiteSpace(d.Translation)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (_settings.ShowCountInPopup && d.Count is int target && target > 0)
        {
            TasbihChip.Visibility = Visibility.Visible;
            UpdateTasbih(target);
        }
        else
        {
            TasbihChip.Visibility = Visibility.Collapsed;
        }
    }

    void Tap()
    {
        if (_dhikr.Count is not int target || target <= 0) return;
        _count++;
        if (_count >= target)
        {
            if (_settings.SoundEnabled) SystemSounds.Exclamation.Play();
            _count = 0;   // loop the tasbih
        }
        UpdateTasbih(target);
        Restart();
    }

    void UpdateTasbih(int target) => TasbihText.Text = $"{_count} / {target}";

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionWindow();

        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
        Slide.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(250))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        _dismiss.Start();
    }

    void PositionWindow()
    {
        var wa = SystemParameters.WorkArea;
        MaxHeight = Math.Max(120, wa.Height - 24);
        Left = Math.Max(wa.Left + 12, wa.Right - ActualWidth - 12);
        Top = Math.Max(wa.Top + 12, wa.Bottom - ActualHeight - 12);
    }

    void Restart() { _dismiss.Stop(); _dismiss.Start(); }

    void Dismiss()
    {
        if (_closing) return;
        _closing = true;
        _dismiss.Stop();
        var fade = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(200));
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }
}
