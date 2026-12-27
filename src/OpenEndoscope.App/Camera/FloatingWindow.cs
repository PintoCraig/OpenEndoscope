using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using Com.Serenegiant.Widget;
using AndroidView = Android.Views.View;

namespace OpenEndoscope.App.Camera;

/// <summary>A small draggable live preview that stays on top of other apps. Tap it to return.</summary>
public static class FloatingWindow
{
    private static FrameLayout? _root;

    public static bool IsAllowed => Android.Provider.Settings.CanDrawOverlays(Android.App.Application.Context);

    /// <summary>Opens the Android screen where the user allows drawing over other apps.</summary>
    public static void AskPermission()
    {
        var context = Android.App.Application.Context;
        var intent = new Intent(Android.Provider.Settings.ActionManageOverlayPermission,
            Android.Net.Uri.Parse("package:" + context.PackageName));
        context.StartActivity(intent.AddFlags(ActivityFlags.NewTask));
    }

    public static void Show(UvcCamera camera)
    {
        if (_root is not null || !IsAllowed) return;

        var context = Android.App.Application.Context;
        var manager = Manager(context);
        var width = context.Resources!.DisplayMetrics!.WidthPixels * 2 / 5;

        var preview = new AspectRatioTextureView(context);
        preview.SurfaceTextureListener = new SurfaceFeed(camera, preview);

        var close = new TextView(context) { Text = "✕", TextSize = 18 };
        close.SetTextColor(Android.Graphics.Color.White);
        close.SetBackgroundColor(Android.Graphics.Color.Argb(160, 0, 0, 0));
        close.SetPadding(24, 8, 24, 8);
        close.Click += (_, _) => Hide();

        _root = new FrameLayout(context);
        _root.SetBackgroundColor(Android.Graphics.Color.Black);
        _root.AddView(preview, new FrameLayout.LayoutParams(width, ViewGroup.LayoutParams.WrapContent));
        _root.AddView(close, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Top | GravityFlags.Right));

        var layout = new WindowManagerLayoutParams(
            width, ViewGroup.LayoutParams.WrapContent, WindowManagerTypes.ApplicationOverlay,
            WindowManagerFlags.NotFocusable, Format.Translucent)
        {
            Gravity = GravityFlags.Top | GravityFlags.Left,
            X = 40,
            Y = 200,
        };
        _root.SetOnTouchListener(new Drag(manager, layout));
        manager.AddView(_root, layout);
    }

    public static void Hide()
    {
        if (_root is null) return;
        Manager(Android.App.Application.Context).RemoveView(_root);
        _root = null;
    }

    private static IWindowManager Manager(Context context) =>
        Android.Runtime.Extensions.JavaCast<IWindowManager>(context.GetSystemService(Context.WindowService)!)!;

    private sealed class Drag(IWindowManager manager, WindowManagerLayoutParams layout)
        : Java.Lang.Object, AndroidView.IOnTouchListener
    {
        private float _startX, _startY;
        private int _originX, _originY;
        private bool _moved;

        public bool OnTouch(AndroidView? view, MotionEvent? e)
        {
            if (view is null || e is null) return false;
            switch (e.Action)
            {
                case MotionEventActions.Down:
                    (_startX, _startY) = (e.RawX, e.RawY);
                    (_originX, _originY) = (layout.X, layout.Y);
                    _moved = false;
                    break;
                case MotionEventActions.Move:
                    var (dx, dy) = (e.RawX - _startX, e.RawY - _startY);
                    _moved |= Math.Abs(dx) > 16 || Math.Abs(dy) > 16;
                    layout.X = _originX + (int)dx;
                    layout.Y = _originY + (int)dy;
                    manager.UpdateViewLayout(view, layout);
                    break;
                case MotionEventActions.Up when !_moved:
                    var context = view.Context!;
                    var open = new Intent(context, typeof(MainActivity));
                    context.StartActivity(open.AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop));
                    break;
            }
            return true;
        }
    }
}
