using UnityEngine;

namespace Nurmadog
{
    /// <summary>Builds the office, the ring, lights and cameras entirely from code.</summary>
    public static class EnvBuilder
    {
        public static Camera CreateCamera(string name, Vector3 pos, Vector3 look, float fov, Color bg)
        {
            var go = new GameObject(name, typeof(Camera));
            go.tag = "MainCamera";
            go.transform.position = pos;
            go.transform.LookAt(look);
            var cam = go.GetComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            return cam;
        }

        public static Light CreateLight(string name, Vector3 pos, Quaternion rot, Color color, float intensity, float range = 0f)
        {
            var go = new GameObject(name, typeof(Light));
            go.transform.position = pos;
            go.transform.rotation = rot;
            var l = go.GetComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.75f;
            if (range > 0f) { l.type = LightType.Point; l.range = range; }
            return l;
        }

        static Material TexMaterial(Texture2D tex, Color tint, float smoothness = 0.15f)
        {
            var mat = new Material(Shader.Find("Standard"));
            if (tex != null) mat.mainTexture = tex;
            mat.color = tint;
            mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        static Texture2D LoadTex(string name, out Texture2D fallback)
        {
            fallback = null;
            return Resources.Load<Texture2D>(Config.TexturePath + name);
        }

        /// <summary>The closed office: floor, walls, ceiling lights, posters and a crowd backdrop.</summary>
        public static void BuildOffice(Transform parent, float halfX, float halfZ)
        {
            var wallTex = LoadTex("office_wall.png", out _);
            var floorTex = LoadTex("office_floor.png", out _);
            var posterTex = LoadTex("poster.png", out _);
            var crowdTex = LoadTex("crowd.png", out _);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "OfficeFloor";
            floor.transform.SetParent(parent, false);
            floor.transform.localScale = new Vector3(halfX * 2f + 6f, 0.2f, halfZ * 2f + 6f);
            floor.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            floor.GetComponent<Renderer>().material = TexMaterial(floorTex, Color.white, 0.35f);

            var ceil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceil.name = "OfficeCeiling";
            ceil.transform.SetParent(parent, false);
            ceil.transform.localScale = new Vector3(halfX * 2f + 6f, 0.2f, halfZ * 2f + 6f);
            ceil.transform.localPosition = new Vector3(0f, 6.2f, 0f);
            ceil.GetComponent<Renderer>().material = TexMaterial(wallTex, new Color(0.35f, 0.36f, 0.4f), 0.1f);

            for (int i = 0; i < 4; i++)
            {
                float px = (i == 0) ? halfX + 3f : (i == 1) ? -halfX - 3f : 0f;
                float pz = (i == 2) ? halfZ + 3f : (i == 3) ? -halfZ - 3f : 0f;
                float sx = (i < 2) ? 0.3f : halfX * 2f + 6f;
                float sz = (i < 2) ? halfZ * 2f + 6f : 0.3f;
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Wall_" + i;
                wall.transform.SetParent(parent, false);
                wall.transform.localScale = new Vector3(sx, 6.4f, sz);
                wall.transform.localPosition = new Vector3(px, 3.1f, pz);
                wall.GetComponent<Renderer>().material = TexMaterial(wallTex, Color.white, 0.08f);
            }

            // posters on the back wall
            for (int i = 0; i < 3; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Poster_" + i;
                p.transform.SetParent(parent, false);
                p.transform.localScale = new Vector3(1.5f, 2.2f, 0.06f);
                p.transform.localPosition = new Vector3((i - 1) * 2.6f, 2.6f, halfZ + 2.8f);
                p.GetComponent<Renderer>().material = TexMaterial(posterTex, Color.white, 0.4f);
            }

            // crowd backdrop behind the ring
            var crowd = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crowd.name = "CrowdBackdrop";
            crowd.transform.SetParent(parent, false);
            crowd.transform.localScale = new Vector3(halfX * 2f + 2f, 1.4f, 0.1f);
            crowd.transform.localPosition = new Vector3(0f, 1.5f, halfZ + 1.6f);
            crowd.GetComponent<Renderer>().material = TexMaterial(crowdTex, new Color(0.6f, 0.6f, 0.65f), 0.2f);

            // ceiling strip lights
            for (int i = 0; i < 4; i++)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "StripLight_" + i;
                strip.transform.SetParent(parent, false);
                strip.transform.localScale = new Vector3(1.6f, 0.08f, 0.5f);
                strip.transform.localPosition = new Vector3((i - 1.5f) * 2.4f, 6.05f, 0f);
                var m = new Material(Shader.Find("Standard"));
                m.color = new Color(1f, 0.97f, 0.9f);
                m.SetFloat("_EmissionColor", 1f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.85f));
                strip.GetComponent<Renderer>().material = m;
            }

