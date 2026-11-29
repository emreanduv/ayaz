using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Ayaz
{
    // Chapter 1: Tünel station (Karaköy), closed for the night. Coordinates follow the Godot layout with z flipped:
    // the street entrance is at z -12, the platform runs to z +42, the tunnel mouth beyond.
    public class Level : MonoBehaviour
    {
        public static Material Mat(string n) => Resources.Load<Material>("Mats/" + n);
        static Dictionary<string, Material> tints = new Dictionary<string, Material>();
        public readonly Dictionary<string, GameObject> gates = new Dictionary<string, GameObject>();
        public readonly List<Light> flicker = new List<Light>();

        public static Material Flat(Color c, float smooth = 0.3f, float metal = 0f)
        {
            string k = ColorUtility.ToHtmlStringRGBA(c) + smooth + metal;
            if (tints.TryGetValue(k, out var m)) return m;
            m = new Material(Mat("Flat")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            tints[k] = m; return m;
        }

        public GameObject Box(Vector3 pos, Vector3 size, Material m, bool solid = true, float tile = 2f, bool shadows = true)
        {
            var g = new GameObject("box");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Box(size, tile);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (solid) { var bc = g.AddComponent<BoxCollider>(); bc.size = size; g.layer = 0; }
            return g;
        }

        // Godot coordinates (x, y, zGodot) -> Unity
        static Vector3 G(float x, float y, float z) => new Vector3(x, y, -z);

        void Wall(Vector3 a, Vector3 b, float h, float[][] gaps = null, float gapH = 2.6f)
        {
            bool hor = Mathf.Abs(a.z - b.z) < 0.01f;
            float a0 = hor ? a.x : a.z, a1 = hor ? b.x : b.z;
            if (a0 > a1) { var t = a0; a0 = a1; a1 = t; }
            var segs = new List<Vector2> { new Vector2(a0, a1) };
            if (gaps != null)
                foreach (var g in gaps)
                {
                    float g0 = Mathf.Min(g[0], g[1]), g1 = Mathf.Max(g[0], g[1]);
                    var n = new List<Vector2>();
                    foreach (var s in segs)
                    {
                        if (g1 <= s.x || g0 >= s.y) { n.Add(s); continue; }
                        if (g0 > s.x) n.Add(new Vector2(s.x, g0));
                        if (g1 < s.y) n.Add(new Vector2(g1, s.y));
                    }
                    segs = n;
                }
            foreach (var s in segs)
            {
                float L = s.y - s.x, c = (s.x + s.y) * 0.5f;
                Vector3 p = hor ? new Vector3(c, 0, a.z) : new Vector3(a.x, 0, c);
                Vector3 lo = hor ? new Vector3(L, 2.2f, 0.3f) : new Vector3(0.3f, 2.2f, L);
                Vector3 hi = hor ? new Vector3(L, h - 2.2f, 0.3f) : new Vector3(0.3f, h - 2.2f, L);
                Box(p + Vector3.up * 1.1f, lo, Mat("Tiles"), true, 1.2f);
                Box(p + Vector3.up * (2.2f + (h - 2.2f) * 0.5f), hi, Mat("Brick"), true, 2.2f);
                Vector3 tr = hor ? new Vector3(L, 0.12f, 0.36f) : new Vector3(0.36f, 0.12f, L);
                Box(p + Vector3.up * 2.22f, tr, Flat(new Color(0.1f, 0.22f, 0.2f), 0.5f), false);
                Vector3 sk = hor ? new Vector3(L, 0.18f, 0.34f) : new Vector3(0.34f, 0.18f, L);
                Box(p + Vector3.up * 0.09f, sk, Flat(new Color(0.1f, 0.22f, 0.2f), 0.5f), false);
            }
            if (gaps != null)
                foreach (var g in gaps)
                {
                    float L = Mathf.Abs(g[1] - g[0]), c = (g[0] + g[1]) * 0.5f;
                    Vector3 p = hor ? new Vector3(c, 0, a.z) : new Vector3(a.x, 0, c);
                    Vector3 sz = hor ? new Vector3(L, h - gapH, 0.3f) : new Vector3(0.3f, h - gapH, L);
                    Box(p + Vector3.up * (gapH + (h - gapH) * 0.5f), sz, Mat("Brick"), false, 2.2f);
                }
        }

        void Ceiling(float x0, float x1, float z0, float z1, float y, bool beams = true, int pipes = 0)
        {
            Box(new Vector3((x0 + x1) / 2, y + 0.1f, (z0 + z1) / 2), new Vector3(x1 - x0, 0.2f, z1 - z0), Mat("Plaster"), false, 2.5f, true);
            if (beams)
                for (float z = Mathf.Min(z0, z1) + 1.25f; z < Mathf.Max(z0, z1); z += 2.5f)
                    Box(new Vector3((x0 + x1) / 2, y - 0.16f, z), new Vector3(x1 - x0, 0.32f, 0.28f), Mat("Plaster"), false, 1f);
            for (int i = 0; i < pipes; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(transform, false);
                float r = 0.14f - i * 0.03f;
                c.transform.localPosition = new Vector3(x0 + 0.55f + i * 0.32f, y - 0.45f - i * 0.05f, (z0 + z1) / 2);
                c.transform.localRotation = Quaternion.Euler(90, 0, 0);
                c.transform.localScale = new Vector3(r, Mathf.Abs(z1 - z0) / 2, r);
                c.GetComponent<Renderer>().sharedMaterial = Flat(new Color(0.25f, 0.32f, 0.33f), 0.5f, 0.6f);
            }
        }

        public Light Lamp(Vector3 pos, float intensity, bool shadow, bool flick = false, float range = 9f, bool spot = true, Color? col = null)
        {
            Color c = col ?? new Color(1f, 0.88f, 0.7f);
            var fx = Box(pos, new Vector3(0.1f, 0.05f, 1.1f), new Material(Mat("Emissive")), false, 1f, false);
            fx.GetComponent<Renderer>().material.SetColor("_EmissionColor", c * 2.2f);
            Box(pos + Vector3.up * 0.05f, new Vector3(0.26f, 0.07f, 1.25f), Flat(new Color(0.2f, 0.2f, 0.19f), 0.5f, 0.5f), false);
            var l = new GameObject("lamp").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.localPosition = pos - Vector3.up * 0.15f;
            l.type = spot ? LightType.Spot : LightType.Point;
            if (spot) { l.spotAngle = 95f; l.innerSpotAngle = 40f; l.transform.localRotation = Quaternion.Euler(90, 0, 0); }
            l.range = range; l.intensity = intensity; l.color = c;
            l.shadows = shadow ? LightShadows.Soft : LightShadows.None;
            if (flick) flicker.Add(l);
            return l;
        }

        void Sconce(Vector3 pos, Vector3 outward)
        {
            Box(pos, new Vector3(0.28f, 0.12f, 0.12f), Flat(new Color(0.15f, 0.13f, 0.1f), 0.4f, 0.6f), false);
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false); g.transform.localPosition = pos + outward * 0.12f + Vector3.up * 0.1f; g.transform.localScale = Vector3.one * 0.2f;
            var m = new Material(Mat("Emissive")); m.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.45f) * 2.5f); g.GetComponent<Renderer>().sharedMaterial = m;
            var l = new GameObject("sconce").AddComponent<Light>(); l.transform.SetParent(transform, false);
            l.transform.localPosition = pos + outward * 0.45f + Vector3.up * 0.2f; l.type = LightType.Point; l.range = 5f; l.intensity = 2.2f; l.color = new Color(1f, 0.74f, 0.48f);
        }

        void Crate(float x, float z, float s, float ry)
        {
            var c = Box(new Vector3(x, s / 2, z), Vector3.one * s, Mat("Wood"), true, 0.8f);
            c.transform.localRotation = Quaternion.Euler(0, ry * Mathf.Rad2Deg, 0);
        }

        void Bench(float x, float z, float ry)
        {
            var root = new GameObject("bench").transform; root.SetParent(transform, false);
            root.localPosition = new Vector3(x, 0, z); root.localRotation = Quaternion.Euler(0, ry, 0);
            var seat = Box(Vector3.zero, new Vector3(2.0f, 0.08f, 0.5f), Mat("Wood"), true, 1f); seat.transform.SetParent(root, false); seat.transform.localPosition = new Vector3(0, 0.45f, 0);
            var back = Box(Vector3.zero, new Vector3(2.0f, 0.4f, 0.06f), Mat("Wood"), false, 1f); back.transform.SetParent(root, false); back.transform.localPosition = new Vector3(0, 0.8f, -0.24f);
            foreach (float s in new[] { -0.85f, 0.85f })
            {
                var leg = Box(Vector3.zero, new Vector3(0.06f, 0.44f, 0.45f), Flat(new Color(0.16f, 0.17f, 0.18f), 0.4f, 0.7f), false); leg.transform.SetParent(root, false); leg.transform.localPosition = new Vector3(s, 0.22f, 0);
            }
        }

        GameObject Gate(string id, Vector3 pos, Vector3 size)
        {
            var g = Box(pos, size, Flat(new Color(0.32f, 0.33f, 0.34f), 0.35f, 0.6f), true, 1f);
            var stripe = Box(Vector3.zero, new Vector3(size.x + 0.02f, 0.18f, size.z + 0.02f), Flat(new Color(0.85f, 0.6f, 0.1f), 0.5f), false);
            stripe.transform.SetParent(g.transform, false); stripe.transform.localPosition = Vector3.up * (size.y * 0.5f - 0.2f);
            var ob = g.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box; ob.size = size; ob.carving = true;
            gates[id] = g;
            return g;
        }

        public void OpenGate(string id)
        {
            if (!gates.TryGetValue(id, out var g)) return;
            gates.Remove(id);
            var ob = g.GetComponent<NavMeshObstacle>(); if (ob) ob.enabled = false;
            var bc = g.GetComponent<BoxCollider>(); if (bc) bc.enabled = false;
            StartCoroutine(Lift(g.transform, g.GetComponent<MeshFilter>().sharedMesh.bounds.size.y - 0.25f));
        }

        System.Collections.IEnumerator Lift(Transform t, float h)
        {
            Vector3 a = t.localPosition, b = a + Vector3.up * h;
            for (float k = 0; k < 1f; k += Time.deltaTime / 1.4f) { t.localPosition = Vector3.Lerp(a, b, k); yield return null; }
            t.localPosition = b;
        }

        public void BuildTunel()
        {
            Box(G(0, -0.1f, -19), new Vector3(24, 0.2f, 66), Mat("Floor"), true, 1.6f);
            // ticket hall
            Wall(G(-8, 0, 12), G(8, 0, 12), 4.2f);
            Wall(G(-8, 0, 0), G(-8, 0, 12), 4.2f);
            Wall(G(8, 0, 0), G(8, 0, 12), 4.2f);
            Wall(G(-8, 0, 0), G(8, 0, 0), 4.2f, new[] { new[] { -2f, 2f } });
            Ceiling(-8, 8, -12, 0, 4.2f, true, 3);
            var steel = Flat(new Color(0.62f, 0.62f, 0.6f), 0.5f, 0.7f);
            for (int i = 0; i < 7; i++)
            {
                float x = -5.4f + i * 1.8f; if (Mathf.Abs(x) < 0.5f) continue;
                Box(G(x, 0.5f, 5), new Vector3(0.35f, 1.0f, 1.1f), steel, true, 1f);
                Box(G(x + 0.45f, 0.85f, 5), new Vector3(0.6f, 0.05f, 0.05f), steel, false);
            }
            var booth = Flat(new Color(0.3f, 0.12f, 0.1f), 0.5f);
            Box(G(5.8f, 0.6f, 9), new Vector3(3.6f, 1.2f, 2.4f), booth);
            Box(G(5.8f, 2.3f, 9), new Vector3(3.6f, 0.4f, 2.4f), booth, false);
            Bench(-6.6f, -8f, 90); Bench(-6.6f, -3f, 90);
            Crate(2.6f, -9.6f, 0.9f, 0.3f); Crate(3.3f, -10.6f, 0.7f, 0.1f);
            Lamp(G(-3, 4.05f, 8), 9f, true); Lamp(G(3, 4.05f, 3), 8f, true, true); Lamp(G(-3, 4.05f, 2.5f), 4f, false);
            for (float z = 1.5f; z < 12; z += 3f) { Sconce(G(-7.7f, 2.05f, z), Vector3.right); Sconce(G(7.7f, 2.05f, z), Vector3.left); }
            // corridor
            Wall(G(-2, 0, -10), G(-2, 0, 0), 3.2f);
            Wall(G(2, 0, -10), G(2, 0, 0), 3.2f, new[] { new[] { 4.6f, 6.2f } });
            Ceiling(-2, 2, 0, 10, 3.2f, true, 3);
            for (float z = 1.25f; z < 10; z += 2.5f)
            {
                Box(G(-1.86f, 1.6f, -z), new Vector3(0.28f, 3.2f, 0.55f), Mat("Tiles"), true, 1.2f);
                Box(G(1.86f, 1.6f, -z), new Vector3(0.28f, 3.2f, 0.55f), Mat("Tiles"), true, 1.2f);
                if (((int)z) % 5 == 1) Sconce(G(-1.6f, 2.05f, -z), Vector3.right);
            }
            Lamp(G(0, 3.1f, -7.5f), 5f, false, true);
            // service room
            Wall(G(2, 0, -9), G(8, 0, -9), 3.2f); Wall(G(2, 0, -2), G(8, 0, -2), 3.2f); Wall(G(8, 0, -9), G(8, 0, -2), 3.2f);
            Ceiling(2, 8, 2, 9, 3.2f, true, 2);
            Crate(6.8f, 3.0f, 1.0f, 0); Crate(7.0f, 4.1f, 0.8f, 0.4f); Crate(3.4f, 8.1f, 0.9f, 0);
            Lamp(G(5, 3.1f, -5.5f), 7f, true, true, 8f, true, new Color(1f, 0.92f, 0.75f));
            // platform hall
            Wall(G(-9, 0, -10), G(9, 0, -10), 4.2f, new[] { new[] { -2f, 2f } }, 2.9f);
            Wall(G(-9, 0, -42), G(-9, 0, -10), 4.2f);
            Wall(G(9, 0, -42), G(9, 0, -10), 4.2f);
            Wall(G(-9, 0, -42), G(9, 0, -42), 4.2f, new[] { new[] { -1.4f, 2.6f } }, 3.4f);
            // shallow brick vault
            int seg = 10; float cx = 0, rx = 9, rise = 2.4f, y0 = 4.2f;
            for (int i = 0; i < seg; i++)
            {
                float t0 = Mathf.PI * i / seg, t1 = Mathf.PI * (i + 1) / seg;
                var p0 = new Vector2(cx - Mathf.Cos(t0) * rx, y0 + Mathf.Sin(t0) * rise);
                var p1 = new Vector2(cx - Mathf.Cos(t1) * rx, y0 + Mathf.Sin(t1) * rise);
                var mid = (p0 + p1) / 2; var d = p1 - p0;
                var v = Box(new Vector3(mid.x, mid.y, 26), new Vector3(d.magnitude + 0.05f, 0.25f, 32), Mat("Brick"), false, 2.2f);
                v.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            // track bed, rails, sleepers, edge lines
            Box(G(0.6f, 0.012f, -26), new Vector3(4.0f, 0.02f, 32), Flat(new Color(0.09f, 0.08f, 0.075f), 0.2f), false);
            foreach (float rx2 in new[] { -0.15f, 1.35f }) Box(G(rx2, 0.06f, -26), new Vector3(0.08f, 0.1f, 32), Flat(new Color(0.5f, 0.48f, 0.45f), 0.7f, 0.9f), false);
            for (float z = -11; z > -42; z -= 0.9f) Box(G(0.6f, 0.03f, z), new Vector3(2.4f, 0.05f, 0.22f), Flat(new Color(0.2f, 0.15f, 0.1f), 0.2f), false);
            foreach (float ex in new[] { -1.45f, 2.65f }) Box(G(ex, 0.015f, -26), new Vector3(0.18f, 0.02f, 32), Flat(new Color(0.85f, 0.65f, 0.1f), 0.4f), false);
            // the historic red-cream car
            var red = Flat(new Color(0.48f, 0.07f, 0.06f), 0.55f, 0.2f); var cream = Flat(new Color(0.86f, 0.8f, 0.66f), 0.45f);
            Box(G(0.6f, 0.85f, -25), new Vector3(3.0f, 1.4f, 10), red);
            Box(G(0.6f, 2.25f, -25), new Vector3(3.0f, 1.4f, 10), cream, false);
            Box(G(0.6f, 3.05f, -25), new Vector3(3.1f, 0.2f, 10.2f), Flat(new Color(0.2f, 0.2f, 0.22f), 0.5f, 0.5f), false);
            var win = new Material(Mat("Emissive")); win.SetColor("_BaseColor", new Color(0.9f, 0.8f, 0.55f)); win.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.5f) * 0.9f);
            for (int w = 0; w < 5; w++) foreach (float sx in new[] { -0.92f, 2.12f }) Box(G(sx, 2.25f, -29 + w * 2), new Vector3(0.04f, 0.8f, 1.4f), win, false);
            foreach (float cz in new[] { -15f, -21f, -29f, -35f })
            {
                Box(G(-5.2f, 2.1f, cz), new Vector3(0.8f, 4.2f, 0.8f), Mat("Tiles"), true, 1.2f);
                Box(G(6.2f, 2.1f, cz), new Vector3(0.8f, 4.2f, 0.8f), Mat("Tiles"), true, 1.2f);
            }
            Bench(-7.8f, 18, 90); Bench(-7.8f, 32, 90); Bench(7.8f, 24, -90);
            Crate(-3.2f, 13.4f, 1.0f, 0.2f); Crate(-3.0f, 14.5f, 0.8f, 0.6f); Crate(4.2f, 37.5f, 1.1f, 0.1f); Crate(5.3f, 38.2f, 0.8f, 0.5f);
            Crate(-6.8f, 39.5f, 1.0f, 0); Crate(7.2f, 14.2f, 0.9f, 0.3f);
            Box(G(-3.6f, 0.55f, -38), new Vector3(1.8f, 1.1f, 0.8f), Flat(new Color(0.2f, 0.32f, 0.28f), 0.4f, 0.4f));
            for (float z = 12; z < 42; z += 3f) { Sconce(G(-8.7f, 2.05f, -z), Vector3.right); Sconce(G(8.7f, 2.05f, -z - 1.5f), Vector3.left); }
            // tunnel mouth
            Wall(G(-1.4f, 0, -50), G(-1.4f, 0, -42), 3.4f); Wall(G(2.6f, 0, -50), G(2.6f, 0, -42), 3.4f);
            Box(G(0.6f, 1.7f, -50.2f), new Vector3(4.2f, 3.4f, 0.3f), Flat(new Color(0.03f, 0.03f, 0.03f), 0.1f));
            Box(G(0.6f, 3.5f, -46), new Vector3(4.2f, 0.2f, 8), Flat(new Color(0.05f, 0.05f, 0.05f), 0.1f), false);
            Lamp(G(-5, 5.6f, -14), 11f, true); Lamp(G(5.5f, 5.6f, -20), 10f, true);
            Lamp(G(-4.6f, 5.6f, -31), 11f, true); Lamp(G(5.5f, 5.6f, -38), 10f, true, true);
            Lamp(G(0.6f, 5.9f, -26), 6f, false);
            Lamp(G(0.6f, 3.3f, -46), 4f, false, true, 7f, false, new Color(1f, 0.5f, 0.3f));
            // gates are added after the navmesh is baked (carving obstacles)
        }

        public void AddGates()
        {
            Gate("g_plat", G(0, 1.45f, -10), new Vector3(4.0f, 2.9f, 0.22f));
            Gate("g_tun", G(0.6f, 1.7f, -42), new Vector3(4.0f, 3.4f, 0.22f));
        }

        void Update()
        {
            float t = Time.unscaledTime;
            foreach (var l in flicker)
            {
                if (l == null) continue;
                bool off = Mathf.Repeat(t * 0.7f + l.transform.position.z, 3f) < 0.25f && Random.value < 0.6f;
                l.enabled = !off;
            }
        }
    }
}
