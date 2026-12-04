using System.Buffers.Binary;
using System.IO;
using System.Linq;
using GUI.Utils;
using ValveKeyValue;
using ValveResourceFormat;
using ValveResourceFormat.Blocks;
using ValveResourceFormat.ResourceTypes;
using ValveResourceFormat.Serialization.KeyValues;

namespace GUI.Types.Viewport;

/// <summary>
/// The triangles of the first level of detail of a compiled model, merged into one vertex and index
/// stream so a single draw setup can show it.
/// </summary>
public sealed class PreviewGeometry
{
    private const int FloatsPerVertex = 6;

    private static readonly string[] DefaultModelCandidates =
    [
        "Tests/Files/necro_archer.vmdl_c",
        "Tests/Files/ctm_sas.vmdl_c",
        "Tests/Files/gem_lich.vmdl_c",
    ];

    private PreviewGeometry(string name, float[] vertices, uint[] indices, (int FirstIndex, int IndexCount)[] draws, Vector3 center, float radius)
    {
        Name = name;
        Vertices = vertices;
        Indices = indices;
        Draws = draws;
        Center = center;
        Radius = radius;
    }

    /// <summary>Gets the display name of the model, which is its file name without the extension.</summary>
    public string Name { get; }

    /// <summary>Gets the interleaved position and normal of every vertex, in model space.</summary>
    public ReadOnlyMemory<float> Vertices { get; }

    /// <summary>Gets the triangle indices into <see cref="Vertices"/>.</summary>
    public ReadOnlyMemory<uint> Indices { get; }

    /// <summary>Gets the index ranges of the draw calls, which bounds each set of material triangles.</summary>
    public ReadOnlyMemory<(int FirstIndex, int IndexCount)> Draws { get; }

    /// <summary>Gets the center of the model bounds, in model space.</summary>
    public Vector3 Center { get; }

    /// <summary>Gets the radius of the model bounds, in model space.</summary>
    public float Radius { get; }

    /// <summary>
    /// Loads a compiled model or mesh and flattens its geometry.
    /// </summary>
    /// <param name="path">Path to a <c>.vmdl_c</c> or <c>.vmesh_c</c> file.</param>
    /// <param name="failure">Why the model could not be loaded.</param>
    /// <returns>The geometry, or null with <paramref name="failure"/> set.</returns>
    public static PreviewGeometry? Load(string path, out string? failure)
    {
        failure = null;

        if (!File.Exists(path))
        {
            failure = $"'{path}' does not exist.";
            return null;
        }

        try
        {
            using var resource = new Resource();
            resource.Read(path);

            var accumulator = new Accumulator();

            switch (resource.DataBlock)
            {
                case Model model:
                    AddModel(model, accumulator);
                    break;
                case Mesh mesh:
                    AddMesh(mesh, accumulator);
                    break;
                default:
                    failure = $"'{path}' holds no model or mesh.";
                    return null;
            }

            if (accumulator.Indices.Count == 0)
            {
                failure = $"'{path}' has no drawable geometry.";
                return null;
            }

            return accumulator.Build(Path.GetFileNameWithoutExtension(path));
        }
        catch (Exception exception) when (exception is InvalidDataException or NotSupportedException or IOException)
        {
            failure = exception.Message;
            return null;
        }
    }

    /// <summary>
    /// Finds the first test model that ships next to this checkout, so a development run shows a model
    /// without a command line argument.
    /// </summary>
    /// <returns>The path of the model, or null when the checkout is not there.</returns>
    public static string? FindDefaultModelPath()
    {
        foreach (var root in (string[])[Directory.GetCurrentDirectory(), AppContext.BaseDirectory])
        {
            foreach (var candidate in DefaultModelCandidates)
            {
                var path = Path.Combine(root, candidate);

                if (File.Exists(path))
                {
                    return path;
                }
            }
        }

        return null;
    }

    private static void AddModel(Model model, Accumulator accumulator)
    {
        var meshes = model.GetEmbeddedMeshesForLod(0).ToArray();

        if (meshes.Length == 0)
        {
            meshes = [.. model.GetEmbeddedMeshes()];
        }

        foreach (var mesh in meshes)
        {
            AddMesh(mesh.Mesh, accumulator);
        }
    }

    private static void AddMesh(Mesh mesh, Accumulator accumulator)
    {
        string? failure = null;

        try
        {
            AddMeshDrawCalls(mesh, accumulator);
        }
        catch (InvalidDataException exception)
        {
            failure = exception.Message;
        }
        catch (NotSupportedException exception)
        {
            failure = exception.Message;
        }

        if (failure != null)
        {
            AppInfo.LogInfo(nameof(PreviewGeometry), $"Skipped mesh '{mesh.Name}': {failure}");
        }
    }

