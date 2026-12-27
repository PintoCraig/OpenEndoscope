using OpenEndoscope.Core;

namespace OpenEndoscope.App.Pages;

/// <summary>A round knob: drag around it to set an angle.</summary>
public class AngleDial : GraphicsView, IDrawable
{
    private double _angle;

    public AngleDial()
    {
        Drawable = this;
        WidthRequest = HeightRequest = 170;
        StartInteraction += (_, e) => Point(e.Touches[0]);
        DragInteraction += (_, e) => Point(e.Touches[0]);
    }

    public event Action<double>? AngleChanged;

    public double Angle
    {
        get => _angle;
        set
        {
            _angle = value;
            Invalidate();
            AngleChanged?.Invoke(value);
        }
    }

    private void Point(PointF touch)
    {
        var degrees = Math.Round(Angles.FromOffset(touch.X - Width / 2, touch.Y - Height / 2));
        // Snap to the right angles, which are otherwise hard to hit.
        var nearest = Math.Round(degrees / 90) * 90;
        Angle = Angles.Normalize(Math.Abs(degrees - nearest) <= 4 ? nearest : degrees);
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var centre = rect.Center;
        var radius = Math.Min(rect.Width, rect.Height) / 2 - 8;

        canvas.FillColor = Color.FromArgb("#B0000000");
        canvas.FillCircle(centre, radius);
        canvas.StrokeColor = Colors.White;
        canvas.StrokeSize = 2;
        canvas.DrawCircle(centre, radius);
        for (var tick = 0; tick < 360; tick += 30)
        {
            canvas.DrawLine(At(centre, radius - (tick % 90 == 0 ? 14 : 7), tick), At(centre, radius, tick));
        }

        canvas.FillColor = Color.FromArgb("#FFB300");
        canvas.FillCircle(At(centre, radius - 24, _angle), 10);
        canvas.FontColor = Colors.White;
        canvas.FontSize = 22;
        canvas.DrawString($"{_angle:0}°", rect, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    private static PointF At(PointF centre, float radius, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new PointF(centre.X + radius * (float)Math.Sin(radians), centre.Y - radius * (float)Math.Cos(radians));
    }
}
