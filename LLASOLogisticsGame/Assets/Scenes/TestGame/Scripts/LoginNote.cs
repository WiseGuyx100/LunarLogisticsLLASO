using UnityEngine;

// The yellow sticky note on the desk monitor. ComputerScreen puts it there when the game starts.
// It is drawn from the login set in the Inspector, so the note is always right, also after the login is changed.
public static class LoginNote
{
    // Measured on Monitor.fbx, in the monitor's own space: Z is up and the screen looks towards -Y.
    // The screen is curved. This is the flat strip at its right edge, as the player sees it.
    static readonly Vector3 Middle = new Vector3(-0.01126f, -0.00208f, 0.01412f);
    static readonly Vector3 TowardsPlayer = new Vector3(0.241f, -0.970f, 0f);
    const float Size = 0.0029f;             // 11.6 cm at the monitor's scale of 40
    const float Gap = 0.00005f;             // 2 mm, so the note and the screen don't flicker

    static readonly Color32 Paper = new Color32(255, 226, 92, 255);
    static readonly Color32 Glue = new Color32(240, 203, 64, 255);
    static readonly Color32 Heading = new Color32(104, 30, 176, 255);
    static readonly Color32 Ink = new Color32(24, 20, 36, 255);

    public static GameObject Attach(Transform monitor, string user, string password)
    {
        GameObject note = new GameObject("LoginNote");
        note.layer = monitor.gameObject.layer;
        Transform t = note.transform;
        t.SetParent(monitor, false);
        t.localPosition = Middle + TowardsPlayer * Gap;
        t.localRotation = Quaternion.LookRotation(-TowardsPlayer, Vector3.forward);
        t.localScale = Vector3.one * Size;

        // No collider: E has to reach the monitor behind the note.
        note.AddComponent<MeshFilter>().sharedMesh = Sheet();
        MeshRenderer r = note.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader);
        m.mainTexture = Draw(user, password);
        m.SetFloat("_Smoothness", 0f);
        m.SetFloat("_Cull", 0f);            // the curled bottom can be seen from behind
        r.sharedMaterial = m;
        return note;
    }

    // A square sheet, 1 by 1, that curls towards the player at the bottom.
    static Mesh Sheet()
    {
        const int rows = 6;
        Vector3[] v = new Vector3[(rows + 1) * 2];
        Vector2[] uv = new Vector2[v.Length];
        int[] tri = new int[rows * 6];
        for (int i = 0; i <= rows; i++)
        {
            float down = i / (float)rows;
            float curl = -0.1f * down * down * down;
            for (int side = 0; side < 2; side++)
            {
                v[i * 2 + side] = new Vector3(side - 0.5f, 0.5f - down, curl);
                uv[i * 2 + side] = new Vector2(side, 1f - down);
            }
            if (i == rows) break;
            int a = i * 2, k = i * 6;
            tri[k] = a; tri[k + 1] = a + 1; tri[k + 2] = a + 2;
            tri[k + 3] = a + 1; tri[k + 4] = a + 3; tri[k + 5] = a + 2;
        }
        Mesh mesh = new Mesh();
        mesh.name = "LoginNote";
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = tri;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Texture2D Draw(string user, string password)
    {
        int size;
        Color32[] pixels = Pixels(user, password, out size);
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.name = "LoginNote";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 4;
        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    // Row 0 is the bottom, as Unity wants it.
    public static Color32[] Pixels(string user, string password, out int size)
    {
        user = user ?? "";
        password = password ?? "";
        size = Mathf.Max(80, Mathf.Max(user.Length, password.Length) * 6 + 10);     // a long login gets a finer note
        Color32[] p = new Color32[size * size];
        for (int i = 0; i < p.Length; i++) p[i] = i / size >= size - 10 ? Glue : Paper;

        int top = 13 + (size - 80) / 2;
        Write(p, size, "LOGIN", top, 1, Heading);
        Write(p, size, user, top + 10, Fit(user, size), Ink);
        Write(p, size, "PASSWORD", top + 33, 1, Heading);
        Write(p, size, password, top + 43, Fit(password, size), Ink);
        return p;
    }

    static int Fit(string text, int size) { return text.Length * 12 + 8 <= size ? 2 : 1; }

    static void Write(Color32[] p, int size, string text, int top, int scale, Color32 color)
    {
        int left = (size - text.Length * 6 * scale) / 2;
        for (int c = 0; c < text.Length; c++)
        {
            int glyph = text[c] - '!';
            if (glyph < 0 || glyph >= Font.Length / 10) continue;
            for (int y = 0; y < 10 * scale; y++)
                for (int x = 0; x < 6 * scale; x++)
                {
                    if (((Font[glyph * 10 + y / scale] - '0') >> (5 - x / scale) & 1) == 0) continue;
                    int px = left + c * 6 * scale + x, py = size - 1 - top - y;
                    if (px >= 0 && px < size && py >= 0 && py < size) p[py * size + px] = color;
                }
        }
    }

    // The public domain "6x10" pixel font, from ! to ~. Ten rows for each letter, one character for each row of six dots.
    const string Font =
        "08888808000DDD0000000DDnDnDD0008LXL:L8000BZD8DZT000@XX@ZTJ000888000000048@@@84000@84448@0000RDnDR000" +
        "0088n88000000000<8@00000n000000000008L8002248@PP0008DRRRD80008HX888n000LR2<@Pn000n24<2RL0004<DTn4400" +
        "0nP\\b2RL000<@P\\bRL000n2448@@000LRRLRRL000LRVJ24H00008L808L80008L80<8@00248@84200000n0n00000@84248@00" +
        "0LR48808000LRVZ\\PL0008DRRnRR000lBBLBBl000LRPPPRL000lBBBBBl000nPPlPPn000nPPlPPP000LRPPVRL000RRRnRRR00" +
        "0L88888L000>4444TH000RTX`XTR000PPPPPPn000RRfZRRR000RRbZVRR000LRRRRRL000lRRlPPP000LRRRRZL200lRRlXTR00" +
        "0LRPL2RL000n888888000RRRRRRL000RRRDDD8000RRRZZfR000RRD8DRR000RRD8888000n248@Pn000L@@@@@L000PP@842200" +
        "0L44444L0008DR00000000000000n08400000000000L2NRN000PP\\bRb\\00000LRPRL00022JVRVJ00000LRnPL000<B@l@@@00" +
        "000NRRN2RL0PP\\bRRR00080H888L000206222BB<0PPRThTR000H88888L00000dZZZR00000\\bRRR00000LRRRL00000\\bRb\\PP" +
        "000JVRVJ22000\\bPPP00000LPL2l000@@l@@B<00000RRRVJ00000RRDD800000RRZZD00000RD8DR00000RRVJ2RL000n48@n00" +
        "0684H4860008888888000H48684H000BZT000000";
}
