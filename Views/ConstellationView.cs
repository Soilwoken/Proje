using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace Nyx;

public sealed class ConstellationView : FrameworkElement
{
    internal const double WordLifetimeSeconds = 4.0;
    private double[] lineSeconds = [];

    private static readonly Brush WordBrush = FrozenBrush(Color.FromRgb(248, 237, 255));
    private static readonly Brush StarBrush = FrozenBrush(Color.FromRgb(190, 151, 238));
    private static readonly Brush Glow = MakeGlow();
    private static readonly Brush UpcomingWordBrush = FrozenBrush(Color.FromRgb(188, 177, 199));
    private static readonly Brush ActiveWordBrush = FrozenBrush(Color.FromRgb(255, 219, 150));
    private static readonly Brush LyricBackdrop = FrozenBrush(Color.FromArgb(218, 16, 13, 24));

    internal LyricLayout LyricLayout { get; set; }
    private int[] phraseStarts = [];
    private FormattedText? centeredText;
    private (int Word, LyricLayout Layout) centeredTextKey;

    private IReadOnlyList<TimedWord> words = [];
    private TimeSpan position;
    private string? trackKey;
    internal bool HasArtwork { get; set; }
    private LyricTheme theme;
    internal LyricTheme Theme
    {
        get => theme;
        set
        {
            if (theme == value) return;
            theme = value;
            labels.Clear();
            centeredText = null;
            InvalidateVisual();
        }
    }
    private Point[] points = [];
    private int[] firstVisible = [];
    private readonly uint sessionSeed = (uint)Random.Shared.NextInt64(1L << 32);
    private bool layoutDirty = true;
    private static readonly Pen Stem = FrozenPen(Brushes.DarkSeaGreen, 2);
    private static readonly Geometry Petal = FrozenGeometry("M -1,1 C -4,0 -10,-4 -9,-9 C -9,-13 -6,-15 -3,-14 C 0,-13 3,-17 7,-14 C 12,-11 9,-6 6,-4 C 3,-2 0,-2 -1,1 Z");
    private static readonly Geometry Fold = FrozenGeometry("M -8,-10 C -7,-14 -4,-14 -2,-13 C 1,-12 4,-16 7,-13 C 4,-14 3,-11 0,-11 C -3,-11 -5,-14 -8,-10 Z");
    private static readonly Geometry Spiral = FrozenGeometry("M -3,1 C -4,-3 2,-5 4,-1 C 5,2 1,4 -1,2 C -3,0 0,-2 1,0");
    private static readonly Geometry Thorn = FrozenGeometry("M -3,0 Q 0,-2 -2,-6 L -5,-11 Q 2,-8 4,0 Z");
    private static readonly Geometry Calyx = FrozenGeometry("M-2 6 Q-9 8 -14 13 Q-12 5 -6 1Z M5 4 Q10 3 15 6 Q11 10 3 8Z M0 7 L-2 16 4 9Z");
    private static readonly Brush[] Crimson = [
        FrozenBrush(Color.FromRgb(0x68, 0x18, 0x33)),
        FrozenBrush(Color.FromRgb(0xa5, 0x2c, 0x50)),
        FrozenBrush(Color.FromRgb(0xda, 0x59, 0x78)),
        FrozenBrush(Color.FromRgb(0xff, 0xb2, 0xba))];
    private static readonly Brush[] Silver = [
        FrozenBrush(Color.FromRgb(0x5b, 0x47, 0x6d)),
        FrozenBrush(Color.FromRgb(0x90, 0x7b, 0xa4)),
        FrozenBrush(Color.FromRgb(0xc5, 0xb1, 0xd3)),
        FrozenBrush(Color.FromRgb(0xf4, 0xe5, 0xfa))];
    private static readonly Pen CrimsonCenter = FrozenPen(Crimson[0], 0.95);
    private static readonly Pen SilverCenter = FrozenPen(Silver[0], 0.95);
    private readonly Dictionary<int, FormattedText> labels = new();
    private DrawingGroup? background;
    private (double Width, double Height, double Dpi) stage;

    internal void ShowFrame(IReadOnlyList<TimedWord> timeline, TimeSpan playhead, string? key = null)
    {
        if (!ReferenceEquals(words, timeline) || trackKey != key)
        {
            if (!ReferenceEquals(words, timeline))
                PreparePhrases(timeline);
            words = timeline;
            trackKey = key;
            layoutDirty = true;
            labels.Clear();
            centeredText = null;
        }
        else if (position == playhead)
        {
            return;
        }

        position = playhead;
        InvalidateVisual();
    }

