using UnityEngine;

namespace Ayaz
{
    public static class MeshUtil
    {
        // Unit cube whose UVs are in world metres (texture tiles every `tile` m), so walls never stretch.
        public static Mesh Box(Vector3 size, float tile)
        {
            var m = new Mesh();
            Vector3 h = size * 0.5f;
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var verts = new Vector3[24]; var norms = new Vector3[24]; var uvs = new Vector2[24]; var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                Vector3 nf = n[f];
                Vector3 u = Mathf.Abs(nf.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, nf);
                Vector3 v = Vector3.Cross(nf, u);
                float su = Mathf.Abs(Vector3.Dot(u, size)), sv = Mathf.Abs(Vector3.Dot(v, size));
                Vector3 c = Vector3.Scale(nf, h);
                Vector3 hu = u * su * 0.5f, hv = v * sv * 0.5f;
                int b = f * 4;
                verts[b] = c - hu - hv; verts[b + 1] = c + hu - hv; verts[b + 2] = c + hu + hv; verts[b + 3] = c - hu + hv;
                uvs[b] = new Vector2(0, 0); uvs[b + 1] = new Vector2(su / tile, 0); uvs[b + 2] = new Vector2(su / tile, sv / tile); uvs[b + 3] = new Vector2(0, sv / tile);
                for (int k = 0; k < 4; k++) norms[b + k] = nf;
                int t = f * 6;
                tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2; tris[t + 3] = b; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
            }
            m.vertices = verts; m.normals = norms; m.uv = uvs; m.triangles = tris;
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
