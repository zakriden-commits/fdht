using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A living character: bone hierarchy + SkinnedMeshRenderer driven by
/// PoseEngine, optional physics ragdoll, swappable facial expression textures.
/// </summary>
public class CharacterInstance : MonoBehaviour
{
    public string Id { get; private set; }
    public Transform[] BoneTransforms { get; private set; }
    public Dictionary<string, Transform> Bones { get; private set; } = new Dictionary<string, Transform>();
    public Dictionary<string, Vector3> RestLocalPos { get; private set; } = new Dictionary<string, Vector3>();
    public SkinnedMeshRenderer Renderer { get; private set; }
    public PoseEngine Pose { get; private set; }
    public RagdollController Ragdoll { get; private set; }

    private Material _material;
    private string _expression;
    private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();

    public static CharacterInstance Create(string id, Transform parent, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("Fighter_" + id);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = rotation;
        var inst = go.AddComponent<CharacterInstance>();
        inst.Build(id);
        return inst;
    }

    private void Build(string id)
    {
        Id = id;
        MeshLoader.MeshData data = MeshLoader.Load(id);
        var tb = new Transform[data.Bones.Length];
        for (int i = 0; i < data.Bones.Length; i++)
        {
            var bd = data.Bones[i];
            var go = new GameObject(bd.Name);
            var t = go.transform;
            t.localPosition = bd.RestLocalPos;
            t.localRotation = bd.RestLocalRot;
            if (bd.Parent >= 0) t.SetParent(tb[bd.Parent], false);
            else t.SetParent(transform, false);
            tb[i] = t;
            Bones[bd.Name] = t;
            RestLocalPos[bd.Name] = bd.RestLocalPos;
        }
        BoneTransforms = tb;

        // bindposes from rest world matrices
        var bind = new Matrix4x4[tb.Length];
        var worlds = new Matrix4x4[tb.Length];
        for (int i = 0; i < tb.Length; i++)
        {
            var bd = data.Bones[i];
            Matrix4x4 local = Matrix4x4.TRS(bd.RestLocalPos, bd.RestLocalRot, Vector3.one);
            worlds[i] = bd.Parent >= 0 ? worlds[bd.Parent] * local : local;
            bind[i] = worlds[i].inverse;
        }

        var mesh = new Mesh();
        mesh.name = "skinned_" + id;
        mesh.vertices = data.Mesh.vertices;
        mesh.uv = data.Mesh.uv;
        mesh.boneWeights = data.Mesh.boneWeights;
        mesh.triangles = data.Mesh.triangles;
        mesh.normals = data.Mesh.normals;
        mesh.bounds = data.Mesh.bounds;
        mesh.bindposes = bind;

        var smrGo = new GameObject("Body");
        smrGo.transform.SetParent(transform, false);
        Renderer = smrGo.AddComponent<SkinnedMeshRenderer>();
        Renderer.sharedMesh = mesh;
        Renderer.bones = tb;
        Renderer.rootBone = tb[0];
        Renderer.updateWhenOffscreen = true;
        Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        Renderer.receiveShadows = true;

        _material = new Material(Shader.Find("Standard"));
        _material.SetFloat("_Glossiness", 0.32f);
        _material.SetFloat("_Metallic", 0.0f);
        Renderer.material = _material;
        SetExpression("base");

        Pose = new PoseEngine(this);
        Ragdoll = gameObject.AddComponent<RagdollController>();
        Ragdoll.Init(this);
    }

    public Transform Bone(string name)
    {
        return Bones.TryGetValue(name, out Transform t) ? t : null;
    }

    public void SetExpression(string variant)
    {
        if (variant == _expression) return;
        _expression = variant;
        string texName = Id + (variant == "base" ? "" : "_" + variant);
        if (!TexCache.TryGetValue(texName, out Texture2D tex))
        {
            tex = Resources.Load<Texture2D>("Textures/" + texName);
            if (tex != null) TexCache[texName] = tex;
        }
        if (tex != null && _material != null)
        {
            _material.mainTexture = tex;
            _material.SetTexture("_MainTex", tex);
        }
    }

    public string Expression => _expression;

    /// World position helper for effects (fist / head anchors).
    public Vector3 FistWorld(bool left)
    {
        Transform w = Bone(left ? "wristL" : "wristR");
        return w != null ? w.position + w.forward * 0.12f : transform.position;
    }

    public Vector3 HeadWorld()
    {
        Transform h = Bone("head");
        return h != null ? h.position + Vector3.up * 0.12f : transform.position + Vector3.up * 1.7f;
    }

    public Vector3 ChestWorld()
    {
        Transform c = Bone("chest");
        return c != null ? c.position : transform.position + Vector3.up * 1.35f;
    }

    public void Dispose()
    {
        if (Ctx.PoseHost != null && Pose != null) Ctx.PoseHost.Unregister(Pose);
        if (Renderer != null)
        {
            if (Renderer.sharedMesh != null) Destroy(Renderer.sharedMesh);
            if (_material != null) Destroy(_material);
        }
        Destroy(gameObject);
    }
}
