using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 재질, 절차적 텍스처, 기본 메시를 만듭니다. 외부 그림 파일 없이 모두 코드로 생성합니다.
    /// 빌드에서 셰이더가 빠지지 않도록 자동 설정이 Resources/FpsStrike 에 원본 재질을 만들어 두고, 여기서 복제해 씁니다.
    /// </summary>
    public static class Gfx
    {
        public const int VmLayer = 31;           // 1인칭 총 모델 전용 레이어
        static Material litT, spriteT, unlitT, addT;
        public static Mesh Cube, Sphere, Cylinder, Quad, Capsule, Cone;
        static System.Random rng = new System.Random(7);

        public static void Init()
        {
            litT = Load("Lit", "Standard", "Legacy Shaders/Diffuse");
            spriteT = Load("Sprite", "Sprites/Default", "Unlit/Transparent");
            unlitT = Load("Unlit", "Unlit/Color", "Sprites/Default");
            addT = Load("Additive", "Legacy Shaders/Particles/Additive", "Sprites/Default");
            Cube = GrabMesh(PrimitiveType.Cube);
            Sphere = GrabMesh(PrimitiveType.Sphere);
            Cylinder = GrabMesh(PrimitiveType.Cylinder);
            Quad = GrabMesh(PrimitiveType.Quad);
            Capsule = GrabMesh(PrimitiveType.Capsule);
            Cone = MakeCone(12);
        }

        static Material Load(string res, params string[] shaders)
        {
            var m = Resources.Load<Material>("FpsStrike/" + res);
            if (m != null) return m;
            foreach (var s in shaders)
            {
                var sh = Shader.Find(s);
                if (sh != null) return new Material(sh);
            }
            return new Material(Shader.Find("Hidden/InternalErrorShader"));
        }

        static Mesh GrabMesh(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            // 복사본에 흰색 정점 색을 넣어 두면 정점 색을 쓰는 반투명 셰이더(Sprites/Default)에서도 그대로 보입니다.
            var mesh = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            var cols = new Color32[mesh.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = cols;
            Object.Destroy(go);
            return mesh;
        }

        /// <summary>밑면 지름 1, 높이 1, 밑면 중심이 원점인 원뿔(침엽수 잎).</summary>
        static Mesh MakeCone(int n)
        {
            var v = new System.Collections.Generic.List<Vector3>(); var nm = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var tri = new System.Collections.Generic.List<int>();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n, am = (a0 + a1) / 2;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0, Mathf.Sin(a0) * 0.5f); var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0, Mathf.Sin(a1) * 0.5f);
                var top = new Vector3(0, 1, 0);
                var nrm = new Vector3(Mathf.Cos(am), 0.5f, Mathf.Sin(am)).normalized;
                int b = v.Count;
                v.Add(p0); v.Add(top); v.Add(p1);
                nm.Add(new Vector3(Mathf.Cos(a0), 0.5f, Mathf.Sin(a0)).normalized); nm.Add(nrm); nm.Add(new Vector3(Mathf.Cos(a1), 0.5f, Mathf.Sin(a1)).normalized);
                uv.Add(new Vector2(i / (float)n, 0)); uv.Add(new Vector2((i + 0.5f) / n, 1)); uv.Add(new Vector2((i + 1f) / n, 0));
                tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
                b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(Vector3.zero);
                nm.Add(Vector3.down); nm.Add(Vector3.down); nm.Add(Vector3.down);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one * 0.5f);
                tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(nm); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            var cols = new Color32[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(255, 255, 255, 255);
            m.colors32 = cols;
            m.RecalculateBounds();
            return m;
        }

        public static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---------------- 재질 ----------------
        public static Material Lit(Color c, Texture2D tex = null, float gloss = 0.08f)
        {
            var m = new Material(litT) { color = c };
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }
        /// <summary>금속 재질: 금속성/광택을 올려 총기 강철처럼 보이게 합니다.</summary>
        public static Material Metal(Color c, float metallic, float gloss)
        {
            var m = Lit(c, null, gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }
        public static Material Unlit(Color c) => new Material(unlitT) { color = c };
        public static Material Sprite(Color c, Texture2D tex = null)
        {
            var m = new Material(spriteT) { color = c };
            if (tex != null) m.mainTexture = tex;
            return m;
        }
        public static Material Additive(Texture2D tex, Color c)
        {
            var m = new Material(addT);
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c); else m.color = c;
            return m;
        }

        // ---------------- 오브젝트 ----------------
        public static GameObject Obj(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos, Vector3 scale, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = shadows;
            return go;
        }

        public static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
        }

        /// <summary>텍스처가 실제 크기(m)에 맞게 반복되는 상자 메시. 중심이 원점.</summary>
        public static Mesh BoxMesh(float w, float h, float d, float texMeters)
        {
            var v = new Vector3[24]; var n = new Vector3[24]; var uv = new Vector2[24]; var tri = new int[36];
            float x = w / 2, y = h / 2, z = d / 2;
            int vi = 0, ti = 0;
            void Face(Vector3 nn, Vector3 a, Vector3 b, Vector3 c, Vector3 dd, float uw, float uh)
            {
                v[vi] = a; v[vi + 1] = b; v[vi + 2] = c; v[vi + 3] = dd;
                for (int k = 0; k < 4; k++) n[vi + k] = nn;
                float su = uw / texMeters, sv = uh / texMeters;
                uv[vi] = new Vector2(0, 0); uv[vi + 1] = new Vector2(su, 0); uv[vi + 2] = new Vector2(su, sv); uv[vi + 3] = new Vector2(0, sv);
                tri[ti++] = vi; tri[ti++] = vi + 2; tri[ti++] = vi + 1;
                tri[ti++] = vi; tri[ti++] = vi + 3; tri[ti++] = vi + 2;
                vi += 4;
            }
            Face(Vector3.forward, new Vector3(x, -y, z), new Vector3(-x, -y, z), new Vector3(-x, y, z), new Vector3(x, y, z), w, h);
            Face(Vector3.back, new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(-x, y, -z), w, h);
            Face(Vector3.right, new Vector3(x, -y, -z), new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(x, y, -z), d, h);
            Face(Vector3.left, new Vector3(-x, -y, z), new Vector3(-x, -y, -z), new Vector3(-x, y, -z), new Vector3(-x, y, z), d, h);
            Face(Vector3.up, new Vector3(-x, y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), new Vector3(-x, y, z), w, d);
            Face(Vector3.down, new Vector3(-x, -y, z), new Vector3(x, -y, z), new Vector3(x, -y, -z), new Vector3(-x, -y, -z), w, d);
            var col = new Color32[24];
            for (int i = 0; i < 24; i++) col[i] = new Color32(255, 255, 255, 255);
            var m = new Mesh { vertices = v, normals = n, uv = uv, colors32 = col, triangles = tri };
            m.RecalculateBounds();
            return m;
        }

        // ---------------- 절차적 텍스처 ----------------
        static Texture2D NewTex(int w, int h, bool repeat = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.anisoLevel = 4;
            return t;
        }

        static void Speckle(Color[] px, int w, int h, int n, float amt, int maxSize)
        {
            for (int i = 0; i < n; i++)
            {
                bool dark = rng.NextDouble() < 0.5;
                float a = (float)rng.NextDouble() * amt;
                int x0 = rng.Next(w), y0 = rng.Next(h), s = 1 + rng.Next(maxSize);
                for (int yy = 0; yy < s; yy++)
                    for (int xx = 0; xx < s; xx++)
                    {
                        int idx = ((y0 + yy) % h) * w + (x0 + xx) % w;
                        px[idx] = Color.Lerp(px[idx], dark ? Color.black : new Color(1f, 0.95f, 0.86f), a);
                    }
            }
        }

        static void Fill(Color[] px, int w, int x0, int y0, int x1, int y1, Color c, float a, int h)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++)
                    px[y * w + x] = Color.Lerp(px[y * w + x], c, a);
        }

        static void Disc(Color[] px, int w, int h, float cx, float cy, float r, Color c, float a)
        {
            for (int y = (int)(cy - r); y <= (int)(cy + r); y++)
                for (int x = (int)(cx - r); x <= (int)(cx + r); x++)
                {
                    float dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy > r * r) continue;
                    int xi = ((x % w) + w) % w, yi = ((y % h) + h) % h;
                    px[yi * w + xi] = Color.Lerp(px[yi * w + xi], c, a);
                }
        }

        static Texture2D Done(Texture2D t, Color[] px) { t.SetPixels(px); t.Apply(true); return t; }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public static Texture2D Ground()
        {
            int S = 256; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0xb88c62); for (int i = 0; i < px.Length; i++) px[i] = b;
            Speckle(px, S, S, 5000, 0.14f, 3);
            for (int i = 0; i < 30; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(4, 16), Hex(0x5a3c28), 0.16f);
            for (int i = 0; i < 6; i++)
            {
                float x = rng.Next(S), y = rng.Next(S);
                for (int j = 0; j < 60; j++) { x += R(-2.5f, 2.5f); y += R(-2.5f, 2.5f); Disc(px, S, S, x, y, 0.8f, Hex(0x46301a), 0.35f); }
            }
            return Done(t, px);
        }

        // ---------- 숲 ----------
        public static Texture2D ForestGround()
        {
            int S = 256; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0x4a5a2c); for (int i = 0; i < px.Length; i++) px[i] = b;
            for (int i = 0; i < 40; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(6, 22), Hex(0x5c4a2c), 0.35f);   // 흙
            for (int i = 0; i < 25; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(5, 14), Hex(0x6b7a34), 0.3f);    // 밝은 풀
            for (int i = 0; i < 1800; i++) { int x = rng.Next(S), y = rng.Next(S); Fill(px, S, x, y, x + 1, y + rng.Next(2, 5), rng.NextDouble() < 0.5 ? Hex(0x7d8a3c) : Hex(0x2c3a18), 0.6f, S); }   // 풀잎
            for (int i = 0; i < 300; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(1, 2.5f), rng.NextDouble() < 0.5 ? Hex(0x8a5a2a) : Hex(0xa07a30), 0.7f); // 낙엽
            Speckle(px, S, S, 3000, 0.12f, 2);
            return Done(t, px);
        }

        public static Texture2D Bark()
        {
            int W = 64, H = 128; var t = NewTex(W, H); var px = new Color[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float n = Mathf.Sin(x * 0.9f + Mathf.Sin(y * 0.07f) * 3) * 0.5f + 0.5f;
                    px[y * W + x] = Color.Lerp(Hex(0x2e2218), Hex(0x5a4430), n * 0.8f);
                }
            Speckle(px, W, H, 900, 0.2f, 2);
            return Done(t, px);
        }

        public static Texture2D Leaves(int baseCol, int lightCol)
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(baseCol); for (int i = 0; i < px.Length; i++) px[i] = b;
            for (int i = 0; i < 900; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(1.5f, 4), rng.NextDouble() < 0.5 ? Hex(lightCol) : Hex(baseCol) * 0.6f, 0.6f);
            return Done(t, px);
        }

        public static Texture2D Planks()
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                int row = y / 16; float tone = 0.85f + ((row * 37) % 7) * 0.04f;
                for (int x = 0; x < S; x++)
                {
                    float grain = Mathf.Sin((x + row * 13) * 0.3f + Mathf.Sin(y * 0.5f)) * 0.06f;
                    var c = Hex(0x6e5236) * (tone + grain); c.a = 1;
                    px[y * S + x] = (y % 16 == 0) ? Hex(0x2a1c10) : c;
                }
            }
            Speckle(px, S, S, 500, 0.2f, 2);
            return Done(t, px);
        }

        public static Texture2D Rock()
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0x6d6c66); for (int i = 0; i < px.Length; i++) px[i] = b;
            for (int i = 0; i < 40; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(4, 14), rng.NextDouble() < 0.5 ? Hex(0x55544f) : Hex(0x85837a), 0.4f);
            for (int i = 0; i < 20; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(3, 9), Hex(0x4f5e2a), 0.35f);   // 이끼
            Speckle(px, S, S, 2500, 0.2f, 2);
            return Done(t, px);
        }

        // ---------- 도심 ----------
        public static Texture2D Asphalt()
        {
            int S = 256; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0x3a3b3d); for (int i = 0; i < px.Length; i++) px[i] = b;
            Speckle(px, S, S, 9000, 0.18f, 2);
            for (int i = 0; i < 18; i++) Disc(px, S, S, rng.Next(S), rng.Next(S), R(6, 20), Hex(0x2a2b2c), 0.3f);   // 얼룩
            for (int i = 0; i < 5; i++)
            {
                float x = rng.Next(S), y = rng.Next(S);
                for (int j = 0; j < 50; j++) { x += R(-2f, 2f); y += R(-2f, 2f); Disc(px, S, S, x, y, 0.7f, Hex(0x18191a), 0.6f); }   // 균열
            }
            return Done(t, px);
        }

        public static Texture2D Sidewalk()
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0x8e8a83); for (int i = 0; i < px.Length; i++) px[i] = b;
            Speckle(px, S, S, 2500, 0.12f, 2);
            for (int k = 0; k < S; k += 32) { Fill(px, S, k, 0, k + 2, S, Hex(0x4a4741), 0.6f, S); Fill(px, S, 0, k, S, k + 2, Hex(0x4a4741), 0.6f, S); }
            return Done(t, px);
        }

        /// <summary>건물 외벽: 층마다 창문. 일부 창은 깨지거나 불이 켜져 있음.</summary>
        public static Texture2D Facade(int wallCol, bool brick)
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            var w = Hex(wallCol); for (int i = 0; i < px.Length; i++) px[i] = w;
            if (brick)
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                        if (y % 6 == 0 || (x + (y / 6 % 2) * 6) % 12 == 0) px[y * S + x] = Color.Lerp(w, Hex(0x2a2420), 0.45f);
            Speckle(px, S, S, 1500, 0.12f, 2);
            for (int fy = 0; fy < 2; fy++) for (int fx = 0; fx < 2; fx++)
                {
                    int x0 = fx * 64 + 14, y0 = fy * 64 + 18, x1 = x0 + 36, y1 = y0 + 34;
                    double r = rng.NextDouble();
                    Color glass = r < 0.15 ? Hex(0xd9b46a) : r < 0.35 ? Hex(0x0d0e10) : Hex(0x37434c);
                    Fill(px, S, x0 - 3, y0 - 3, x1 + 3, y1 + 3, Hex(0x2b2b2b), 0.8f, S);
                    Fill(px, S, x0, y0, x1, y1, glass, 1, S);
                    Fill(px, S, x0, y0 + 16, x1, y0 + 18, Hex(0x2b2b2b), 0.9f, S);
                    Fill(px, S, x0 + 17, y0, x0 + 19, y1, Hex(0x2b2b2b), 0.9f, S);
                    Fill(px, S, x0 - 4, y0 - 6, x1 + 4, y0 - 3, Hex(0xb0aca4), 0.6f, S);   // 창턱
                }
            Fill(px, S, 0, 0, S, 6, Color.black, 0.25f, S);   // 층 사이 그림자
            return Done(t, px);
        }

        public static Texture2D Concrete()
        {
            int S = 256; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0x9b958b); for (int i = 0; i < px.Length; i++) px[i] = b;
            Speckle(px, S, S, 4000, 0.12f, 3);
            Fill(px, S, 0, 0, S, 3, Hex(0x28231e), 0.5f, S); Fill(px, S, 0, 0, 3, S, Hex(0x28231e), 0.5f, S);
            Fill(px, S, 0, S / 2 - 1, S, S / 2 + 1, Hex(0x28231e), 0.45f, S);
            Fill(px, S, 0, 0, S, 40, Hex(0x3c3228), 0.25f, S);
            return Done(t, px);
        }

        public static Texture2D Crate()
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) px[y * S + x] = ((y / (S / 6)) % 2 == 0) ? Hex(0x94693b) : Hex(0x7d5730);
            var fr = Hex(0x4e3418);
            Fill(px, S, 0, 0, S, 12, fr, 1, S); Fill(px, S, 0, S - 12, S, S, fr, 1, S); Fill(px, S, 0, 0, 12, S, fr, 1, S); Fill(px, S, S - 12, 0, S, S, fr, 1, S);
            for (int i = 8; i < S - 8; i++) for (int k = -5; k <= 5; k++) { int x = i + k; if (x >= 0 && x < S) px[i * S + x] = fr; }
            Speckle(px, S, S, 600, 0.25f, 2);
            return Done(t, px);
        }

        public static Texture2D Container()
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    int m = x % 8; float v = m < 3 ? 0.8f : m < 4 ? 0.9f : m < 6 ? 1.1f : 0.95f;
                    px[y * S + x] = new Color(0.87f * v, 0.87f * v, 0.87f * v);
                }
            for (int i = 0; i < 60; i++) { int x = rng.Next(S), y = rng.Next(S); Fill(px, S, x, y, x + rng.Next(2, 9), y + rng.Next(2, 14), Hex(0x5a2808), 0.3f, S); }
            Fill(px, S, 0, 0, S, 4, Color.black, 0.35f, S); Fill(px, S, 0, S - 4, S, S, Color.black, 0.35f, S);
            return Done(t, px);
        }

        public static Texture2D Sandbag()
        {
            int W = 128, H = 64; var t = NewTex(W, H); var px = new Color[W * H];
            var b = Hex(0x8f7a55); for (int i = 0; i < px.Length; i++) px[i] = b;
            for (int r = 0; r < 3; r++) for (int i = 0; i < 6; i++)
                {
                    float cx = i * 28 + (r % 2) * 14, cy = r * 22 + 11;
                    for (int y = (int)cy - 11; y <= cy + 11; y++) for (int x = (int)cx - 16; x <= cx + 16; x++)
                        {
                            float e = ((x - cx) / 15f) * ((x - cx) / 15f) + ((y - cy) / 10f) * ((y - cy) / 10f);
                            int xi = ((x % W) + W) % W, yi = ((y % H) + H) % H;
                            if (e < 0.8f) px[yi * W + xi] = Hex(0xa99068); else if (e < 1f) px[yi * W + xi] = Hex(0x3c2d19);
                        }
                }
            return Done(t, px);
        }

        public static Texture2D Metal()
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            var b = Hex(0x7d8186); for (int i = 0; i < px.Length; i++) px[i] = b;
            Speckle(px, S, S, 2500, 0.15f, 3);
            for (int i = 0; i < 40; i++) { int x = rng.Next(S), y = rng.Next(S); Fill(px, S, x, y, x + rng.Next(2, 10), y + rng.Next(4, 20), Hex(0x783214), 0.25f, S); }
            for (int y = 0; y < S; y += 32) Fill(px, S, 0, y, S, y + 2, Color.black, 0.3f, S);
            return Done(t, px);
        }

        /// <summary>세 가지 색 얼룩 위장 무늬.</summary>
        public static Texture2D Camo(Color a, Color b, Color c, int seed)
        {
            int S = 128; var t = NewTex(S, S); var px = new Color[S * S];
            var r = new System.Random(seed);
            float ox = r.Next(1000), oy = r.Next(1000);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    // 끊김 없이 반복되도록 주기 함수 조합
                    float n1 = Mathf.Sin((u * 3 + Mathf.Sin(v * 6.283f * 2 + ox) * 0.25f) * 6.283f) + Mathf.Sin((v * 2 + Mathf.Sin(u * 6.283f * 3 + oy) * 0.2f) * 6.283f);
                    float n2 = Mathf.Sin((u * 5 + v * 2 + Mathf.Sin(v * 6.283f * 4) * 0.15f) * 6.283f) * Mathf.Sin((v * 4 - u + oy) * 6.283f);
                    var col = n1 > 0.6f ? b : n2 > 0.35f ? c : a;
                    float g = (float)r.NextDouble() * 0.06f - 0.03f;
                    px[y * S + x] = new Color(col.r + g, col.g + g, col.b + g, 1);
                }
            return Done(t, px);
        }

        /// <summary>보급품 머리 위 아이콘(0 구급, 1 탄약, 2 수류탄). 둥근 배지 위에 그림을 그립니다.</summary>
        public static Texture2D PickupIcon(int kind)
        {
            int S = 96; var t = NewTex(S, S, false); var px = new Color[S * S];
            Color badge = kind == 0 ? new Color(0.85f, 0.15f, 0.12f) : kind == 1 ? new Color(0.85f, 0.6f, 0.12f) : new Color(0.3f, 0.55f, 0.2f);
            Color white = new Color(1, 1, 1), dark = new Color(0.12f, 0.12f, 0.1f);
            float c = S / 2f;
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(c, c));
                    float a = Mathf.Clamp01(c - 1 - d);
                    if (a <= 0) { px[y * S + x] = new Color(0, 0, 0, 0); continue; }
                    Color col = d > c - 7 ? white : badge;     // 흰 테두리
                    float u = (fx - c) / c, v = (fy - c) / c; // -1..1, v 위쪽 +
                    bool ink = false; Color inkC = white;
                    if (kind == 0)
                    {
                        ink = (Mathf.Abs(u) < 0.17f && Mathf.Abs(v) < 0.55f) || (Mathf.Abs(v) < 0.17f && Mathf.Abs(u) < 0.55f);
                    }
                    else if (kind == 1)
                    {
                        // 총알 세 발
                        for (int i = -1; i <= 1; i++)
                        {
                            float bx = u - i * 0.3f;
                            if (Mathf.Abs(bx) < 0.1f && v > -0.55f && v < 0.15f) { ink = true; inkC = white; }
                            float tipH = 0.35f; float tv = v - 0.15f;
                            if (tv >= 0 && tv < tipH && Mathf.Abs(bx) < 0.1f * (1 - tv / tipH) + 0.02f) { ink = true; inkC = white; }
                            if (Mathf.Abs(bx) < 0.12f && v > -0.62f && v <= -0.55f) { ink = true; inkC = dark; }
                        }
                    }
                    else
                    {
                        // 수류탄: 몸통 타원 + 위쪽 신관 + 손잡이 + 고리
                        float ex = u / 0.36f, ey = (v + 0.12f) / 0.44f;
                        if (ex * ex + ey * ey < 1) { ink = true; inkC = white; if (Mathf.Abs(ey) < 0.08f || Mathf.Abs(ex) < 0.06f) inkC = badge * 0.8f; }
                        if (Mathf.Abs(u) < 0.12f && v > 0.3f && v < 0.45f) { ink = true; inkC = white; }
                        if (u > 0.05f && u < 0.38f && v > 0.38f && v < 0.47f) { ink = true; inkC = white; }
                        if (u > 0.3f && u < 0.38f && v > 0.05f && v < 0.47f) { ink = true; inkC = white; }   // 안전손잡이
                        float rd = Vector2.Distance(new Vector2(u, v), new Vector2(-0.3f, 0.45f));
                        if (rd > 0.08f && rd < 0.14f) { ink = true; inkC = white; }
                    }
                    if (ink) col = inkC;
                    px[y * S + x] = new Color(col.r, col.g, col.b, a);
                }
            return Done(t, px);
        }

        public static Texture2D SoftDot()
        {
            int S = 32; var t = NewTex(S, S, false); var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                    float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    px[y * S + x] = new Color(1, 1, 1, a);
                }
            return Done(t, px);
        }

        public static Texture2D FlashStar()
        {
            int S = 64; var t = NewTex(S, S, false); var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float dx = x + 0.5f - 32, dy = y + 0.5f - 32; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx); float spike = 0.45f + 0.55f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4)), 6);
                    float a = Mathf.Clamp01(1 - d / (32 * spike));
                    var c = Color.Lerp(new Color(1f, 0.5f, 0.1f), new Color(1f, 1f, 0.9f), a);
                    px[y * S + x] = new Color(c.r * a, c.g * a, c.b * a, a);
                }
            return Done(t, px);
        }

        public static Texture2D Vignette()
        {
            int S = 128; var t = NewTex(S, S, false); var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float dx = (x - S / 2f) / (S / 2f), dy = (y - S / 2f) / (S / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.Clamp01((d - 0.32f) / 0.68f);
                    px[y * S + x] = new Color(0.67f, 0f, 0f, a * 0.8f);
                }
            return Done(t, px);
        }

        public static Texture2D Solid(Color c)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { c, c, c, c }); t.Apply();
            return t;
        }

        public static Texture2D Circle(int S, Color c, bool ring)
        {
            var t = NewTex(S, S, false); var px = new Color[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f));
                    float a = ring ? Mathf.Clamp01(1.5f - Mathf.Abs(d - (S / 2f - 2))) : Mathf.Clamp01(S / 2f - d);
                    px[y * S + x] = new Color(c.r, c.g, c.b, c.a * a);
                }
            return Done(t, px);
        }
    }
}
