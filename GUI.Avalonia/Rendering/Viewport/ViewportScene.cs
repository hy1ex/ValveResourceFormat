using GUI.Types.Viewport;
using GUI.Utils;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using Vector3 = System.Numerics.Vector3;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// The scene a viewport draws: a model on a turntable, or a stand-in mesh when no model could be
/// loaded, with an orbit camera.
/// </summary>
internal sealed class ViewportScene : IDisposable
{
    private const string VertexShaderSource = """
        #version 460 core
        layout (location = 0) in vec3 aPosition;
        layout (location = 1) in vec3 aNormal;

        uniform mat4 uModelViewProjection;
        uniform mat4 uModel;

        out vec3 vNormal;
        out vec3 vPosition;

        void main()
        {
            vec4 world = uModel * vec4(aPosition, 1.0);
            vPosition = world.xyz;
            vNormal = mat3(uModel) * aNormal;
            gl_Position = uModelViewProjection * vec4(aPosition, 1.0);
        }
        """;

    private const string FragmentShaderSource = """
        #version 460 core
        in vec3 vNormal;
        in vec3 vPosition;

        out vec4 fragColor;

        void main()
        {
            vec3 normal = normalize(vNormal);

            // Streams without normals get one from the triangle facing
            if (length(vNormal) < 1e-5)
            {
                normal = normalize(cross(dFdx(vPosition), dFdy(vPosition)));
            }

            vec3 lightDirection = normalize(vec3(0.4, 0.85, 0.5));
            float diffuse = abs(dot(normal, lightDirection));
            float rim = pow(1.0 - abs(dot(normal, normalize(-vPosition))), 3.0);

            vec3 color = vec3(0.62, 0.66, 0.72) * (0.28 + 0.8 * diffuse) + vec3(0.10, 0.13, 0.18) * rim;
            fragColor = vec4(pow(color, vec3(1.0 / 2.2)), 1.0);
        }
        """;

    private readonly PreviewGeometry? model;

    private int program;
    private int vertexArray;
    private int vertexBuffer;
    private int indexBuffer;
    private (int FirstIndex, int IndexCount)[] draws = [];
    private int modelViewProjectionLocation = -1;
    private int modelLocation = -1;

    private float yaw = 0.6f;
    private float pitch = 0.25f;
    private float distance = 3.4f;
    private float minDistance = 1.6f;
    private float maxDistance = 12f;
    private float nearPlane = 0.1f;
    private float farPlane = 100f;

    /// <summary>Initializes a new instance of the <see cref="ViewportScene"/> class.</summary>
    /// <param name="model">Geometry to draw, or null to draw the stand-in mesh.</param>
    public ViewportScene(PreviewGeometry? model) => this.model = model;

    /// <summary>Builds the GPU resources; the calling context must be current.</summary>
    public void Initialize()
    {
        program = CreateProgram(VertexShaderSource, FragmentShaderSource);

        modelViewProjectionLocation = GL.GetUniformLocation(program, "uModelViewProjection");
        modelLocation = GL.GetUniformLocation(program, "uModel");

        vertexArray = GL.GenVertexArray();

        if (model != null)
        {
            InitializeModel(model);
            return;
        }

        CreateKnot(out var vertices, out var indices);
        Upload(vertices, indices, [(0, indices.Length)]);
    }

    /// <summary>Turns the camera around the model.</summary>
    /// <param name="deltaX">Horizontal drag in pixels.</param>
    /// <param name="deltaY">Vertical drag in pixels.</param>
    public void Orbit(float deltaX, float deltaY)
    {
        yaw += deltaX * 0.01f;
        pitch = Math.Clamp(pitch + (deltaY * 0.01f), -1.35f, 1.35f);
    }

    /// <summary>Moves the camera towards or away from the model.</summary>
    /// <param name="delta">Wheel delta, positive zooms out.</param>
    public void Zoom(float delta)
    {
        distance = Math.Clamp(distance * (1f + (delta * 0.001f)), minDistance, maxDistance);
    }

    /// <summary>Draws one frame into the currently bound framebuffer.</summary>
    /// <param name="width">Target width in pixels.</param>
    /// <param name="height">Target height in pixels.</param>
    /// <param name="seconds">Seconds since the viewport started, which spins the model.</param>
    public void Render(int width, int height, double seconds)
    {
        GL.Viewport(0, 0, width, height);
        GL.ClearColor(0.11f, 0.12f, 0.14f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        GL.Enable(EnableCap.DepthTest);

        // A model has no guaranteed winding, and its back faces are better seen than culled
        if (model == null)
        {
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
        }
        else
        {
            GL.Disable(EnableCap.CullFace);
        }

        var source = Matrix4x4.Identity;

        if (model != null)
        {
            source = Matrix4x4.CreateTranslation(-model.Center.X, -model.Center.Y, -model.Center.Z) * Matrix4x4.CreateRotationX(-MathF.PI / 2f);
        }

        var spin = Matrix4x4.CreateRotationY((float)seconds * 0.7f);
        var tilt = Matrix4x4.CreateRotationX(0.15f);
        var modelMatrix = source * spin * tilt;

        var eye = new Vector3(
            distance * MathF.Cos(pitch) * MathF.Sin(yaw),
            distance * MathF.Sin(pitch),
            distance * MathF.Cos(pitch) * MathF.Cos(yaw));

        var view = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 4f, width / (float)height, nearPlane, farPlane);
        var modelViewProjection = modelMatrix * view * projection;

        GL.UseProgram(program);

        var mvp = ToOpenGlMatrix(modelViewProjection);
        GL.UniformMatrix4(modelViewProjectionLocation, transpose: false, ref mvp);

        var modelUniform = ToOpenGlMatrix(modelMatrix);
        GL.UniformMatrix4(modelLocation, transpose: false, ref modelUniform);

        GL.BindVertexArray(vertexArray);

        foreach (var (firstIndex, indexCount) in draws)
        {
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, (nint)(firstIndex * sizeof(uint)));
        }

