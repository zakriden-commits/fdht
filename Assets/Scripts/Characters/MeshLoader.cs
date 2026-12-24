using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Loads the custom NMESH binary format produced by Tools/gen_models.py:
/// skinned vertices (pos, uv, 4 bone weights), bone hierarchy with rest
/// local transforms and triangle indices. Cached per character id.
/// </summary>
public static class MeshLoader
{
    public class BoneDef
    {
        public string Name;
        public int Parent;
        public Vector3 RestLocalPos;
        public Quaternion RestLocalRot;
    }

    public class MeshData
    {
        public Mesh Mesh;
        public BoneDef[] Bones;
    }

    private static readonly Dictionary<string, MeshData> Cache = new Dictionary<string, MeshData>();

    public static MeshData Load(string id)
    {
        if (Cache.TryGetValue(id, out MeshData cached)) return cached;
        TextAsset ta = Resources.Load<TextAsset>("Models/" + id);
        if (ta == null) throw new Exception("Mesh not found: Models/" + id);
        MeshData data = Parse(ta.bytes);
        Cache[id] = data;
        return data;
    }

    private static MeshData Parse(byte[] bytes)
    {
        using (var ms = new MemoryStream(bytes))
        using (var r = new BinaryReader(ms))
        {
            string magic = System.Text.Encoding.ASCII.GetString(r.ReadBytes(8));
            if (!magic.StartsWith("NMESH")) throw new Exception("Bad NMESH magic: " + magic);
            int version = r.ReadInt32();
            int boneCount = r.ReadInt32();
            int vertCount = r.ReadInt32();
            int triCount = r.ReadInt32();
            if (version != 1) throw new Exception("NMESH version " + version);

            var bones = new BoneDef[boneCount];
            for (int i = 0; i < boneCount; i++)
            {
                int len = r.ReadByte();
                string name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(len));
                int parent = r.ReadInt32();
                var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var rot = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                bones[i] = new BoneDef { Name = name, Parent = parent, RestLocalPos = pos, RestLocalRot = rot };
            }

            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var weights = new BoneWeight[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                verts[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                uvs[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                int b0 = r.ReadByte(), b1 = r.ReadByte(), b2 = r.ReadByte(), b3 = r.ReadByte();
                float w0 = r.ReadSingle(), w1 = r.ReadSingle(), w2 = r.ReadSingle(), w3 = r.ReadSingle();
                weights[i] = new BoneWeight
                {
                    boneIndex0 = b0, weight0 = w0,
                    boneIndex1 = b1, weight1 = w1,
                    boneIndex2 = b2, weight2 = w2,
                    boneIndex3 = b3, weight3 = w3
                };
            }
            var indices = new int[triCount * 3];
            for (int i = 0; i < indices.Length; i++) indices[i] = r.ReadInt32();

            var mesh = new Mesh { name = "NMESH" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.boneWeights = weights;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return new MeshData { Mesh = mesh, Bones = bones };
        }
    }
}