    private static void AddMeshDrawCalls(Mesh mesh, Accumulator accumulator)
    {
        var vbib = mesh.VBIB;
        var positionStreams = new Vector3[]?[vbib.VertexBuffers.Count];
        var normalStreams = new Vector3[]?[vbib.VertexBuffers.Count];

        foreach (var sceneObject in mesh.Data.GetArray("m_sceneObjects") ?? [])
        {
            foreach (var drawCall in sceneObject.GetArray("m_drawCalls") ?? [])
            {
                var indexBufferIndex = (int)drawCall.GetSubCollection("m_indexBuffer").GetUInt32Property("m_hBuffer");

                if (indexBufferIndex >= vbib.IndexBuffers.Count)
                {
                    continue;
                }

                var indexBuffer = vbib.IndexBuffers[indexBufferIndex];
                var startIndex = (int)drawCall.GetUInt32Property("m_nStartIndex");
                var indexCount = drawCall.GetInt32Property("m_nIndexCount");

                if (indexCount <= 0 || startIndex < 0 || startIndex + indexCount > indexBuffer.ElementCount)
                {
                    continue;
                }

                var positionBufferIndex = -1;
                var normalBufferIndex = -1;
                var positionField = default(VBIB.RenderInputLayoutField);
                var normalField = default(VBIB.RenderInputLayoutField);

                foreach (var boundBuffer in drawCall.GetArray("m_vertexBuffers") ?? [])
                {
                    var bufferIndex = (int)boundBuffer.GetUInt32Property("m_hBuffer");

                    if (bufferIndex >= vbib.VertexBuffers.Count)
                    {
                        continue;
                    }

                    var layout = vbib.VertexBuffers[bufferIndex].InputLayoutFields;

                    if (positionBufferIndex < 0 && FindField(layout, "POSITION") is { } position)
                    {
                        positionBufferIndex = bufferIndex;
                        positionField = position;
                    }

                    if (normalBufferIndex < 0 && FindField(layout, "NORMAL") is { } normal)
                    {
                        normalBufferIndex = bufferIndex;
                        normalField = normal;
                    }
                }

                if (positionBufferIndex < 0)
                {
                    continue;
                }

                var positions = positionStreams[positionBufferIndex] ??= ReadPositions(vbib.VertexBuffers[positionBufferIndex], positionField);
                var normals = Array.Empty<Vector3>();

                if (normalBufferIndex >= 0)
                {
                    normals = normalStreams[normalBufferIndex] ??= VBIB.GetNormalTangentArray(vbib.VertexBuffers[normalBufferIndex], normalField).Normals;
                }

                var drawIndices = new uint[indexCount];

                for (var i = 0; i < indexCount; i++)
                {
                    drawIndices[i] = ReadIndex(indexBuffer, startIndex + i);
                }

                accumulator.AddDrawCall(positions, normals, drawIndices, drawCall.GetInt32Property("m_nBaseVertex"));
            }
        }
    }

    private static Vector3[] ReadPositions(VBIB.OnDiskBufferData buffer, VBIB.RenderInputLayoutField field)
    {
        if (field.Format != DXGI_FORMAT.R32G32B32_FLOAT)
        {
            throw new NotSupportedException($"POSITION format {field.Format} is not supported by the viewport.");
        }

        return VBIB.GetVector3AttributeArray(buffer, field);
    }

    private static VBIB.RenderInputLayoutField? FindField(ReadOnlySpan<VBIB.RenderInputLayoutField> layout, string semantic)
    {
        foreach (var field in layout)
        {
            if (field.SemanticName == semantic && field.SemanticIndex == 0)
            {
                return field;
            }
        }

        return null;
    }

    private static uint ReadIndex(VBIB.OnDiskBufferData buffer, int element)
    {
        var offset = element * (int)buffer.ElementSizeInBytes;
        var data = buffer.Data.AsSpan(offset);

        return buffer.ElementSizeInBytes switch
        {
            2 => BinaryPrimitives.ReadUInt16LittleEndian(data),
            4 => BinaryPrimitives.ReadUInt32LittleEndian(data),
            _ => throw new NotSupportedException($"Index size {buffer.ElementSizeInBytes} is not supported by the viewport."),
        };
    }

    private sealed class Accumulator
    {
        private readonly List<uint> indices = [];
        private readonly List<(int FirstIndex, int IndexCount)> draws = [];
        private Vector3 min = new(float.PositiveInfinity);
        private Vector3 max = new(float.NegativeInfinity);

        public List<float> Vertices { get; } = [];
        public List<uint> Indices => indices;

        public void AddDrawCall(ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector3> normals, ReadOnlySpan<uint> drawIndices, int baseVertex)
        {
            var firstIndex = indices.Count;
            var vertexBase = Vertices.Count / FloatsPerVertex;
            var local = new Dictionary<int, uint>(drawIndices.Length);

            foreach (var rawIndex in drawIndices)
            {
                var vertex = baseVertex + (int)rawIndex;

                if ((uint)vertex >= (uint)positions.Length)
                {
                    throw new InvalidDataException($"Vertex {vertex} is outside the position stream of {positions.Length} vertices.");
                }

                if (!local.TryGetValue(vertex, out var index))
                {
                    var position = positions[vertex];
                    var normal = vertex < normals.Length ? normals[vertex] : default;

                    index = (uint)(vertexBase + local.Count);
                    local.Add(vertex, index);

                    Vertices.Add(position.X);
                    Vertices.Add(position.Y);
                    Vertices.Add(position.Z);
                    Vertices.Add(normal.X);
                    Vertices.Add(normal.Y);
                    Vertices.Add(normal.Z);

                    min = Vector3.Min(min, position);
                    max = Vector3.Max(max, position);
                }

                indices.Add(index);
            }

            draws.Add((firstIndex, indices.Count - firstIndex));
        }

        public PreviewGeometry Build(string name)
        {
            var center = (min + max) / 2f;
            var radius = Vector3.Distance(min, max) / 2f;

            return new PreviewGeometry(
                name,
                [.. Vertices],
                [.. indices],
                [.. draws],
                center,
                MathF.Max(radius, 0.01f));
        }
    }
}
