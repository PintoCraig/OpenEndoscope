using Android.App;
using Android.Runtime;
using Com.Serenegiant.Utils;

namespace OpenEndoscope.App;

[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    public override void OnCreate()
    {
        UVCUtils.Init(this);
        base.OnCreate();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
