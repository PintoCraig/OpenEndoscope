using Android.Graphics;
using Android.Opengl;
using Android.OS;
using Android.Views;
using Java.Nio;
using OpenEndoscope.Core;

namespace OpenEndoscope.App.Camera;

/// <summary>
/// Sits between the camera and a view: the camera draws into <see cref="Input"/>, and each frame is
/// copied to the view through a shader that applies <see cref="ColorCorrection"/>. All OpenGL work
/// happens on the renderer's own thread.
/// </summary>
public sealed class EnhanceRenderer : Java.Lang.Object, SurfaceTexture.IOnFrameAvailableListener
{
    private const int SampleWidth = 64, SampleHeight = 48;
    private const int SampleEveryMs = 400;

    private const string VertexShader = """
        attribute vec2 position;
        uniform mat4 transform;
        varying vec2 uv;
        void main() {
            gl_Position = vec4(position, 0.0, 1.0);
            uv = (transform * vec4(position * 0.5 + 0.5, 0.0, 1.0)).xy;
        }
        """;

    // Keep in step with ColorCorrection.Apply, which does the same to saved photos.
    private const string FragmentShader = """
        #extension GL_OES_EGL_image_external : require
        precision mediump float;
        uniform samplerExternalOES frame;
        uniform vec3 gain;
        uniform float black;
        uniform float lift;
        uniform float highlight;
        varying vec2 uv;
        void main() {
            vec3 c = texture2D(frame, uv).rgb;
            float fade = clamp((max(c.r, max(c.g, c.b)) - highlight) / (1.0 - highlight), 0.0, 1.0);
            c *= mix(gain, vec3(1.0), fade);
            c = clamp((c - black) / (1.0 - black), 0.0, 1.0);
            float scale = lift / (1.0 + (lift - 1.0) * dot(c, vec3(0.299, 0.587, 0.114)));
            float largest = max(c.r, max(c.g, c.b));
            if (largest * scale > 1.0) scale = 1.0 / largest;
            gl_FragColor = vec4(c * scale, 1.0);
        }
        """;

    private readonly UvcCamera _camera;
    private readonly HandlerThread _thread = new("enhance");
    private readonly Handler _handler;
    private readonly float[] _transform = new float[16];

    private EGLDisplay? _display;
    private EGLContext? _context;
    private EGLSurface? _window;
    private SurfaceTexture? _texture;
    private FloatBuffer? _quad;
    private int _program;
    private long _sampledAt;
    private ColorCorrection _correction = ColorCorrection.None;
    private bool _released;

    public Surface? Input { get; private set; }

    public EnhanceRenderer(UvcCamera camera, Surface output, int width, int height)
    {
        _camera = camera;
        _thread.Start();
        _handler = new Handler(_thread.Looper!);
        Run(() => Setup(output, width, height));
    }

    public void Resize(int width, int height) => _handler.Post(() => _texture?.SetDefaultBufferSize(width, height));

    public void OnFrameAvailable(SurfaceTexture? surfaceTexture)
    {
        if (!_released) Draw();
    }

    public void Release()
    {
        Run(Teardown);
        _thread.QuitSafely();
    }

    private void Run(Action action)
    {
        using var done = new ManualResetEventSlim();
        _handler.Post(() =>
        {
            try { action(); }
            catch (Exception e) { Android.Util.Log.Error("OpenEndoscope", e.ToString()); }
            finally { done.Set(); }
        });
        done.Wait(TimeSpan.FromSeconds(2));
    }

    private void Setup(Surface output, int width, int height)
    {
        _display = EGL14.EglGetDisplay(EGL14.EglDefaultDisplay);
        var version = new int[2];
        EGL14.EglInitialize(_display, version, 0, version, 1);

        int[] wanted =
        [
            EGL14.EglRedSize, 8, EGL14.EglGreenSize, 8, EGL14.EglBlueSize, 8,
            EGL14.EglRenderableType, EGL14.EglOpenglEs2Bit, EGL14.EglNone,
        ];
        var configs = new EGLConfig[1];
        var count = new int[1];
        EGL14.EglChooseConfig(_display, wanted, 0, configs, 0, 1, count, 0);
        _context = EGL14.EglCreateContext(_display, configs[0], EGL14.EglNoContext,
            [EGL14.EglContextClientVersion, 2, EGL14.EglNone], 0);
        _window = EGL14.EglCreateWindowSurface(_display, configs[0], output, [EGL14.EglNone], 0);
        EGL14.EglMakeCurrent(_display, _window, _window, _context);

        _program = GLES20.GlCreateProgram();
        GLES20.GlAttachShader(_program, Compile(GLES20.GlVertexShader, VertexShader));
        GLES20.GlAttachShader(_program, Compile(GLES20.GlFragmentShader, FragmentShader));
        GLES20.GlLinkProgram(_program);

        // Two triangles covering the whole output.
        float[] corners = [-1, -1, 1, -1, -1, 1, 1, 1];
        _quad = ByteBuffer.AllocateDirect(corners.Length * sizeof(float)).Order(ByteOrder.NativeOrder()!).AsFloatBuffer();
        _quad.Put(corners);
        _quad.Position(0);

        var textures = new int[1];
        GLES20.GlGenTextures(1, textures, 0);
        const int external = GLES11Ext.GlTextureExternalOes;
        GLES20.GlBindTexture(external, textures[0]);
        GLES20.GlTexParameteri(external, GLES20.GlTextureMinFilter, GLES20.GlLinear);
        GLES20.GlTexParameteri(external, GLES20.GlTextureMagFilter, GLES20.GlLinear);
        GLES20.GlTexParameteri(external, GLES20.GlTextureWrapS, GLES20.GlClampToEdge);
        GLES20.GlTexParameteri(external, GLES20.GlTextureWrapT, GLES20.GlClampToEdge);

        _texture = new SurfaceTexture(textures[0]);
        _texture.SetDefaultBufferSize(width, height);
        _texture.SetOnFrameAvailableListener(this, _handler);
        Input = new Surface(_texture);
    }

