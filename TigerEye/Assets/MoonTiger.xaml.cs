using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace TigerEye;

/// <summary>Full figure or head portrait with a separate layer for the irises, eyelids and bell glint.</summary>
public partial class MoonTiger : Viewbox
{
    private readonly EyePair _pair;
    internal bool IsMoving => _pair.HasAnimatedProperties;
    private static readonly Lazy<BitmapSource?> Primary = new(() => Load("Tiger09.png"));
    internal static BitmapSource? Guardian => Primary.Value;
    internal static bool HasBackup => Backup.Value is not null;
    private static readonly Lazy<BitmapSource?> Backup = new(() => Load("Tiger07.png"));

    internal static BitmapSource? LoadScene(WindowScene scene, bool full) => scene == WindowScene.OpenWindow
        ? Load("Advice/OpenWindow.png", full ? 0 : 510)
        : Load($"Window/{scene}.jpg", full ? 0 : 512);

    /// <summary>A null image keeps the live eye demonstration or its original fallback portrait.</summary>
    internal static BitmapSource? Advice(Exercise exercise, bool windowNearby, bool full, bool animate, DateTime local)
    {
        if (exercise == Exercise.Distance && windowNearby)
            return LoadScene(ExerciseGuide.SceneAt(TimeOnly.FromDateTime(local)), full);
        if (!exercise.IsStill() && animate && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast)
            return null;

        // Use individual panels from the original two-row sheet, inside the white dividers.
        var panel = exercise switch
        {
            Exercise.Blink => new Int32Rect(624, 5, 292, 365),
            Exercise.Horizontal => new Int32Rect(624, 517, 292, 365),
            Exercise.Vertical => new Int32Rect(929, 517, 292, 365),
            Exercise.Circle => new Int32Rect(1237, 517, 292, 365),
            _ => Int32Rect.Empty
        };
        return panel.IsEmpty ? Load($"Advice/{exercise}.png", full ? 0 : 510)
            : Load("Advice/EyeCues.png", sourceRect: panel);
    }

    private static BitmapSource? Load(string name, int decodeWidth = 0, Int32Rect sourceRect = default)
    {
        try
        {
            var asset = new BitmapImage();
            asset.BeginInit();
            asset.UriSource = new Uri($"pack://application:,,,/Assets/{name}");
            asset.CacheOption = BitmapCacheOption.OnLoad;
            asset.SourceRect = sourceRect;
            asset.DecodePixelWidth = decodeWidth;
            asset.EndInit();
            asset.Freeze();
            return asset;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or NotSupportedException or FormatException)
        { return null; }
    }

