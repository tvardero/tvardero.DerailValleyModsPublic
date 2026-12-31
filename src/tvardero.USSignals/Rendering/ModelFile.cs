using System.Text;
using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>Reader for the .ussm files written by tools/models/export.py.</summary>
internal sealed record ModelFile(IReadOnlyList<ModelPart> Parts, IReadOnlyDictionary<string, Vector3> Mounts)
{
    public static ModelFile Load(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path), Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "USSM" || reader.ReadInt32() != 1)
            throw new InvalidDataException($"Not a version 1 model file: {path}");

        var parts = new ModelPart[reader.ReadInt32()];
        for (var p = 0; p < parts.Length; p++)
        {
            var name = reader.ReadString();
            var material = reader.ReadString();

            var positions = new Vector3[reader.ReadInt32()];
            var normals = new Vector3[positions.Length];
            var uvs = new Vector2[positions.Length];
            for (var i = 0; i < positions.Length; i++)
            {
                positions[i] = ReadVector3(reader);
                normals[i] = ReadVector3(reader);
                uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }

            var triangles = new int[reader.ReadInt32()];
            for (var i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();

            var mesh = new Mesh { name = name, vertices = positions, normals = normals, uv = uvs, triangles = triangles };
            mesh.RecalculateTangents();
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset; // cached for the next world load
            parts[p] = new ModelPart(name, material, mesh);
        }

        var mounts = new Dictionary<string, Vector3>();
        for (var i = reader.ReadInt32(); i > 0; i--) mounts.Add(reader.ReadString(), ReadVector3(reader));

        return new ModelFile(parts, mounts);
    }

    private static Vector3 ReadVector3(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
}

internal sealed record ModelPart(string Name, string Material, Mesh Mesh);