            CreateLight("KeyLight", new Vector3(-3f, 6f, -2f), Quaternion.Euler(52f, -28f, 0f), Color.white, 1.35f);
            CreateLight("FillLight", new Vector3(3.5f, 4.5f, -1f), Quaternion.Euler(42f, 200f, 0f), new Color(0.72f, 0.8f, 1f), 0.65f);
            CreateLight("RimLight", new Vector3(0f, 3f, 4f), Quaternion.Euler(30f, 180f, 0f), new Color(1f, 0.9f, 0.8f), 0.5f);
        }

        /// <summary>Ring canvas, posts and ropes.</summary>
        public static void BuildRing(Transform parent, float halfX, float halfZ)
        {
            var canvasTex = LoadTex("ring_canvas.png", out _);

            var mat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mat.name = "RingCanvas";
            mat.transform.SetParent(parent, false);
            mat.transform.localScale = new Vector3(halfX * 2f, 0.12f, halfZ * 2f);
            mat.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            mat.GetComponent<Renderer>().material = TexMaterial(canvasTex, Color.white, 0.3f);

            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "RingApron";
            apron.transform.SetParent(parent, false);
            apron.transform.localScale = new Vector3(halfX * 2f + 1.6f, 0.12f, halfZ * 2f + 1.6f);
            apron.transform.localPosition = new Vector3(0f, 0.0f, 0f);
            var apronMat = new Material(Shader.Find("Standard"));
            apronMat.color = new Color(0.09f, 0.1f, 0.13f);
            apron.GetComponent<Renderer>().material = apronMat;

            var postMat = new Material(Shader.Find("Standard"));
            postMat.color = new Color(0.55f, 0.12f, 0.12f);
            postMat.SetFloat("_Glossiness", 0.6f);

            for (int i = 0; i < 4; i++)
            {
                float px = (i == 0 || i == 2) ? halfX : -halfX;
                float pz = (i == 0 || i == 3) ? halfZ : -halfZ;
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "Post_" + i;
                post.transform.SetParent(parent, false);
                post.transform.localScale = new Vector3(0.14f, 1.15f, 0.14f);
                post.transform.localPosition = new Vector3(px, 0.62f, pz);
                post.GetComponent<Renderer>().material = postMat;
            }

            var ropeMats = new[]
            {
                new Color(0.75f, 0.15f, 0.15f),
                new Color(0.9f, 0.88f, 0.85f),
                new Color(0.16f, 0.28f, 0.6f)
            };
            float[] heights = { 0.55f, 0.9f, 1.25f };
            for (int r = 0; r < 3; r++)
            {
                var rm = new Material(Shader.Find("Standard"));
                rm.color = ropeMats[r];
                rm.SetFloat("_Glossiness", 0.5f);
                for (int i = 0; i < 4; i++)
                {
                    float px = (i == 0) ? halfX : (i == 1) ? -halfX : 0f;
                    float pz = (i == 2) ? halfZ : (i == 3) ? -halfZ : 0f;
                    float len = (i < 2) ? halfZ * 2f : halfX * 2f;
                    var rope = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rope.name = "Rope_" + r + "_" + i;
                    rope.transform.SetParent(parent, false);
                    rope.transform.localScale = new Vector3((i < 2) ? 0.035f : len, 0.035f, (i < 2) ? len : 0.035f);
                    rope.transform.localPosition = new Vector3(px, heights[r], pz);
                    rope.GetComponent<Renderer>().material = rm;
                }
            }
        }