    private void PreparePoints(double width, double height)
    {
        uint seed = sessionSeed;
        foreach (char letter in trackKey ?? "")
            seed = unchecked(seed * 31 + letter);
        double RandomFraction()
        {
            seed = unchecked(seed * 1664525 + 1013904223);
            return seed / 4294967296.0;
        }

        int capacity = width < 180 || height < 120 ? 1 : width < 400 || height < 240 ? 2 : 4;
        double side = Math.Max(18, width * 0.10) + 5;
        double xMargin = Math.Min(side, width / 2), top = Math.Min(21, height / 2);
        double spaceY = Math.Max(0, height - top - 51);
        int first = 0;
        lineSeconds = new double[words.Count];
        points = new Point[words.Count];
        firstVisible = new int[words.Count];
        for (int i = 0; i < points.Length; i++)
        {
            first = Math.Max(first, i - capacity + 1);
            while (first < i && (words[i].Start - words[first].Start).TotalSeconds >= WordLifetimeSeconds)
                first++;
            for (int attempt = 0; ; attempt++)
            {
                var candidate = new Point(xMargin + RandomFraction() * (width - 2 * xMargin), top + RandomFraction() * spaceY);
                bool clear = true;
                for (int j = first; j < i; j++)
                {
                    if (Math.Abs(candidate.X - points[j].X) < side * 2 && Math.Abs(candidate.Y - points[j].Y) < 74)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                {
                    points[i] = candidate;
                    break;
                }
                if (attempt % 32 == 31) first++;
            }
            firstVisible[i] = first;
            double gap = i + 1 < words.Count ? (words[i + 1].Start - words[i].Start).TotalSeconds :
                i > 0 ? (words[i].Start - words[i - 1].Start).TotalSeconds : 0.5;
            lineSeconds[i] = Math.Clamp(gap * 0.85, 0.08, 1.65);
        }
    }

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 1 || height < 1)
            return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (stage != (width, height, dpi))
        {
            layoutDirty |= width != stage.Width || height != stage.Height;
            stage = (width, height, dpi);
            background = DrawBackground(width, height);
            labels.Clear();
            centeredText = null;
        }

        if (!HasArtwork && background is not null)
            drawing.DrawDrawing(background);

        var design = SongThemes.All[(int)Theme];
        if (!HasArtwork)
        {
            drawing.PushOpacity(0.17);
            drawing.PushTransform(new ScaleTransform(width / 100, height / 60));
            drawing.DrawGeometry(null, design.ScenePen, design.Scenery);
            drawing.Pop();
            drawing.Pop();
        }
        bool roses = Theme is LyricTheme.GothicRoses or LyricTheme.MoonlitRoses;
        int count = LyricTimeline.CountThrough(words, position);
        if (LyricLayout != LyricLayout.Constellation)
        {
            if (count > 0 && Age(count - 1) < WordLifetimeSeconds)
                DrawCenteredLyrics(drawing, count - 1, width, height);
            return;
        }

        if (layoutDirty)
        {
            PreparePoints(width, height);
            layoutDirty = false;
        }

        int first = LyricTimeline.CountThrough(words, position - TimeSpan.FromSeconds(WordLifetimeSeconds));
        if (count > 0) first = Math.Max(first, firstVisible[count - 1]);
        foreach (int index in labels.Keys)
            if (index < first || index >= count) labels.Remove(index);