    private static int Compile(int type, string source)
    {
        var shader = GLES20.GlCreateShader(type);
        GLES20.GlShaderSource(shader, source);
        GLES20.GlCompileShader(shader);
        var status = new int[1];
        GLES20.GlGetShaderiv(shader, GLES20.GlCompileStatus, status, 0);
        if (status[0] == 0) throw new InvalidOperationException(GLES20.GlGetShaderInfoLog(shader));
        return shader;
    }

    private void Draw()
    {
        _texture!.UpdateTexImage();
        _texture.GetTransformMatrix(_transform);

        if (!_camera.AutoEnhance)
        {
            _correction = ColorCorrection.None;
        }
        else if (SystemClock.UptimeMillis() - _sampledAt >= SampleEveryMs)
        {
            _sampledAt = SystemClock.UptimeMillis();
            _correction = _correction.Towards(Sample(), 0.4f);
            _camera.Correction = _correction;
        }

        var size = new int[2];
        EGL14.EglQuerySurface(_display, _window, EGL14.EglWidth, size, 0);
        EGL14.EglQuerySurface(_display, _window, EGL14.EglHeight, size, 1);
        Render(size[0], size[1], _correction);
        EGL14.EglSwapBuffers(_display, _window);
    }

    /// <summary>Draws a small uncorrected copy, never shown, and analyses it.</summary>
    private ColorCorrection Sample()
    {
        Render(SampleWidth, SampleHeight, ColorCorrection.None);
        using var buffer = ByteBuffer.AllocateDirect(SampleWidth * SampleHeight * 4);
        GLES20.GlReadPixels(0, 0, SampleWidth, SampleHeight, GLES20.GlRgba, GLES20.GlUnsignedByte, buffer);
        var bytes = new byte[SampleWidth * SampleHeight * 4];
        buffer.Position(0);
        buffer.Get(bytes);

        var pixels = new int[SampleWidth * SampleHeight];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (bytes[i * 4] << 16) | (bytes[i * 4 + 1] << 8) | bytes[i * 4 + 2];
        }
        return ColorCorrection.Analyze(pixels);
    }

    private void Render(int width, int height, ColorCorrection c)
    {
        GLES20.GlViewport(0, 0, width, height);
        GLES20.GlUseProgram(_program);
        var position = GLES20.GlGetAttribLocation(_program, "position");
        GLES20.GlEnableVertexAttribArray(position);
        GLES20.GlVertexAttribPointer(position, 2, GLES20.GlFloat, false, 0, _quad);
        GLES20.GlUniformMatrix4fv(Uniform("transform"), 1, false, _transform, 0);
        GLES20.GlUniform3f(Uniform("gain"), c.Red, c.Green, c.Blue);
        GLES20.GlUniform1f(Uniform("black"), c.Black);
        GLES20.GlUniform1f(Uniform("lift"), c.Lift);
        GLES20.GlUniform1f(Uniform("highlight"), ColorCorrection.HighlightStart);
        GLES20.GlDrawArrays(GLES20.GlTriangleStrip, 0, 4);
    }

    private int Uniform(string name) => GLES20.GlGetUniformLocation(_program, name);

    private void Teardown()
    {
        _released = true;
        Input?.Release();
        _texture?.Release();
        if (_display is null) return;
        EGL14.EglMakeCurrent(_display, EGL14.EglNoSurface, EGL14.EglNoSurface, EGL14.EglNoContext);
        if (_window is not null) EGL14.EglDestroySurface(_display, _window);
        if (_context is not null) EGL14.EglDestroyContext(_display, _context);
    }
}