    internal MoonTiger(bool animate, Exercise exercise = Exercise.Horizontal, double seconds = 5, bool fullBody = false, bool eyesOnly = false)
    {
        InitializeComponent();
        AutomationProperties.SetName(this, Strings.T("Белый тигр в лунном свете"));
        bool still = exercise.IsStill();
        Portrait.Source = still ? Backup.Value ?? Guardian : Guardian ?? Backup.Value;
        bool primary = Primary.IsValueCreated && Guardian is not null && ReferenceEquals(Portrait.Source, Guardian);
        if (fullBody)
        {
            Viewport.Width = Artwork.Width;
            Viewport.Height = Artwork.Height;
            // Reserve room above the shoulders and beside the tail while keeping the paws grounded.
            Artwork.RenderTransform = new ScaleTransform(.94, .94, 768, 1024);
        }
        else
        {
            // The two tigers face the viewer from opposite sides of their respective images.
            Canvas.SetLeft(Artwork, primary ? -842 : 0);
            Canvas.SetTop(Artwork, primary ? 0 : -16);
            // Feather the shoulder and back at the portrait edge. Leave the full figure unmasked.
            Viewport.OpacityMask = new RadialGradientBrush
            {
                // The child extends past the clip, so relative coordinates would follow the full image.
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(384, 384), GradientOrigin = new Point(384, 384),
                RadiusX = 384, RadiusY = 384,
                GradientStops = { new GradientStop(Colors.Black, .82), new GradientStop(Colors.Transparent, 1) }
            };
        }
        _pair = new EyePair(this, exercise, seconds, primary && !still ? Guardian : null, eyesOnly)
            { Width = Artwork.Width, Height = Artwork.Height };
        Eyes.Children.Add(_pair);
        if (!animate || !primary || seconds < 3 || still) return;
        Loaded += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged += MotionChanged;
            if (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast) _pair.Play();
        };
        Unloaded += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= MotionChanged;
            _pair.Stop();
        };
    }

    private void MotionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast) _pair.Stop();
    }

    internal void SeekForCheck(double seconds) => _pair.SetValue(EyePair.SecondsProperty, seconds);

    internal void PrepareMotionSample() => _pair.Prepare();

    private TigerRig? _rig;

    private sealed class EyePair(MoonTiger owner, Exercise exercise, double duration, ImageSource? image, bool eyesOnly) : FrameworkElement
    {
        internal static readonly DependencyProperty SecondsProperty = DependencyProperty.Register(
            "Seconds", typeof(double), typeof(EyePair), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender,
                (sender, e) => ((EyePair)sender).MoveBody((double)e.NewValue)));

        private Matrix _head = Matrix.Identity;
        private Vector _bell;
        private bool _playing;

        internal void Prepare()
        {
            _playing = true;
            MoveBody(0);
        }

        private void MoveBody(double time)
        {
            if (image is null || eyesOnly) return;
            var motion = TigerPose.Body(time, duration);
            _head = Matrix.Identity;
            _bell = default;
            if (!_playing && (time <= 0 || time >= duration))
            {
                if (owner._rig != null)
                {
                    // A hidden 3D surface still expands the portrait mask's bounds in WPF.
                    owner.Artwork.Children.Remove(owner._rig.Surface);
                    owner._rig = null;
                }
                owner.Portrait.Visibility = Visibility.Visible;
                return;
            }
            owner._rig ??= new TigerRig(owner.Artwork, image);
            var pose = TigerPose.At(exercise, time, duration);
            _head.RotateAt(pose.X * .085 + motion.Nod * .55, 1226, 441);
            _head.Translate(pose.X * .48, -14 * motion.Nod + pose.Y * .5);
            _bell = new Vector(5 * motion.Tail, -10 * motion.Breath);
            owner._rig.Move(_head, _bell, motion.Breath, motion.Tail, motion.Ear);
            owner.Portrait.Visibility = Visibility.Hidden;
        }
        private static readonly Brush Shadow = new SolidColorBrush(Color.FromRgb(13, 10, 14));
        private static readonly Pen Lash = new(Shadow, 2.6)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        private static readonly Brush Lid = new LinearGradientBrush(Color.FromArgb(60, 127, 105, 99), Color.FromArgb(128, 71, 57, 57), 90);
        private static readonly Brush Shine = new RadialGradientBrush(Color.FromRgb(255, 246, 198), Color.FromArgb(0, 255, 206, 126));

        internal void Play()
        {
            Prepare();
            var clock = new DoubleAnimation(0, duration, TimeSpan.FromSeconds(duration)) { FillBehavior = FillBehavior.Stop };
            Timeline.SetDesiredFrameRate(clock, 30);
            BeginAnimation(SecondsProperty, clock);
        }

        internal void Stop()
        {
            _playing = false;
            BeginAnimation(SecondsProperty, null);
            MoveBody(0);
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (image is null) return;
            var pose = TigerPose.At(exercise, (double)GetValue(SecondsProperty), duration);
            if (!eyesOnly && pose.Glow > 0)
            {
                dc.PushOpacity(pose.Glow * .7);
                dc.DrawEllipse(Shine, null, new Point(1203, 597) + _bell, 32, 32);
                dc.Pop();
            }
            if (pose.X == 0 && pose.Y == 0 && pose.Lid == 0) return;
            dc.PushTransform(new MatrixTransform(_head));
            DrawEye(dc, pose, false);
            DrawEye(dc, pose, true);
            dc.Pop();
        }

        private void DrawEye(DrawingContext dc, TigerPose pose, bool right)
        {
            // Trace each opening independently; the pupil centres are (1154,256) and (1299,255).
            var outside = right ? new Point(1324, 248) : new Point(1128, 249);
            var inside = right ? new Point(1279, 267) : new Point(1174, 268);
            var upper1 = right ? new Point(1308, 240) : new Point(1143, 241);
            var upper2 = right ? new Point(1285, 240) : new Point(1168, 241);
            var lower1 = right ? new Point(1316, 269) : new Point(1136, 270);
            var lower2 = right ? new Point(1298, 274) : new Point(1155, 275);
            if (pose.X != 0 || pose.Y != 0)
            {
                var socket = new StreamGeometry();
                using (var shape = socket.Open())
                {
                    shape.BeginFigure(outside, true, true);
                    shape.BezierTo(upper1, upper2, inside, true, true);
                    shape.BezierTo(lower2, lower1, outside, true, true);
                }
                // Clip both the fixed opening and the moving texture to keep fur outside the socket.
                dc.DrawGeometry(Shadow, null, socket);
                dc.PushClip(socket);
                dc.PushTransform(new TranslateTransform(pose.X * .44, pose.Y * .42));
                dc.PushClip(socket);
                dc.DrawImage(image, new Rect(0, 0, Width, Height));
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            if (pose.Lid <= 0) return;
            var edge1 = upper1 + (lower1 - upper1) * pose.Lid;
            var edge2 = upper2 + (lower2 - upper2) * pose.Lid;
            var cover = new StreamGeometry();
            using (var shape = cover.Open())
            {
                shape.BeginFigure(outside, true, false);
                shape.BezierTo(upper1, upper2, inside, false, false);
                shape.BezierTo(edge2, edge1, outside, true, false);
            }
            // Use this animal's own short facial fur under the soft fold shadow.
            dc.PushClip(cover);
            dc.DrawImage(image, new Rect(right ? 74 : -74, -18, Width, Height));
            dc.Pop();
            dc.DrawGeometry(Lid, Lash, cover);
        }
    }
}
