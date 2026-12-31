using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;

namespace D8_Demo.Views;

public sealed class BackgroundTheme
{
    public static IReadOnlyList<BackgroundTheme> Options { get; } =
    [
        new("blue-violet", "蓝紫", ["#C9C6FF", "#D2E4FF", "#D5F5FF", "#EFFCFF"], "#937CFF", "#5AD8FF", "#6AD8FF"),
        new("ocean-blue", "海蓝", ["#B8D8F5", "#D0E6F9", "#D7F1F4", "#F0FAFF"], "#628EDC", "#60C9D8", "#85CBE6"),
        new("mint-green", "薄荷绿", ["#BEE6D4", "#D6EDE0", "#E8F3DE", "#F5FBF2"], "#66BD9E", "#A5CC77", "#70C8BD"),
        new("warm-apricot", "暖杏", ["#FBD2B8", "#FBE0CD", "#FCEBDB", "#FFF8EF"], "#E79770", "#F2C579", "#EFB098"),
        new("rose-pink", "玫瑰粉", ["#F4CBDD", "#F8DBEB", "#F0E6F8", "#FCF6FF"], "#DC87B1", "#A997DF", "#E4A0C9"),
        new("mist-gray", "雾灰", ["#CCD5E1", "#DDE4ED", "#E9EEF3", "#F7F9FC"], "#8C9FB9", "#A6BCD0", "#ACBACD")
    ];

    public static BackgroundTheme Default => Options[0];

    public string Id { get; }
    public string Name { get; }
    public IBrush Gradient { get; }

    private readonly IBrush _topGlow;
    private readonly IBrush _rightGlow;
    private readonly IBrush _bottomGlow;

    private BackgroundTheme(string id, string name, string[] colors, string topGlow, string rightGlow, string bottomGlow)
    {
        Id = id;
        Name = name;
        Gradient = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse(colors[0]), 0),
                new GradientStop(Color.Parse(colors[1]), 0.45),
                new GradientStop(Color.Parse(colors[2]), 0.78),
                new GradientStop(Color.Parse(colors[3]), 1)
            ]
        };
        _topGlow = CreateGlow(topGlow, 0x66, 0.55);
        _rightGlow = CreateGlow(rightGlow, 0x66, 0.5);
        _bottomGlow = CreateGlow(bottomGlow, 0x55, 0.55);
    }

    public void Apply()
    {
        if (Application.Current is not { } app) return;

        app.Resources["WindowBackgroundBrush"] = Gradient;
        app.Resources["BackdropTopGlowBrush"] = _topGlow;
        app.Resources["BackdropRightGlowBrush"] = _rightGlow;
        app.Resources["BackdropBottomGlowBrush"] = _bottomGlow;
    }

    private static RadialGradientBrush CreateGlow(string hex, byte opacity, double fadeOffset)
    {
        var color = Color.Parse(hex);
        return new RadialGradientBrush
        {
            GradientStops =
            [
                new GradientStop(Color.FromArgb(opacity, color.R, color.G, color.B), 0),
                new GradientStop(Color.FromArgb(0x22, color.R, color.G, color.B), fadeOffset),
                new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1)
            ]
        };
    }
}
