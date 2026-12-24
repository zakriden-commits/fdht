using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the enclosed office ring arena and the hospital room.
/// Ring platform top is at y = PlatformTopY; fighters stand there.
/// </summary>
public class ArenaBuilder : MonoBehaviour
{
    public const float PlatformTopY = 0.56f;
    public const float RingHalfX = 3.3f;

    public GameObject ArenaGroup { get; private set; }
    public GameObject HospitalGroup { get; private set; }
    public Material EcgMaterial { get; private set; }

    private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();
    private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>();

    private Material Mat(Color c, float gloss = 0.4f)
    {
        string key = $"{c.r:F2}_{c.g:F2}_{c.b:F2}_{gloss:F2}";
        if (_matCache.TryGetValue(key, out Material m)) return m;
        m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", 0.05f);
        _matCache[key] = m;
        return m;
    }

    private Material TexMat(string texName, float gloss = 0.5f, Color tint = default(Color))
    {
        string key = "tex_" + texName + gloss;
        if (_matCache.TryGetValue(key, out Material m)) return m;
        if (!_texCache.TryGetValue(texName, out Texture2D tex))
        {
            tex = Resources.Load<Texture2D>("Textures/" + texName);
            _texCache[texName] = tex;
        }
        m = new Material(Shader.Find("Standard"));
        if (tex != null) m.mainTexture = tex;
        if (tint != default(Color)) m.color = tint;
        m.SetFloat("_Glossiness", gloss);
        _matCache[key] = m;
        return m;
    }

