using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DPS.EditorTools
{
    /// <summary>
    /// Seated 3D driver (man 1.fbx posed and baked to a static mesh, so Quest pays nothing for skinning) and the
    /// Gun_M41D contraband prefab. Apply() mounts both into an fbx car under construction; the assets are generated once.
    /// </summary>
    public static class DPSCarExtras
    {
        const string ManPath = "Assets/Models/Characters/man 1.fbx";
        const string GunPath = "Assets/Models/Props/Gun_M41D.fbx";
        const string DriverMesh = "Assets/Models/Characters/Generated/DriverSeated_Mesh.asset";
        const string GunMesh = "Assets/Models/Props/Generated/Gun_M41D_Split.asset";
        const string GunPrefab = "Assets/Prefabs/ContrabandGun.prefab";
        const string DriverMats = "Assets/Materials/DPS_Driver";
        const string PropMats = "Assets/Materials/DPS_Props";
        const float SeatedHeight = 0.86f; // seat cushion to top of head
        const float GunLength = 0.72f;

        [MenuItem("DPS/Rebuild Driver + Contraband Gun (and cars)")]
        public static void RebuildAll()
        {
            BakeDriver();
            BuildGunPrefab();
            DPSCarKit.OpenScene();
            DPSVazCarBuilder.BuildPrefab();
            DPSVaz06CarBuilder.BuildPrefab();
            DPSNivaCarBuilder.BuildPrefab();
            DPSCarKit.WireFleet();
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        /// <summary>Replaces the primitive driver with the baked seated mesh and wires the gun as contraband.
        /// seat = root-local point on the seat cushion straight under the driver's hip joint.</summary>
        public static void Apply(Transform root, Vector3 seat)
        {
            foreach (var n in new[] { "Visuals/Driver_Torso", "Visuals/Driver_Head" })
            {
                var t = root.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(DriverMesh) ?? BakeDriver();
            var driver = new GameObject("Driver_Seated", typeof(MeshFilter), typeof(MeshRenderer));
            driver.transform.SetParent(root.Find("Visuals"), false);
            driver.transform.localPosition = seat;
            driver.GetComponent<MeshFilter>().sharedMesh = mesh;
            Finish(driver.GetComponent<MeshRenderer>(), new[] { Mat(DriverMats, "Jacket"), Mat(DriverMats, "Skin"), Mat(DriverMats, "Pants"),
                Mat(DriverMats, "Shoes"), Mat(DriverMats, "Hair") });

            var gun = AssetDatabase.LoadAssetAtPath<GameObject>(GunPrefab) ?? BuildGunPrefab();
            DPSCarKit.Set(root.GetComponent<TrunkCargoSpawner>(), "contrabandPrefab", gun);
        }

        // ------------------------------------------------------------------ driver

        static readonly Color[] Tones =
        {
            new Color(0.24f, 0.29f, 0.38f), // jacket: slate blue, readable at night without glowing
            new Color(0.80f, 0.60f, 0.47f), // skin
            new Color(0.13f, 0.13f, 0.15f), // trousers
            new Color(0.06f, 0.05f, 0.05f), // shoes
            new Color(0.08f, 0.06f, 0.05f), // hair, eyes, brows: near-black so it never reads as skin under headlights
        };

        public static Mesh BakeDriver()
        {
            MakeReadable(ManPath);
            var man = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ManPath));
            try
            {
                var smr = man.GetComponentInChildren<SkinnedMeshRenderer>();
                var rest = new Mesh(); // standing pose in metres, for the hairline test
                smr.BakeMesh(rest, true);
                var restV = rest.vertices;
                Object.DestroyImmediate(rest);
                Pose(man.transform);
                var baked = new Mesh();
                smr.BakeMesh(baked, true);

                var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>();
                var subs = new List<int>[5];
                for (var i = 0; i < 5; i++) subs[i] = new List<int>();

                var weights = smr.sharedMesh.boneWeights;
                var restMtx = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var srcTris = smr.sharedMesh.triangles;
                var cls = new int[srcTris.Length / 3];
                for (var t = 0; t < cls.Length; t++)
                {
                    int a = srcTris[t * 3], b1 = srcTris[t * 3 + 1], c = srcTris[t * 3 + 2];
                    var centroid = restMtx.MultiplyPoint3x4((restV[a] + restV[b1] + restV[c]) / 3f);
                    cls[t] = Classify(smr.bones[weights[a].boneIndex0].name, centroid);
                }
                Append(baked, Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one), verts, norms, uvs, subs, cls);
                foreach (var mr in man.GetComponentsInChildren<MeshRenderer>())
                    Append(mr.GetComponent<MeshFilter>().sharedMesh, mr.transform.localToWorldMatrix, verts, norms, uvs, subs, null);

                // Origin = seat contact under the hip joint; uniform scale to the seated height.
                var hip = man.transform.Find("Man 1/spine").position;
                var seatY = float.MaxValue; var top = float.MinValue;
                foreach (var v in verts)
                {
                    top = Mathf.Max(top, v.y);
                    if (Mathf.Abs(v.z - hip.z) < 0.15f && Mathf.Abs(v.x - hip.x) < 0.2f) seatY = Mathf.Min(seatY, v.y);
                }
                var origin = new Vector3(hip.x, seatY, hip.z);
                var s = SeatedHeight / (top - seatY);
                for (var i = 0; i < verts.Count; i++) verts[i] = (verts[i] - origin) * s;

                var mesh = new Mesh { name = "DriverSeated_Mesh", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs);
                mesh.subMeshCount = 5;
                for (var i = 0; i < 5; i++) mesh.SetTriangles(subs[i], i);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                Object.DestroyImmediate(baked);
                Debug.Log("[DPS Driver] baked " + mesh.triangles.Length / 3 + " tris, raw seated height " + (top - seatY).ToString("F3") + " m, scale " + s.ToString("F3"));
                return SaveMesh(mesh, DriverMesh);
            }
            finally { Object.DestroyImmediate(man); }
        }

        // Faces +Z. Knees slightly up and shins angled forward keep the feet above the 0.35 m floor line of all three cars.
        static void Pose(Transform man)
        {
            Transform B(string n) => DPSCarKit.Part(man, n);
            B("spine.001").rotation = Quaternion.AngleAxis(-8f, Vector3.right) * B("spine.001").rotation; // light recline
            B("spine.004").rotation = Quaternion.AngleAxis(8f, Vector3.right) * B("spine.004").rotation;  // head upright
            foreach (var side in new[] { -1f, 1f })
            {
                var sx = side < 0 ? ".L" : ".R";
                Aim(B("thigh" + sx), B("shin" + sx), new Vector3(0.06f * side, 0.5f, 1f));
                Aim(B("shin" + sx), B("foot" + sx), new Vector3(0f, -0.6f, 0.8f));
                Aim(B("foot" + sx), B("toe" + sx), new Vector3(0f, 0.1f, 1f));
                Aim(B("upper_arm" + sx), B("forearm" + sx), new Vector3(0.05f * side, -0.6f, 0.8f));
                Aim(B("forearm" + sx), B("hand" + sx), new Vector3(-0.15f * side, 0.35f, 1f));
            }
        }

        static void Aim(Transform bone, Transform child, Vector3 dir) =>
            bone.rotation = Quaternion.FromToRotation(child.position - bone.position, dir.normalized) * bone.rotation;

        // The whole Man 1_body head is skin; only Man 1_eyes / Man 1_eyebrow (separate meshes) use the dark Hair material.
        static int Classify(string bone, Vector3 centroid)
        {
            if (bone.StartsWith("thigh") || bone.StartsWith("shin")) return 2;
            if (bone.StartsWith("foot") || bone.StartsWith("heel") || bone.StartsWith("toe")) return 3;
            if (bone == "spine.004" || bone == "spine.005" || bone == "spine.006" || bone.StartsWith("hand") || bone.StartsWith("palm")
                || bone.StartsWith("f_") || bone.StartsWith("thumb")) return 1;
            return 0;
        }

        static void Append(Mesh m, Matrix4x4 mtx, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int>[] subs, int[] cls)
        {
            var b = verts.Count;
            foreach (var v in m.vertices) verts.Add(mtx.MultiplyPoint3x4(v));
            foreach (var n in m.normals) norms.Add(mtx.MultiplyVector(n).normalized);
            var uv = m.uv;
            for (var i = 0; i < m.vertexCount; i++) uvs.Add(i < uv.Length ? uv[i] : Vector2.zero);
            var tris = m.triangles;
            for (var i = 0; i < tris.Length; i += 3)
            {
                var k = cls == null ? 4 : cls[i / 3]; // per-triangle class (null: eyes/brows stay dark)
                subs[k].Add(b + tris[i]); subs[k].Add(b + tris[i + 1]); subs[k].Add(b + tris[i + 2]);
            }
        }

        // -------------------------------------------------------------------- gun

        public static GameObject BuildGunPrefab()
        {
            MakeReadable(GunPath);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(GunPath).GetComponent<MeshFilter>().sharedMesh;
            // Raw mesh: barrel along X (muzzle at -X), grip/magazine towards -Z, Y is the thin axis. Kept as is,
            // so the gun lies flat on its side with the length across the trunk width.
            var b = src.bounds;
            var s = GunLength / b.size.x;
            var raw = src.vertices;
            var verts = new Vector3[raw.Length];
            for (var i = 0; i < raw.Length; i++) verts[i] = (raw[i] - b.center) * s;
            var tris = src.triangles;
            var metal = new List<int>(); var accent = new List<int>();
            for (var i = 0; i < tris.Length; i += 3)
            {
                var cz = (raw[tris[i]].z + raw[tris[i + 1]].z + raw[tris[i + 2]].z) / 3f;
                (cz < -0.9f ? accent : metal).AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
            }
            var mesh = new Mesh { name = "Gun_M41D_Split" };
            mesh.vertices = verts; mesh.normals = src.normals; mesh.uv = src.uv;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(metal, 0); mesh.SetTriangles(accent, 1);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, GunMesh);

            var root = new GameObject("ContrabandGun");
            try
            {
                var vis = new GameObject("Gun_M41D", typeof(MeshFilter), typeof(MeshRenderer));
                vis.transform.SetParent(root.transform, false);
                vis.GetComponent<MeshFilter>().sharedMesh = mesh;
                Finish(vis.GetComponent<MeshRenderer>(), new[] { Mat(PropMats, "Gunmetal"), Mat(PropMats, "GunGrip") });

                var box = root.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size + Vector3.one * 0.01f;
                var body = root.AddComponent<Rigidbody>();
                body.mass = 3.6f;
                var grab = root.AddComponent<XRGrabInteractable>();
                GrabTuning.Apply(grab);
                GrabTuning.MakeHoldable(grab, body);
                Debug.Log("[DPS Gun] " + tris.Length / 3 + " tris, size " + mesh.bounds.size.ToString("F3"));
                return PrefabUtility.SaveAsPrefabAsset(root, GunPrefab);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---------------------------------------------------------------- helpers

        static void Finish(MeshRenderer r, Material[] mats)
        {
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Material Mat(string folder, string key)
        {
            DPSCarKit.EnsureFolder(folder);
            var path = folder + "/M_" + key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            var color = key == "Gunmetal" ? new Color(0.20f, 0.21f, 0.23f) : key == "GunGrip" ? new Color(0.36f, 0.33f, 0.27f)
                : Tones[System.Array.IndexOf(new[] { "Jacket", "Skin", "Pants", "Shoes", "Hair" }, key)];
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", key == "Gunmetal" ? 0.55f : 0f);
            mat.SetFloat("_Smoothness", key == "Gunmetal" ? 0.45f : key == "Skin" ? 0.3f : 0.15f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void MakeReadable(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp.isReadable) return;
            imp.isReadable = true;
            imp.SaveAndReimport();
        }

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            DPSCarKit.EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            // CopySerialized left stale GPU buffers (renders kept showing the old submesh split), so rewrite through the Mesh API.
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices); existing.SetNormals(mesh.normals); existing.SetUVs(0, mesh.uv);
            existing.subMeshCount = mesh.subMeshCount;
            for (var i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            existing.name = mesh.name;
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