        public static void BuildHospitalRoom(Transform parent, float halfX, float halfZ)
        {
            var wallTex = LoadTex("office_wall.png", out _);
            var floorTex = LoadTex("office_floor.png", out _);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "HospitalFloor";
            floor.transform.SetParent(parent, false);
            floor.transform.localScale = new Vector3(halfX * 2f, 0.2f, halfZ * 2f);
            floor.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            floor.GetComponent<Renderer>().material = TexMaterial(floorTex, new Color(0.8f, 0.85f, 0.9f), 0.5f);

            for (int i = 0; i < 4; i++)
            {
                float px = (i == 0) ? halfX : (i == 1) ? -halfX : 0f;
                float pz = (i == 2) ? halfZ : (i == 3) ? -halfZ : 0f;
                float sx = (i < 2) ? 0.3f : halfX * 2f;
                float sz = (i < 2) ? halfZ * 2f : 0.3f;
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "HWall_" + i;
                wall.transform.SetParent(parent, false);
                wall.transform.localScale = new Vector3(sx, 4.2f, sz);
                wall.transform.localPosition = new Vector3(px, 2.0f, pz);
                wall.GetComponent<Renderer>().material = TexMaterial(wallTex, new Color(0.82f, 0.88f, 0.9f), 0.25f);
            }

            // bed
            var bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "HospitalBed";
            bed.transform.SetParent(parent, false);
            bed.transform.localScale = new Vector3(1.0f, 0.55f, 2.1f);
            bed.transform.localPosition = new Vector3(1.6f, 0.28f, 0.6f);
            var bedMat = new Material(Shader.Find("Standard"));
            bedMat.color = new Color(0.9f, 0.92f, 0.95f);
            bed.GetComponent<Renderer>().material = bedMat;

            var mattress = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mattress.name = "Mattress";
            mattress.transform.SetParent(parent, false);
            mattress.transform.localScale = new Vector3(0.95f, 0.18f, 2.0f);
            mattress.transform.localPosition = new Vector3(1.6f, 0.62f, 0.6f);
            var m2 = new Material(Shader.Find("Standard"));
            m2.color = new Color(0.95f, 0.95f, 0.97f);
            mattress.GetComponent<Renderer>().material = m2;

            // visitor chair
            var chair = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chair.name = "Chair";
            chair.transform.SetParent(parent, false);
            chair.transform.localScale = new Vector3(0.55f, 0.5f, 0.55f);
            chair.transform.localPosition = new Vector3(-0.2f, 0.25f, -0.8f);
            var cm = new Material(Shader.Find("Standard"));
            cm.color = new Color(0.25f, 0.28f, 0.35f);
            chair.GetComponent<Renderer>().material = cm;

            // groceries bag
            var bag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bag.name = "Groceries";
            bag.transform.SetParent(parent, false);
            bag.transform.localScale = new Vector3(0.4f, 0.5f, 0.3f);
            bag.transform.localPosition = new Vector3(-0.2f, 0.75f, -0.8f);
            var gm = new Material(Shader.Find("Standard"));
            gm.color = new Color(0.55f, 0.4f, 0.25f);
            bag.GetComponent<Renderer>().material = gm;

            CreateLight("HKey", new Vector3(-2f, 3.4f, -2f), Quaternion.Euler(48f, -24f, 0f), new Color(1f, 0.96f, 0.92f), 1.0f);
            CreateLight("HFill", new Vector3(2.5f, 2.6f, 1.5f), Quaternion.Euler(35f, 190f, 0f), new Color(0.8f, 0.86f, 1f), 0.5f);
        }
    }
}
