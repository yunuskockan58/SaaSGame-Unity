using UnityEngine;
using SaaSGame.Adapters;

namespace SaaSGame.Office
{
    /// <summary>
    /// Reusable miniature enamel cup that follows the right hand bone; never an inventory item.
    /// </summary>
    public class OfficeMug
    {
        public static Material Ceramic;
        public static Material Brew;
        public static Mesh MugMesh;
        public static Mesh SurfaceMesh;
        public static Mesh HandleMesh;

        private static void EnsureSharedResources()
        {
            if (Ceramic != null) return;
            ColorUtility.TryParseHtmlString("#efc59b", out var ceramicColor);
            ColorUtility.TryParseHtmlString("#604139", out var brewColor);
            Ceramic = NodeHelpers.CreateStandardMaterial(ceramicColor, 0f, 0.59f);
            Brew = NodeHelpers.CreateStandardMaterial(brewColor, 0f, 0.3f);

            MugMesh = CreateCylinderMesh(0.039f, 0.03f, 0.083f, 16);
            SurfaceMesh = CreateCylinderMesh(0.032f, 0.032f, 0.002f, 14);
            HandleMesh = CreateTorusMesh(0.012f, 0.021f, 12, 6);
        }

        public static GameObject AttachTo(GameObject actor)
        {
            if (actor == null) return null;
            var rightHand = FindBone(actor.transform, "HandR");
            if (rightHand == null) rightHand = FindBone(actor.transform, "HandR_2");
            if (rightHand == null) return null;

            EnsureSharedResources();

            var cup = new GameObject("OfficeMug");
            cup.transform.SetParent(rightHand, false);
            // Pose-space calibration: the upper rim meets the mouth at the peak of Coffee.
            cup.transform.localPosition = new Vector3(-0.0082f, -0.0063f, 0.0558f);
            cup.transform.localEulerAngles = new Vector3(-0.721f, 1.152f, -0.375f) * Mathf.Rad2Deg;

            var can = new GameObject("MugBody", typeof(MeshFilter), typeof(MeshRenderer));
            can.transform.SetParent(cup.transform, false);
            can.GetComponent<MeshFilter>().sharedMesh = MugMesh;
            can.GetComponent<MeshRenderer>().sharedMaterial = Ceramic;

            var drink = new GameObject("DrinkSurface", typeof(MeshFilter), typeof(MeshRenderer));
            drink.transform.SetParent(cup.transform, false);
            drink.transform.localPosition = new Vector3(0f, 0.042f, 0f);
            drink.GetComponent<MeshFilter>().sharedMesh = SurfaceMesh;
            drink.GetComponent<MeshRenderer>().sharedMaterial = Brew;

            var ear = new GameObject("MugHandle", typeof(MeshFilter), typeof(MeshRenderer));
            ear.transform.SetParent(cup.transform, false);
            ear.transform.localPosition = new Vector3(0.037f, 0f, 0f);
            ear.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            ear.GetComponent<MeshFilter>().sharedMesh = HandleMesh;
            ear.GetComponent<MeshRenderer>().sharedMaterial = Ceramic;

            cup.SetActive(false);
            return cup;
        }

        private static Transform FindBone(Transform root, string boneName)
        {
            if (root == null) return null;
            if (root.name == boneName) return root;
            foreach (var skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.bones == null) continue;
                foreach (var bone in skinned.bones)
                {
                    if (bone != null && bone.name == boneName) return bone;
                }
            }
            foreach (Transform child in root)
            {
                var found = FindBone(child, boneName);
                if (found != null) return found;
            }
            return null;
        }

        private static Mesh CreateCylinderMesh(float topRadius, float bottomRadius, float height, int segments)
        {
            var mesh = new Mesh { name = "MugCylinder" };
            var halfH = height * 0.5f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            for (var i = 0; i <= segments; i++)
            {
                var a = i * Mathf.PI * 2f / segments;
                var ca = Mathf.Cos(a);
                var sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * bottomRadius, -halfH, sa * bottomRadius));
                norms.Add(new Vector3(ca, 0f, sa));
                verts.Add(new Vector3(ca * topRadius, halfH, sa * topRadius));
                norms.Add(new Vector3(ca, 0f, sa));
            }
            for (var i = 0; i < segments; i++)
            {
                var b0 = i * 2;
                var t0 = b0 + 1;
                var b1 = b0 + 2;
                var t1 = b0 + 3;
                tris.Add(b0); tris.Add(t0); tris.Add(t1);
                tris.Add(b0); tris.Add(t1); tris.Add(b1);
            }
            var topCenter = verts.Count;
            verts.Add(new Vector3(0f, halfH, 0f));
            norms.Add(Vector3.up);
            var botCenter = verts.Count;
            verts.Add(new Vector3(0f, -halfH, 0f));
            norms.Add(Vector3.down);
            for (var i = 0; i < segments; i++)
            {
                var a0 = i * Mathf.PI * 2f / segments;
                var a1 = (i + 1) * Mathf.PI * 2f / segments;
                var t0 = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * topRadius, halfH, Mathf.Sin(a0) * topRadius));
                norms.Add(Vector3.up);
                var t1 = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a1) * topRadius, halfH, Mathf.Sin(a1) * topRadius));
                norms.Add(Vector3.up);
                tris.Add(topCenter); tris.Add(t1); tris.Add(t0);

                var b0 = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * bottomRadius, -halfH, Mathf.Sin(a0) * bottomRadius));
                norms.Add(Vector3.down);
                var b1 = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a1) * bottomRadius, -halfH, Mathf.Sin(a1) * bottomRadius));
                norms.Add(Vector3.down);
                tris.Add(botCenter); tris.Add(b0); tris.Add(b1);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateTorusMesh(float innerRadius, float outerRadius, int rings, int ringSegments)
        {
            var mesh = new Mesh { name = "MugHandleTorus" };
            var majorR = (innerRadius + outerRadius) * 0.5f;
            var minorR = (outerRadius - innerRadius) * 0.5f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            for (var i = 0; i <= rings; i++)
            {
                var theta = i * Mathf.PI * 2f / rings;
                var ct = Mathf.Cos(theta);
                var st = Mathf.Sin(theta);
                for (var j = 0; j <= ringSegments; j++)
                {
                    var phi = j * Mathf.PI * 2f / ringSegments;
                    var cp = Mathf.Cos(phi);
                    var sp = Mathf.Sin(phi);
                    var r = majorR + minorR * cp;
                    verts.Add(new Vector3(r * ct, minorR * sp, r * st));
                    norms.Add(new Vector3(cp * ct, sp, cp * st));
                }
            }
            var stride = ringSegments + 1;
            for (var i = 0; i < rings; i++)
            {
                for (var j = 0; j < ringSegments; j++)
                {
                    var a = i * stride + j;
                    var b = (i + 1) * stride + j;
                    var c = (i + 1) * stride + j + 1;
                    var d = i * stride + j + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