    private GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 rot = default(Vector3), bool shadow = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        if (rot != default(Vector3)) go.transform.localEulerAngles = rot;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadow = true;
        return go;
    }

    private GameObject Cyl(Transform parent, string name, Vector3 pos, float radius, float height, Material mat, Vector3 rot = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        if (rot != default(Vector3)) go.transform.localEulerAngles = rot;
        go.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        r.receiveShadow = true;
        return go;
    }

    private GameObject Plane(Transform parent, string name, Vector3 pos, Vector2 size, Material mat, Vector3 rot = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        if (rot != default(Vector3)) go.transform.localEulerAngles = rot;
        go.transform.localScale = new Vector3(size.x, 1f, size.y);
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadow = true;
        return go;
    }

    public void Build()
    {
        ArenaGroup = new GameObject("ArenaGroup");
        ArenaGroup.transform.SetParent(transform, false);
        HospitalGroup = new GameObject("HospitalGroup");
        HospitalGroup.transform.SetParent(transform, false);
        BuildRing();
        BuildOffice();
        BuildHospital();
        HospitalGroup.SetActive(false);
    }

    private void BuildRing()
    {
        var g = ArenaGroup;
        // office floor
        Material floorMat = TexMat("office_floor", 0.35f, new Color(0.75f, 0.72f, 0.68f));
        Plane(g, "OfficeFloor", new Vector3(0, 0, 1), new Vector2(26, 18), floorMat);

        // ring base + canvas
        var baseGo = Box(g, "RingBase", new Vector3(0, 0.28f, 0), new Vector3(7.4f, PlatformTopY, 5.4f),
            Mat(new Color(0.13f, 0.14f, 0.18f), 0.6f));
        // aprons with banner
        Material apron = TexMat("apron_banner", 0.6f);
        Plane(g, "ApronFront", new Vector3(0, 0.3f, -2.72f), new Vector2(7.4f, 0.52f), apron, new Vector3(-90, 0, 0));
        Plane(g, "ApronBack", new Vector3(0, 0.3f, 2.72f), new Vector2(7.4f, 0.52f), apron, new Vector3(-90, 0, 0));
        Plane(g, "ApronLeft", new Vector3(-3.72f, 0.3f, 0), new Vector2(5.4f, 0.52f), apron, new Vector3(-90, -90, 0));
        Plane(g, "ApronRight", new Vector3(3.72f, 0.3f, 0), new Vector2(5.4f, 0.52f), apron, new Vector3(-90, 90, 0));
        var canvas = Plane(g, "Canvas", new Vector3(0, PlatformTopY + 0.002f, 0), new Vector2(7.4f, 5.4f), TexMat("ring_canvas", 0.85f));
        canvas.GetComponent<Renderer>().receiveShadow = true;

        // posts + corner pads
        var postMat = Mat(new Color(0.45f, 0.46f, 0.5f), 0.75f);
        var padColors = new[]
        {
            new Color(0.75f, 0.12f, 0.14f), new Color(0.85f, 0.85f, 0.85f),
            new Color(0.12f, 0.2f, 0.65f), new Color(0.85f, 0.85f, 0.85f)
        };
        int ci = 0;
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
        {
            Vector3 pp = new Vector3(sx * 3.28f, PlatformTopY + 0.72f, sz * 2.28f);
            Cyl(g, "Post", pp, 0.045f, 1.45f, postMat);
            Box(g, "Pad", pp + new Vector3(-sx * 0.07f, 0.45f, -sz * 0.07f), new Vector3(0.3f, 0.62f, 0.3f),
                Mat(padColors[ci % 4], 0.5f));
            ci++;
        }
        // ropes (3 heights, classic colors)
        float[] heights = { PlatformTopY + 0.52f, PlatformTopY + 0.86f, PlatformTopY + 1.2f };
        var ropeMats = new[]
        {
            Mat(new Color(0.12f, 0.25f, 0.7f), 0.7f),
            Mat(new Color(0.88f, 0.87f, 0.84f), 0.7f),
            Mat(new Color(0.78f, 0.13f, 0.16f), 0.7f)
        };
        for (int i = 0; i < heights.Length; i++)
        {
            float y = heights[i];
            Cyl(g, "RopeX", new Vector3(0, y, -2.28f), 0.022f, 6.56f, ropeMats[i], new Vector3(0, 0, 90));
            Cyl(g, "RopeX", new Vector3(0, y, 2.28f), 0.022f, 6.56f, ropeMats[i], new Vector3(0, 0, 90));
            Cyl(g, "RopeZ", new Vector3(-3.28f, y, 0), 0.022f, 4.56f, ropeMats[i], new Vector3(90, 0, 0));
            Cyl(g, "RopeZ", new Vector3(3.28f, y, 0), 0.022f, 4.56f, ropeMats[i], new Vector3(90, 0, 0));
        }
        // ring steps (camera side, left)
        Box(g, "Steps1", new Vector3(-3.4f, 0.18f, -3.1f), new Vector3(1.1f, 0.36f, 0.5f), Mat(new Color(0.25f, 0.26f, 0.3f), 0.6f));
        Box(g, "Steps2", new Vector3(-3.4f, 0.42f, -2.78f), new Vector3(1.1f, 0.2f, 0.24f), Mat(new Color(0.25f, 0.26f, 0.3f), 0.6f));

        // light rig over ring
        var metal = Mat(new Color(0.16f, 0.16f, 0.18f), 0.5f);
        Box(g, "Truss", new Vector3(0, 4.35f, 0), new Vector3(6.4f, 0.14f, 0.14f), metal);
        Box(g, "Truss2", new Vector3(0, 4.35f, -1.2f), new Vector3(6.4f, 0.1f, 0.1f), metal);
        var lampMat = new Material(Shader.Find("Standard"));
        lampMat.color = Color.white;
        lampMat.EnableKeyword("_EMISSION");
        lampMat.SetColor("_EmissionColor", new Color(2.6f, 2.5f, 2.3f));
        foreach (float lx in new[] { -2.4f, 0f, 2.4f })
        {
            Box(g, "Lamp", new Vector3(lx, 4.22f, -0.6f), new Vector3(0.9f, 0.1f, 0.5f), lampMat, default(Vector3), false);
            var spot = new GameObject("RingSpot");
            spot.transform.SetParent(g.transform, false);
            spot.transform.position = new Vector3(lx, 4.2f, -0.6f);
            spot.transform.rotation = Quaternion.Euler(90, 0, 0);
            var lt = spot.AddComponent<Light>();
            lt.type = LightType.Spot;
            lt.angle = 42f;
            lt.range = 12f;
            lt.intensity = lx == 0f ? 2.6f : 1.7f;
            lt.color = new Color(1f, 0.96f, 0.88f);
            lt.shadows = LightShadows.Soft;
            lt.shadowResolution = LightShadowResolution.Medium;
            lt.shadowBias = 0.05f;
        }
        // volumetric-ish light cones (additive custom cone meshes)
        foreach (float lx in new[] { -2.4f, 0f, 2.4f })
        {
            MakeCone(g, new Vector3(lx, 2.35f, -0.35f), 1.55f, 3.7f, 0.045f);
        }
        // soft ambient bounce from camera side
        var fill = new GameObject("FillLight");
        fill.transform.SetParent(g.transform, false);
        fill.transform.position = new Vector3(0, 2.6f, -6);
        fill.transform.rotation = Quaternion.Euler(80, 0, 0);
        var fl = fill.AddComponent<Light>();
        fl.type = LightType.Spot;
        fl.angle = 55f; fl.range = 16f; fl.intensity = 0.55f;
        fl.color = new Color(0.85f, 0.9f, 1f);
    }

    private void MakeCone(Transform parent, Vector3 center, float bottomR, float height, float opacity)
    {
        int seg = 24;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        verts.Add(new Vector3(0, height / 2, 0));
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * bottomR, -height / 2, Mathf.Sin(a) * bottomR));
        }
        for (int i = 1; i <= seg; i++)
        {
            tris.Add(0); tris.Add(i + 1); tris.Add(i);
        }
        var mesh = new Mesh();
        mesh.vertices = verts.ToArray();
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        var go = new GameObject("LightCone");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
        mat.color = new Color(1f, 0.95f, 0.85f, opacity);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadow = false;
    }

    private void BuildOffice()
    {
        var g = ArenaGroup;
        // back wall with windows/blinds
        Plane(g, "BackWall", new Vector3(0, 2.6f, 7.6f), new Vector2(24, 5.2f), TexMat("office_wall", 0.7f), new Vector3(-90, 0, 0));
        // side walls (plain, dim)
        var wallMat = Mat(new Color(0.22f, 0.21f, 0.2f), 0.8f);
        Box(g, "WallL", new Vector3(-9.5f, 2.6f, 1), new Vector3(0.3f, 5.2f, 16), wallMat, default(Vector3), false);
        Box(g, "WallR", new Vector3(9.5f, 2.6f, 1), new Vector3(0.3f, 5.2f, 16), wallMat, default(Vector3), false);
        Box(g, "Ceiling", new Vector3(0, 5.25f, 1), new Vector3(20, 0.2f, 17), Mat(new Color(0.16f, 0.16f, 0.17f), 0.9f), default(Vector3), false);

        // crowd tiers behind the ring
        Material crowdMat = TexMat("crowd", 0.9f);
        var tierMat = Mat(new Color(0.1f, 0.1f, 0.11f), 0.9f);
        Box(g, "Tier1", new Vector3(0, 1.15f, 4.6f), new Vector3(17, 2.3f, 0.9f), tierMat, default(Vector3), false);
        Plane(g, "Crowd1", new Vector3(0, 1.75f, 4.13f), new Vector2(17, 1.5f), crowdMat, new Vector3(-90, 0, 0));
        Box(g, "Tier2", new Vector3(0, 2.0f, 5.7f), new Vector3(17, 2.4f, 0.9f), tierMat, default(Vector3), false);
        Plane(g, "Crowd2", new Vector3(0, 2.65f, 5.23f), new Vector2(17, 1.5f), crowdMat, new Vector3(-90, 0, 0));

        // posters on back wall + side
        Plane(g, "Poster1", new Vector3(-6.9f, 2.7f, 7.42f), new Vector2(1.35f, 2.0f), TexMat("poster1", 0.65f), new Vector3(-90, 0, 0));
        Plane(g, "Poster2", new Vector3(6.9f, 2.7f, 7.42f), new Vector2(1.35f, 2.0f), TexMat("poster2", 0.65f), new Vector3(-90, 0, 0));
        Plane(g, "PosterSide", new Vector3(9.32f, 2.4f, -1f), new Vector2(1.35f, 2.0f), TexMat("poster1", 0.65f), new Vector3(-90, 90, 0));

        // office desks with monitors framing the ring sides
        BuildDesk(g, new Vector3(-5.6f, 0, -1.6f), 18f);
        BuildDesk(g, new Vector3(5.6f, 0, -1.2f), -24f);
        BuildDesk(g, new Vector3(-5.9f, 0, 2.2f), 45f);
        BuildDesk(g, new Vector3(5.9f, 0, 2.4f), -52f);
        // plants
        BuildPlant(g, new Vector3(-4.6f, 0, 3.4f));
        BuildPlant(g, new Vector3(4.6f, 0, 3.4f));
        BuildPlant(g, new Vector3(-8.6f, 0, -2.5f));
        BuildPlant(g, new Vector3(8.6f, 0, -2.5f));
        // water cooler + cabinet silhouettes
        Cyl(g, "Cooler", new Vector3(8.4f, 0.5f, 3.2f), 0.17f, 1.0f, Mat(new Color(0.75f, 0.78f, 0.8f), 0.4f));
        Box(g, "Cabinet", new Vector3(-8.7f, 0.9f, 3.4f), new Vector3(0.5f, 1.8f, 1.6f), Mat(new Color(0.2f, 0.2f, 0.22f), 0.7f));
    }

    private void BuildDesk(Transform parent, Vector3 pos, float yaw)
    {
        var holder = new GameObject("Desk");
        holder.transform.SetParent(parent, false);
        holder.transform.position = pos;
        holder.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var topMat = Mat(new Color(0.32f, 0.27f, 0.2f), 0.55f);
        var darkMat = Mat(new Color(0.12f, 0.12f, 0.13f), 0.6f);
        Box(holder.transform, "DeskTop", new Vector3(0, 0.74f, 0), new Vector3(1.7f, 0.05f, 0.8f), topMat);
        Box(holder.transform, "DeskLegL", new Vector3(-0.75f, 0.36f, 0), new Vector3(0.06f, 0.72f, 0.7f), darkMat);
        Box(holder.transform, "DeskLegR", new Vector3(0.75f, 0.36f, 0), new Vector3(0.06f, 0.72f, 0.7f), darkMat);
        // monitor (dark screen, faint glow)
        var monMat = new Material(Shader.Find("Standard"));
        monMat.color = new Color(0.08f, 0.1f, 0.13f);
        monMat.SetFloat("_Glossiness", 0.8f);
        monMat.EnableKeyword("_EMISSION");
        monMat.SetColor("_EmissionColor", new Color(0.05f, 0.09f, 0.13f));
        Box(holder.transform, "Monitor", new Vector3(-0.3f, 1.12f, -0.18f), new Vector3(0.58f, 0.36f, 0.04f), monMat, new Vector3(-6, 12, 0));
        Box(holder.transform, "Keyboard", new Vector3(-0.28f, 0.79f, 0.08f), new Vector3(0.46f, 0.03f, 0.16f), darkMat, new Vector3(0, 12, 0));
        // chair
        Box(holder.transform, "ChairSeat", new Vector3(0.1f, 0.47f, 0.75f), new Vector3(0.52f, 0.06f, 0.5f), darkMat);
        Box(holder.transform, "ChairBack", new Vector3(0.1f, 0.85f, 0.98f), new Vector3(0.5f, 0.62f, 0.06f), darkMat, new Vector3(-8, 0, 0));
        Cyl(holder.transform, "ChairPole", new Vector3(0.1f, 0.24f, 0.75f), 0.03f, 0.46f, Mat(new Color(0.4f, 0.4f, 0.42f), 0.7f));
    }

    private void BuildPlant(Transform parent, Vector3 pos)
    {
        var holder = new GameObject("Plant");
        holder.transform.SetParent(parent, false);
        holder.transform.position = pos;
        Cyl(holder.transform, "Pot", new Vector3(0, 0.22f, 0), 0.24f, 0.44f, Mat(new Color(0.3f, 0.16f, 0.12f), 0.7f));
        var leaf = Mat(new Color(0.1f, 0.28f, 0.12f), 0.8f);
        for (int i = 0; i < 7; i++)
        {
            float a = i / 7f * Mathf.PI * 2f;
            var leafGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            leafGo.name = "Leaf";
            leafGo.transform.SetParent(holder.transform, false);
            leafGo.transform.position = new Vector3(Mathf.Cos(a) * 0.22f, 0.85f + (i % 3) * 0.16f, Mathf.Sin(a) * 0.22f);
            leafGo.transform.localScale = new Vector3(0.16f, 0.62f, 0.16f);
            leafGo.transform.rotation = Quaternion.Euler(Mathf.Cos(a) * 22f, 0, Mathf.Sin(a) * 22f);
            leafGo.GetComponent<Renderer>().sharedMaterial = leaf;
        }
    }

    private void BuildHospital()
    {
        var g = new GameObject("Room");
        g.transform.SetParent(HospitalGroup.transform, false);
        g.transform.position = new Vector3(16, 0, 2);

        Plane(g.transform, "Floor", new Vector3(0, 0, 1), new Vector2(9, 7), TexMat("office_floor", 0.4f, new Color(0.62f, 0.66f, 0.64f)));
        var wallMat = Mat(new Color(0.62f, 0.66f, 0.63f), 0.85f);
        Box(g.transform, "BackWall", new Vector3(0, 1.7f, 4.5f), new Vector3(9, 3.4f, 0.2f), wallMat, default(Vector3), false);
        Box(g.transform, "WallL", new Vector3(-4.5f, 1.7f, 1), new Vector3(0.2f, 3.4f, 7), wallMat, default(Vector3), false);
        Box(g.transform, "WallR", new Vector3(4.5f, 1.7f, 1), new Vector3(0.2f, 3.4f, 7), wallMat, default(Vector3), false);
        // window with daylight blinds on back wall
        var winMat = new Material(Shader.Find("Standard"));
        winMat.color = new Color(0.75f, 0.82f, 0.85f);
        winMat.EnableKeyword("_EMISSION");
        winMat.SetColor("_EmissionColor", new Color(0.55f, 0.62f, 0.65f));
        Plane(g.transform, "Window", new Vector3(-1.8f, 2.0f, 4.38f), new Vector2(2.2f, 1.5f), winMat, new Vector3(-90, 0, 0));
        var frameMat = Mat(new Color(0.85f, 0.86f, 0.85f), 0.6f);
        Box(g.transform, "WinFrameT", new Vector3(-1.8f, 2.78f, 4.36f), new Vector3(2.32f, 0.08f, 0.05f), frameMat);
        Box(g.transform, "WinFrameB", new Vector3(-1.8f, 1.22f, 4.36f), new Vector3(2.32f, 0.08f, 0.05f), frameMat);
        for (int i = 0; i < 6; i++)
        {
            Box(g.transform, "Blind", new Vector3(-1.8f, 1.5f + i * 0.22f, 4.34f), new Vector3(2.2f, 0.1f, 0.03f), frameMat, new Vector3(38, 0, 0), false);
        }
        // bed (head toward -X local)
        var bedMat = Mat(new Color(0.55f, 0.58f, 0.6f), 0.45f);
        Box(g.transform, "BedFrame", new Vector3(0, 0.42f, 0), new Vector3(2.2f, 0.18f, 1.05f), bedMat);
        Box(g.transform, "Headboard", new Vector3(-1.12f, 0.75f, 0), new Vector3(0.08f, 1.1f, 1.05f), bedMat);
        Box(g.transform, "Footboard", new Vector3(1.12f, 0.6f, 0), new Vector3(0.08f, 0.8f, 1.05f), bedMat);
        foreach (var sx in new[] { -0.95f, 0.95f })
        foreach (var sz in new[] { -0.45f, 0.45f })
            Box(g.transform, "BedLeg", new Vector3(sx, 0.18f, sz), new Vector3(0.08f, 0.36f, 0.08f), bedMat);
        Box(g.transform, "Mattress", new Vector3(0, 0.56f, 0), new Vector3(2.1f, 0.16f, 0.98f), Mat(new Color(0.88f, 0.89f, 0.87f), 0.9f));
        Box(g.transform, "Pillow", new Vector3(-0.78f, 0.68f, 0), new Vector3(0.5f, 0.13f, 0.72f), Mat(new Color(0.95f, 0.95f, 0.94f), 0.95f), new Vector3(0, 0, 6));
        // blanket over legs (foot half)
        Box(g.transform, "Blanket", new Vector3(0.42f, 0.67f, 0), new Vector3(1.35f, 0.09f, 1.0f), Mat(new Color(0.35f, 0.5f, 0.62f), 0.95f));
        Box(g.transform, "BlanketFold", new Vector3(-0.22f, 0.69f, 0), new Vector3(0.16f, 0.11f, 1.0f), Mat(new Color(0.4f, 0.56f, 0.68f), 0.95f));
        // bedside table + monitor
        Box(g.transform, "Table", new Vector3(-1.15f, 0.35f, 0.95f), new Vector3(0.55f, 0.7f, 0.45f), Mat(new Color(0.72f, 0.74f, 0.72f), 0.7f));
        // chair for visitor (camera side of bed)
        BuildChair(g.transform, new Vector3(0.35f, 0, 1.25f), new Vector3(0, 168, 0));
        // IV stand
        var poleMat = Mat(new Color(0.6f, 0.62f, 0.64f), 0.6f);
        Cyl(g.transform, "IVPole", new Vector3(-0.95f, 0.95f, -0.75f), 0.018f, 1.9f, poleMat);
        Cyl(g.transform, "IVBase", new Vector3(-0.95f, 0.03f, -0.75f), 0.2f, 0.05f, poleMat);
        var bagMat = new Material(Shader.Find("Transparent/Diffuse"));
        bagMat.color = new Color(0.75f, 0.88f, 0.95f, 0.55f);
        Box(g.transform, "IVBag", new Vector3(-0.88f, 1.62f, -0.75f), new Vector3(0.16f, 0.3f, 0.06f), bagMat);
        Cyl(g.transform, "IVTube", new Vector3(-0.55f, 1.15f, -0.4f), 0.006f, 1.15f, bagMat, new Vector3(18, 0, -32));
        // heart monitor on wall
        Box(g.transform, "MonitorBody", new Vector3(1.5f, 1.9f, 4.32f), new Vector3(0.85f, 0.55f, 0.12f), Mat(new Color(0.16f, 0.17f, 0.18f), 0.5f));
        var ecgTex = Resources.Load<Texture2D>("Textures/ecg");
        EcgMaterial = new Material(Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
        EcgMaterial.mainTexture = ecgTex;
        EcgMaterial.color = Color.white;
        Plane(g.transform, "ECGScreen", new Vector3(1.5f, 1.9f, 4.24f), new Vector2(0.72f, 0.42f), EcgMaterial, new Vector3(-90, 0, 0));
        // soft warm ceiling light
        var pl = new GameObject("CeilingLight");
        pl.transform.SetParent(g.transform, false);
        pl.transform.position = new Vector3(0, 3.1f, 0.2f);
        var lt = pl.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.range = 9f; lt.intensity = 1.15f;
        lt.color = new Color(1f, 0.93f, 0.8f);
        lt.shadows = LightShadows.Soft;
        var dl = new GameObject("WindowLight");
        dl.transform.SetParent(g.transform, false);
        dl.transform.position = new Vector3(-1.8f, 2.2f, 4.2f);
        dl.transform.rotation = Quaternion.Euler(55, 180, 0);
        var dlc = dl.AddComponent<Light>();
        dlc.type = LightType.Spot;
        dlc.angle = 50f; dlc.range = 10f; dlc.intensity = 0.9f;
        dlc.color = new Color(0.85f, 0.92f, 1f);
    }

    private void BuildChair(Transform parent, Vector3 pos, Vector3 rot)
    {
        var holder = new GameObject("Chair");
        holder.transform.SetParent(parent, false);
        holder.transform.position = pos;
        holder.transform.localEulerAngles = rot;
        var mat = Mat(new Color(0.42f, 0.44f, 0.46f), 0.6f);
        Box(holder.transform, "Seat", new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.05f, 0.48f), mat);
        Box(holder.transform, "Back", new Vector3(0, 0.78f, 0.26f), new Vector3(0.48f, 0.55f, 0.05f), mat, new Vector3(-8, 0, 0));
        foreach (var sx in new[] { -0.21f, 0.21f })
        foreach (var sz in new[] { -0.2f, 0.2f })
            Box(holder.transform, "Leg", new Vector3(sx, 0.22f, sz), new Vector3(0.045f, 0.44f, 0.045f), mat);
    }

    public void SetHospitalVisible(bool v)
    {
        HospitalGroup.SetActive(v);
    }

    public void AnimateEcg(float dt)
    {
        if (EcgMaterial != null && EcgMaterial.mainTexture != null)
        {
            if (EcgMaterial.mainTexture.wrapMode != TextureWrapMode.Repeat)
                EcgMaterial.mainTexture.wrapMode = TextureWrapMode.Repeat;
            Vector2 off = EcgMaterial.GetTextureOffset("_MainTex");
            off.x = (off.x + dt * 0.55f) % 1f;
            EcgMaterial.SetTextureOffset("_MainTex", off);
            EcgMaterial.mainTextureScale = new Vector2(2f, 1f);
        }
    }
}
