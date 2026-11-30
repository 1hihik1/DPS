using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DPS.EditorTools
{
    /// <summary>Booth interior posters + passport prop + roadside signs. No colliders, shadows off, no lights.</summary>
    public static class DPSArtWorld
    {
        public const string MatFolder = "Assets/Materials/DPS_FX";
        const string Container = "DPS_Art";

        public static void BuildBoothArt()
        {
            var booth = GameObject.Find("DPS_World/Booth");
            if (booth == null) { Debug.LogWarning("[DPSArt] Booth not found"); return; }
            var root = Child(booth.transform, Container);

            // 4 humorous posters ~0.5 m tall, square, offset 8mm off walls, matte, no colliders.
            // Booth-local inner walls: BackWall x=-1.15 (+X face), SideWall_Closed z=-1.15 (+Z face), SideWall_Doorway z=+1.15 (-Z face).
            const float off = 0.008f, h = 0.55f, y = 1.35f;
            var posters = DPSArtImport.Posters;
            // Unity Quad's visible face is its -Z side, so quad forward must point INTO the wall.
            // Back wall (visible face +X): two posters pushed to the corners; the HowToPlay board sits between them.
            PlacePoster(root, "Poster_Back_1", posters[0], new Vector3(-1.15f + off, y, -0.86f), Quaternion.Euler(0f, -90f, 0f), h);
            PlacePoster(root, "Poster_Back_2", posters[1], new Vector3(-1.15f + off, y, 0.86f), Quaternion.Euler(0f, -90f, 0f), h);
            // Closed side wall (visible face +Z), left of the StartBoard (which spans local x -0.5..0.5).
            PlacePoster(root, "Poster_SideClosed", posters[2], new Vector3(-0.85f, y, -1.15f + off), Quaternion.Euler(0f, 180f, 0f), h);
            // Doorway side wall (visible face -Z).
            PlacePoster(root, "Poster_SideDoorway", posters[3], new Vector3(-0.6f, y, 1.15f - off), Quaternion.Euler(0f, 0f, 0f), h);

            // Flat open passport prop on the desk (decorative; no interactive passport system found).
            var passport = AssetDatabase.LoadAssetAtPath<Texture2D>(DPSArtImport.PassportSpread2);
            float pw = 0.20f, ph = pw * (passport != null ? passport.height / (float)passport.width : 0.5f);
            PlaceQuad(root, "Passport_Desk", DPSArtImport.PassportSpread2, MatFor(DPSArtImport.PassportSpread2, "M_Passport", false),
                // desk top surface at local y 0.88; face-up, top edge toward +X (player faces +X).
                new Vector3(0.45f, 0.884f, 0.05f), Quaternion.Euler(90f, 90f, 0f), new Vector3(pw, ph, 1f));
        }

        public static void BuildSigns()
        {
            var root = Child(null, Container + "_Signs");
            // thin dark metal pole material
            var poleMat = SolidMat("M_SignPole", new Color(0.12f, 0.12f, 0.13f), 0.3f, 0.6f);

            // STOP: roadside near checkpoint stop line / barrier, facing approaching traffic (-Z), clear of car bounds.
            var stop = Child(root.transform, "Sign_Stop");
            Pole(stop, poleMat, 0.06f, 2.3f);
            PlaceQuad(stop, "Face", DPSArtImport.SignStop, MatFor(DPSArtImport.SignStop, "M_SignStop", true),
                new Vector3(0f, 1.9f, -0.07f), Quaternion.identity, new Vector3(0.85f, 0.85f, 1f));
            stop.transform.position = new Vector3(3.7f, 0f, 1.2f);

            // DPS 50m: roadside ~30m ahead of checkpoint, facing -Z, visible before fog.
            var dps = Child(root.transform, "Sign_DPS_50m");
            Pole(dps, poleMat, 0.06f, 2.3f);
            PlaceQuad(dps, "Face", DPSArtImport.SignDps50m, MatFor(DPSArtImport.SignDps50m, "M_SignDps50m", true),
                new Vector3(0f, 1.9f, -0.07f), Quaternion.identity, new Vector3(0.9f, 0.9f, 1f));
            dps.transform.position = new Vector3(3.7f, 0f, -30f);
        }

        static void PlacePoster(Transform parent, string name, string texPath, Vector3 localPos, Quaternion rot, float h)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            float aspect = tex != null && tex.height > 0 ? tex.width / (float)tex.height : 1f;
            PlaceQuad(parent, name, texPath, MatFor(texPath, "M_" + name, false), localPos, rot, new Vector3(h * aspect, h, 1f));
        }

        static void PlaceQuad(Transform parent, string name, string texPath, Material mat, Vector3 localPos, Quaternion rot, Vector3 scale)
        {
            var old = parent.Find(name);
            GameObject go;
            if (old != null) go = old.gameObject;
            else { go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = name; var c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c); go.transform.SetParent(parent, false); }
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
        }

        static void Pole(Transform parent, Material mat, float radius, float height)
        {
            var old = parent.Find("Pole");
            GameObject go;
            if (old != null) go = old.gameObject;
            else { go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); go.name = "Pole"; var c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c); go.transform.SetParent(parent, false); }
            go.transform.localPosition = new Vector3(0f, height / 2f, 0f);
            go.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
            var r = go.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
        }

        static Material MatFor(string texPath, string name, bool alphaClip)
        {
            DPSCarKit.EnsureFolder(MatFolder);
            string path = MatFolder + "/" + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); }
            // matte, tinted slightly for night, no emission, no shadows interaction.
            mat.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.85f, 1f));
            mat.SetColor("_Color", new Color(0.82f, 0.82f, 0.85f, 1f));
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_ZWrite", 1f);
            mat.DisableKeyword("_EMISSION");
            if (alphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.SetFloat("_AlphaClip", 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = -1;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        static Material SolidMat(string name, Color color, float smooth, float metal)
        {
            DPSCarKit.EnsureFolder(MatFolder);
            string path = MatFolder + "/" + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", smooth); mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Surface", 0f); mat.DisableKeyword("_EMISSION"); mat.enableInstancing = true; EditorUtility.SetDirty(mat);
            return mat;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = parent != null ? parent.Find(name) : null;
            if (t == null && parent == null)
            {
                var found = GameObject.Find(name);
                if (found != null) t = found.transform;
            }
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }
    }
}
