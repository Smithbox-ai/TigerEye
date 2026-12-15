using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace TigerEye;

/// <summary>Articulated relief for Tiger09. Texture coordinates stay fixed while weighted joints move.</summary>
internal sealed class TigerRig
{
    private const int Columns = 72, Rows = 48;
    private const int VertexCount = (Columns + 1) * (Rows + 1);
    private const double Distance = 2400;
    private readonly MeshGeometry3D _mesh = new();
    private readonly Joint[] _joints = new Joint[VertexCount];
    private Point3DCollection _back = new(VertexCount);
    // Let the shoulders rise above the original texture bounds without clipping the fur.
    private const int Margin = 64;
    internal Viewport3D Surface { get; } = new() { Width = 1536 + 2 * Margin, Height = 1024 + 2 * Margin, IsHitTestVisible = false };

    private readonly record struct Joint(Point Rest, double Depth, double Rib, double Head,
        double Ear, double Tail, double Bell);

    internal TigerRig(Canvas artwork, ImageSource image)
    {
        Canvas.SetTop(Surface, -Margin);
        Canvas.SetLeft(Surface, -Margin);
        Surface.Camera = new PerspectiveCamera(new Point3D(0, 0, Distance), new Vector3D(0, 0, -1),
            new Vector3D(0, 1, 0), 360 / Math.PI * Math.Atan(Surface.Width / 2 / Distance));
        // The illustration already includes its own lighting. Use one ambient light and a
        // prefiltered texture so individual hairs do not shimmer as the animal moves.
        var texture = new System.Windows.Media.Imaging.TransformedBitmap(
            (System.Windows.Media.Imaging.BitmapSource)image, new ScaleTransform(.5, .5));
        var material = new DiffuseMaterial(new ImageBrush(texture) { Stretch = Stretch.Fill });
        Surface.Children.Add(new ModelVisual3D { Content = new AmbientLight(Colors.White) });
        material.Freeze();
        for (int row = 0; row <= Rows; row++)
        for (int col = 0; col <= Columns; col++)
        {
            double u = (double)col / Columns, v = (double)row / Rows;
            int i = row * (Columns + 1) + col;
            _joints[i] = Bind(1536 * u, 1024 * v);
            _mesh.TextureCoordinates.Add(new Point(u, v));
            if (row == Rows || col == Columns) continue;
            int below = i + Columns + 1;
            _mesh.TriangleIndices.Add(i); _mesh.TriangleIndices.Add(below); _mesh.TriangleIndices.Add(i + 1);
            _mesh.TriangleIndices.Add(i + 1); _mesh.TriangleIndices.Add(below); _mesh.TriangleIndices.Add(below + 1);
        }
        _mesh.TriangleIndices.Freeze();
        _mesh.TextureCoordinates.Freeze();
        _mesh.Positions = new Point3DCollection(VertexCount);
        Surface.Children.Add(new ModelVisual3D { Content = new GeometryModel3D(_mesh, material) });
        artwork.Children.Insert(1, Surface);
    }

    // Bind once in source pixels. The face is rigid through both eye sockets and the feet have no weight.
    private static Joint Bind(double x, double y)
    {
        static double Ramp(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
        double Zone(double cx, double cy, double rx, double ry) =>
            Ramp(1 - Math.Pow((x - cx) / rx, 2) - Math.Pow((y - cy) / ry, 2));
        double head = Ramp((x - 760) / 170) * Ramp((632 - y) / 157);
        double rib = Ramp((x - 285) / 360) * Ramp((888 - y) / 480);
        double tail = Ramp((343 - x) / 190) * Ramp((491 - y) / 110);
        double ear = Zone(1060, 110, 102, 113);
        double bell = Zone(1218, 608, 144, 164);
        return new(new Point(x, y), 185 * head + 105 * rib, rib, head, ear, tail, bell);
    }

    internal void Move(Matrix head, Vector pendant, double breath, double tail, double ear)
    {
        // A single frame's positions exceed the large-object threshold. Refill only the
        // detached collection, then notify WPF once by swapping the two buffers.
        _back.Clear();
        foreach (var j in _joints)
        {
            var p = j.Rest;
            double lift = breath * j.Rib;
            var shoulder = new Vector((p.X - 870) * .026, -20) * lift;
            var delta = shoulder * (1 - j.Head) + (head.Transform(p) - p) * j.Head;
            delta += (pendant - delta) * j.Bell;
            delta += new Vector(-13, 9) * (ear * j.Ear) + new Vector(12, -32) * (tail * j.Tail);
            // Compensate perspective at rest so the texture aligns with the flat fallback exactly.
            double scale = 1 - j.Depth / Distance;
            double depth = j.Depth + 32 * lift * (1 - j.Head) + 60 * tail * j.Tail;
            _back.Add(new Point3D((p.X + delta.X - 768) * scale, (512 - p.Y - delta.Y) * scale, depth));
        }
        var previous = _mesh.Positions;
        _mesh.Positions = _back;
        _back = previous;
    }
}