        for (int i = first; i < count; i++)
        {
            Point node = points[i];
            double age = Age(i);
            double lineGrowth = Ease(age / lineSeconds[i]);
            double growth = 0.4 + 0.6 * Ease(age / Math.Min(0.22, lineSeconds[i]));
            if (i > first)
            {
                Point start = points[i - 1];
                drawing.PushOpacity(0.8 * Fade(Age(i - 1)));
                if (Theme != LyricTheme.GothicRoses)
                    DrawLink(drawing, start, node, lineGrowth, design);
                if (roses)
                    DrawStem(drawing, start, node, lineGrowth);
                drawing.Pop();
            }

            drawing.PushOpacity(growth * Fade(age));
            if (Theme == LyricTheme.Starlight)
                drawing.DrawEllipse(Glow, null, node, 13, 13);
            if (roses)
                DrawRose(drawing, node, lineGrowth, Theme == LyricTheme.GothicRoses ? Crimson : Silver);
            else
            {
                double scale = 0.55 + 0.45 * growth;
                drawing.PushTransform(new TranslateTransform(node.X, node.Y));
                drawing.PushTransform(new ScaleTransform(scale, scale));
                drawing.DrawGeometry(design.Ink, design.DetailPen, design.Outline);
                drawing.DrawGeometry(null, design.DetailPen, design.Etching);
                drawing.DrawGeometry(design.Enamel, null, design.Highlight);
                drawing.Pop();
                drawing.Pop();
            }

            if (!labels.TryGetValue(i, out var label))
                labels[i] = label = MakeText(words[i].Text, Math.Clamp(width / 38, 15, 25), width * 0.20);
            drawing.DrawText(label, new Point(node.X - label.MaxTextWidth / 2, Math.Min(height - label.Height, node.Y + (Theme == LyricTheme.Starlight ? 12 : 20))));
            drawing.Pop();
        }
    }

    private void PreparePhrases(IReadOnlyList<TimedWord> timeline)
    {
        phraseStarts = new int[timeline.Count];
        int start = 0;
        for (int i = 1; i < timeline.Count; i++)
        {
            if (i - start >= 8 || (timeline[i].Start - timeline[i - 1].Start).TotalSeconds >= 1.25)
                start = i;
            phraseStarts[i] = start;
        }
    }

    private void DrawCenteredLyrics(DrawingContext drawing, int active, double width, double height)
    {
        bool karaoke = LyricLayout == LyricLayout.Karaoke;
        var key = (active, LyricLayout);
        if (centeredText is null || centeredTextKey != key)
        {
            double textWidth = width * 0.78;
            double size = karaoke ? Math.Clamp(width / 25, 20, 43) : Math.Clamp(width / 13, 26, 80);
            if (karaoke)
            {
                int first = phraseStarts[active];
                int activeOffset = 0;
                var phrase = new StringBuilder();
                for (int i = first; i < words.Count && phraseStarts[i] == first; i++)
                {
                    if (i > first)
                        phrase.Append(' ');
                    if (i == active)
                        activeOffset = phrase.Length;
                    phrase.Append(words[i].Text);
                }

                centeredText = MakeText(phrase.ToString(), size, textWidth);
                centeredText.MaxLineCount = 3;
                centeredText.SetForegroundBrush(UpcomingWordBrush);
                if (activeOffset > 0)
                    centeredText.SetForegroundBrush(WordBrush, 0, activeOffset);
                if (words[active].Text.Length > 0)
                    centeredText.SetForegroundBrush(ActiveWordBrush, activeOffset, words[active].Text.Length);
            }
            else
            {
                centeredText = MakeText(words[active].Text, size, textWidth);
            }

            centeredTextKey = key;
        }

        double age = Age(active);
        if (LyricLayout is LyricLayout.Echo or LyricLayout.Curtain)
        {
            double progress = Ease(age / 0.24);
            var origin = new Point((width - centeredText.MaxTextWidth) / 2, (height - centeredText.Height) / 2);
            drawing.PushOpacity(Fade(age));
            if (LyricLayout == LyricLayout.Echo)
            {
                for (int copy = 3; copy >= 1; copy--)
                {
                    double spacing = copy * (4 + 7 * progress);
                    drawing.PushOpacity(0.32 / copy);
                    drawing.DrawText(centeredText, new Point(origin.X - spacing, origin.Y + spacing));
                    drawing.Pop();
                }
                drawing.DrawText(centeredText, origin);
            }
            else
            {
                drawing.PushClip(new RectangleGeometry(new Rect(width * (1 - progress) / 2, 0, width * progress, height)));
                drawing.DrawText(centeredText, origin);
                drawing.Pop();
            }
            drawing.Pop();
            return;
        }
        double padding = Math.Min(24, width * 0.05);
        double panelWidth = Math.Min(width * 0.9, centeredText.Width + 2 * padding);
        double y = (height - centeredText.Height) / 2;
        drawing.PushOpacity(Fade(age));
        drawing.DrawRoundedRectangle(LyricBackdrop, null,
            new Rect((width - panelWidth) / 2, y - padding, panelWidth, centeredText.Height + 2 * padding), 12, 12);
        if (!karaoke)
            drawing.PushOpacity(0.7 + 0.3 * Ease(age / 0.14));
        drawing.DrawText(centeredText, new Point((width - centeredText.MaxTextWidth) / 2, y));
        if (!karaoke)
            drawing.Pop();
        drawing.Pop();
    }

    private static double Fade(double age) => 1 - Ease((age - 2.65) / (WordLifetimeSeconds - 2.65));

    private static void DrawLink(DrawingContext drawing, Point start, Point end, double growth, SongTheme design)
    {
        Vector direction = end - start;
        const double inset = 9;
        double span = direction.Length - 2 * inset;
        if (span <= 0 || growth <= 0) return;
        int repeats = Math.Max(1, (int)Math.Round(span / 32, MidpointRounding.AwayFromZero));
        double visible = 32 * repeats * growth;
        drawing.PushTransform(new TranslateTransform(start.X, start.Y));
        drawing.PushTransform(new RotateTransform(Math.Atan2(direction.Y, direction.X) * 180 / Math.PI));
        drawing.PushTransform(new TranslateTransform(inset, 0));
        drawing.PushTransform(new ScaleTransform(span / (32 * repeats), 1));
        drawing.PushClip(new RectangleGeometry(new Rect(0, -9, visible, 18)));
        for (int x = 0; x < visible; x += 32)
        {
            drawing.PushTransform(new TranslateTransform(x, 0));
            drawing.DrawDrawing(design.LinkTile);
            drawing.Pop();
        }
        for (int i = 0; i < 5; i++) drawing.Pop();
    }

    private static void DrawStem(DrawingContext drawing, Point start, Point end, double growth)
    {
        Vector direction = end - start;
        double length = direction.Length;
        if (length == 0 || growth <= 0) return;
        drawing.PushTransform(new TranslateTransform(start.X, start.Y));
        drawing.PushTransform(new RotateTransform(Math.Atan2(direction.Y, direction.X) * 180 / Math.PI));
        drawing.PushClip(new RectangleGeometry(new Rect(-2, -24, 2 + length * growth, 48)));
        var curve = new StreamGeometry();
        using (var path = curve.Open())
        {
            path.BeginFigure(new Point(), false, false);
            path.BezierTo(new Point(length / 3, -16), new Point(length * 2 / 3, 16), new Point(length, 0), true, true);
        }
        drawing.DrawGeometry(null, Stem, curve);
        for (int i = 1; i <= 3; i++)
        {
            double t = i * 0.25;
            double sprout = Ease((growth - t) / 0.24);
            if (sprout == 0) continue;
            double y = 48 * t * (1 - t) * (2 * t - 1);
            drawing.PushTransform(new TranslateTransform(length * t, y));
            drawing.PushTransform(new ScaleTransform(sprout, i == 2 ? -sprout : sprout));
            drawing.DrawGeometry(Stem.Brush, null, Thorn);
            drawing.Pop();
            drawing.Pop();
        }
        drawing.Pop();
        drawing.Pop();
        drawing.Pop();
    }

    private static void DrawRose(DrawingContext drawing, Point node, double bloom, Brush[] petals)
    {
        drawing.PushTransform(new TranslateTransform(node.X, node.Y));
        drawing.PushTransform(new ScaleTransform(0.35 + 0.65 * bloom, 0.35 + 0.65 * bloom));
        drawing.DrawGeometry(Stem.Brush, null, Calyx);
        drawing.Pop();
        for (int ring = 0; ring < 3; ring++)
        {
            double open = Ease((bloom - ring * 0.09) / (1 - ring * 0.09));
            double scale = (1 - ring * 0.28) * (0.32 + 0.68 * open);
            int count = 7 - ring;
            for (int i = 0; i < count; i++)
            {
                double angle = i * 360.0 / count + (ring * 0.79 + 0.24 * open) * 180 / Math.PI;
                drawing.PushTransform(new RotateTransform(angle));
                drawing.PushTransform(new ScaleTransform(scale * (0.7 + 0.3 * open), scale));
                drawing.DrawGeometry(petals[ring], null, Petal);
                drawing.DrawGeometry(petals[ring + 1], null, Fold);
                drawing.Pop();
                drawing.Pop();
            }
        }

        double centerScale = 0.5 + 0.5 * bloom;
        drawing.PushTransform(new ScaleTransform(centerScale, centerScale));
        drawing.DrawGeometry(null, petals == Crimson ? CrimsonCenter : SilverCenter, Spiral);
        drawing.Pop();
        drawing.Pop();
    }

    private static Geometry FrozenGeometry(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }

    private FormattedText MakeText(string text, double size, double width) =>
        new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            SongThemes.All[(int)Theme].LyricTypeface, size, WordBrush, stage.Dpi)
        {
            MaxTextWidth = width,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };

    private double Age(int index) => (position - words[index].Start).TotalSeconds;

    private static double Ease(double value)
    {
        double x = Math.Clamp(value, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static DrawingGroup DrawBackground(double width, double height)
    {
        var random = new Random(72);
        var group = new DrawingGroup();
        using (DrawingContext drawing = group.Open())
        {
            for (int i = 0; i < 132; i++)
            {
                double radius = i % 13 == 0 ? 1.45 : 0.65;
                drawing.PushOpacity(i % 13 == 0 ? 0.48 : 0.19);
                drawing.DrawEllipse(StarBrush, null,
                    new Point(random.NextDouble() * width, random.NextDouble() * height), radius, radius);
                drawing.Pop();
            }
        }

        group.Freeze();
        return group;
    }

    private static Brush FrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Brush brush, double width)
    {
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }

    private static Brush MakeGlow()
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(165, 219, 178, 255), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(55, 166, 113, 237), 0.36));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 166, 113, 237), 1));
        brush.Freeze();
        return brush;
    }
}