        GL.BindVertexArray(0);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (program != 0)
        {
            GL.DeleteProgram(program);
            program = 0;
        }

        if (vertexBuffer != 0)
        {
            GL.DeleteBuffer(vertexBuffer);
            vertexBuffer = 0;
        }

        if (indexBuffer != 0)
        {
            GL.DeleteBuffer(indexBuffer);
            indexBuffer = 0;
        }

        if (vertexArray != 0)
        {
            GL.DeleteVertexArray(vertexArray);
            vertexArray = 0;
        }
    }

    private void InitializeModel(PreviewGeometry model)
    {
        distance = model.Radius * 2.6f;
        minDistance = model.Radius * 1.3f;
        maxDistance = model.Radius * 8f;
        nearPlane = MathF.Max(0.001f, model.Radius / 100f);
        farPlane = MathF.Max(1f, model.Radius * 20f);

        Upload(model.Vertices.Span, model.Indices.Span, model.Draws.Span);
    }

    private void Upload(ReadOnlySpan<float> vertexData, ReadOnlySpan<uint> indexData, ReadOnlySpan<(int FirstIndex, int IndexCount)> drawRanges)
    {
        GL.BindVertexArray(vertexArray);

        vertexBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, vertexBuffer);
        GL.BufferData(BufferTarget.ArrayBuffer, vertexData.Length * sizeof(float), vertexData.ToArray(), BufferUsageHint.StaticDraw);

        indexBuffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, indexBuffer);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indexData.Length * sizeof(uint), indexData.ToArray(), BufferUsageHint.StaticDraw);

        const int stride = 6 * sizeof(float);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, normalized: false, stride, 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, normalized: false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(1);

        GL.BindVertexArray(0);
        draws = [.. drawRanges];
    }

    /// <summary>
    /// Builds a two-three torus knot: a tube swept along a knotted curve, with per-vertex normals.
    /// </summary>
    private static void CreateKnot(out float[] vertices, out uint[] indices)
    {
        const int CurveSegments = 240;
        const int TubeSegments = 24;
        const float TubeRadius = 0.3f;

        var vertexList = new List<float>((CurveSegments + 1) * (TubeSegments + 1) * 6);
        var indexList = new List<uint>(CurveSegments * TubeSegments * 6);

        for (var i = 0; i <= CurveSegments; i++)
        {
            var t = MathF.Tau * i / CurveSegments;
            var center = Curve(t);
            var tangent = Vector3.Normalize(Curve(t + 0.001f) - Curve(t - 0.001f));
            var helper = MathF.Abs(tangent.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
            var normal = Vector3.Normalize(Vector3.Cross(tangent, helper));
            var binormal = Vector3.Cross(tangent, normal);

            for (var j = 0; j <= TubeSegments; j++)
            {
                var angle = MathF.Tau * j / TubeSegments;
                var offset = (normal * MathF.Cos(angle)) + (binormal * MathF.Sin(angle));
                var position = center + (offset * TubeRadius);

                vertexList.Add(position.X);
                vertexList.Add(position.Y);
                vertexList.Add(position.Z);
                vertexList.Add(offset.X);
                vertexList.Add(offset.Y);
                vertexList.Add(offset.Z);
            }
        }

        for (var i = 0; i < CurveSegments; i++)
        {
            for (var j = 0; j < TubeSegments; j++)
            {
                var current = (uint)((i * (TubeSegments + 1)) + j);
                var next = (uint)(((i + 1) * (TubeSegments + 1)) + j);

                indexList.Add(current);
                indexList.Add(next);
                indexList.Add(current + 1);

                indexList.Add(current + 1);
                indexList.Add(next);
                indexList.Add(next + 1);
            }
        }

        vertices = [.. vertexList];
        indices = [.. indexList];
    }

    private static Vector3 Curve(float t)
    {
        var radius = MathF.Cos(3f * t) + 2f;
        return new Vector3(radius * MathF.Cos(2f * t), radius * MathF.Sin(2f * t), -MathF.Sin(3f * t)) * 0.52f;
    }

    // GL reads uniforms column first, and core profile refuses a transposed upload, so transpose here
    private static Matrix4 ToOpenGlMatrix(Matrix4x4 matrix) => new(
        matrix.M11, matrix.M21, matrix.M31, matrix.M41,
        matrix.M12, matrix.M22, matrix.M32, matrix.M42,
        matrix.M13, matrix.M23, matrix.M33, matrix.M43,
        matrix.M14, matrix.M24, matrix.M34, matrix.M44);

    private static int CreateProgram(string vertexSource, string fragmentSource)
    {
        var vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
        var fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);

        var program = GL.CreateProgram();
        GL.AttachShader(program, vertexShader);
        GL.AttachShader(program, fragmentShader);
        GL.LinkProgram(program);
        GL.GetProgramInfoLog(program, out var log);

        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);

        if (!string.IsNullOrWhiteSpace(log))
        {
            AppInfo.LogInfo(nameof(ViewportScene), $"Viewport program: {log.Trim()}");
        }

        return program;
    }

    private static int CompileShader(ShaderType type, string source)
    {
        var shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);
        GL.GetShaderInfoLog(shader, out var log);

        if (!string.IsNullOrWhiteSpace(log))
        {
            throw new InvalidOperationException($"Viewport {type} shader failed: {log.Trim()}");
        }

        return shader;
    }
}
