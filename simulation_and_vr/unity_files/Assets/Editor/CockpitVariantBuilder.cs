// Builds the four cockpit layout conditions (A/B/C/D) as prefabs.
// A = HH = high visibility + high accessibility   (glass walls, 4 doors)
// B = HL = high visibility + low accessibility    (glass walls, 1 door)
// C = LH = low visibility  + high accessibility   (wood walls,  4 doors)
// D = LL = low visibility  + low accessibility    (wood walls,  1 door)
//
// Materials are NOT generated here: the prefabs reuse the exact material assets the rest of the
// scene already uses for this module - M_YFFlM_01 for the counter body, Glass for the counter band
// and the glass walls, and M_YFFlM_12 for the thin counter rails - but only in the wood-wall
// conditions (C/D); in the glass-wall conditions (A/B) the rails stay in M_YFFlM_01.
//
// Source meshes: Assets/Models/Cockpit/cockpit_LA.obj (1 door) and cockpit_HA.obj (4 doors),
// already converted to Unity Y-up and to the same coordinates as 01_Cockpit in the hospital FBX.
// Each OBJ holds five groups: TABLE (counter body), TABLE_GLASS (counter glass band 物件_403),
// TABLE_TUBE (物件_395..402), WALL and FRAME (the slim architectural frame around the walls).
//
// Menu: Tools/Cockpit Variants/Build 4 Prefabs
// Batch: Unity.exe -batchmode -quit -projectPath <project> -executeMethod CockpitVariantBuilder.BuildAll

using UnityEditor;
using UnityEngine;

public static class CockpitVariantBuilder
{
    const string ObjDir = "Assets/Models/Cockpit";
    const string PrefabDir = "Assets/Models/Cockpit/Prefabs";

    const string WoodMatPath = "Assets/Materials/YughuesFreeFlooringMaterials/Materials/M_YFFlM_01.mat";
    const string TubeMatPath = "Assets/Materials/YughuesFreeFlooringMaterials/Materials/M_YFFlM_12.mat";
    const string GlassMatPath = "Assets/Floors/Zollverein Atrium/Materials/Glass.mat";
    const string FrameMatPath = "Assets/Floors/Zollverein Atrium/Materials/Metal_-_Aluminium.mat";

    [MenuItem("Tools/Cockpit Variants/Build 4 Prefabs")]
    public static void BuildAll()
    {
        EnsureFolder("Assets/Models/Cockpit", "Prefabs");

        var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMatPath);
        var tube = AssetDatabase.LoadAssetAtPath<Material>(TubeMatPath);
        var glass = AssetDatabase.LoadAssetAtPath<Material>(GlassMatPath);
        var frame = AssetDatabase.LoadAssetAtPath<Material>(FrameMatPath);
        if (wood == null || tube == null || glass == null || frame == null)
        {
            Debug.LogError("[Cockpit] Material not found. wood=" + (wood ? wood.name : "null") +
                           " tube=" + (tube ? tube.name : "null") +
                           " glass=" + (glass ? glass.name : "null") +
                           " frame=" + (frame ? frame.name : "null") +
                           "\n  expected wood : " + WoodMatPath +
                           "\n  expected tube : " + TubeMatPath +
                           "\n  expected glass: " + GlassMatPath +
                           "\n  expected frame: " + FrameMatPath);
            return;
        }

        Mesh tableLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "TABLE");
        Mesh tglassLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "TABLE_GLASS");
        Mesh tubeLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "TABLE_TUBE");
        Mesh wallLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "WALL");
        Mesh frameLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "FRAME");
        Mesh tableHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "TABLE");
        Mesh tglassHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "TABLE_GLASS");
        Mesh tubeHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "TABLE_TUBE");
        Mesh officeLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "OFFICE");
        Mesh officeHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "OFFICE");
        Mesh furnLa = LoadMesh(ObjDir + "/cockpit_LA.obj", "FURNITURE");
        Mesh furnHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "FURNITURE");
        Mesh wallHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "WALL");
        Mesh frameHa = LoadMesh(ObjDir + "/cockpit_HA.obj", "FRAME");

        if (tableLa == null || tableHa == null || wallLa == null || wallHa == null)
        {
            Debug.LogError("[Cockpit] Could not find TABLE / WALL meshes inside the cockpit OBJ files.");
            return;
        }

        // The thin counter rails (物件_395..402) only get M_YFFlM_12 in the wood-wall conditions;
        // in the glass-wall conditions they stay in the counter wood (M_YFFlM_01).
        // 物件_404 is the 2 m tall shell of the small doctor office at the north end of the cockpit:
        // in the high-visibility conditions it turns glass together with the walls.
        Build("Cockpit_HH", tableHa, tglassHa, tubeHa, officeHa, furnHa, wallHa, frameHa, frame, glass, wood, wood, glass, glass);  // A
        Build("Cockpit_HL", tableLa, tglassLa, tubeLa, officeLa, furnLa, wallLa, frameLa, frame, glass, wood, wood, glass, glass);  // B
        Build("Cockpit_LH", tableHa, tglassHa, tubeHa, officeHa, furnHa, wallHa, frameHa, null, wood, wood, wood, tube, glass);   // C
        Build("Cockpit_LL", tableLa, tglassLa, tubeLa, officeLa, furnLa, wallLa, frameLa, null, wood, wood, wood, tube, glass);   // D

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Cockpit] Built 4 prefabs in " + PrefabDir + " using " + wood.name + " / " +
                  tube.name + " / " + glass.name + " / " + frame.name);
    }

    static void Build(string name, Mesh tableMesh, Mesh counterGlassMesh, Mesh tubeMesh, Mesh officeMesh,
                      Mesh furnitureMesh, Mesh wallMesh, Mesh frameMesh, Material frameMat, Material wallMat,
                      Material officeMat, Material wood, Material tubeMat, Material glass)
    {
        var root = new GameObject(name);

        // 物件_394 is the 0.4 m panel that sits on top of the office facade (z 1.6 - 2.0 m),
        // directly above the glass band 物件_403, so it follows the office material.
        var t = new GameObject("Table");
        t.transform.SetParent(root.transform, false);
        t.AddComponent<MeshFilter>().sharedMesh = tableMesh;
        t.AddComponent<MeshRenderer>().sharedMaterial = officeMat;
        t.AddComponent<MeshCollider>().sharedMesh = tableMesh;

        if (counterGlassMesh != null)
        {
            var g = new GameObject("Table_Glass");
            g.transform.SetParent(root.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = counterGlassMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = glass;
        }

        if (tubeMesh != null)
        {
            var tb = new GameObject("Table_Tube");
            tb.transform.SetParent(root.transform, false);
            tb.AddComponent<MeshFilter>().sharedMesh = tubeMesh;
            tb.AddComponent<MeshRenderer>().sharedMaterial = tubeMat;
            tb.AddComponent<MeshCollider>().sharedMesh = tubeMesh;
        }

        if (officeMesh != null)
        {
            var of = new GameObject("Office");
            of.transform.SetParent(root.transform, false);
            of.AddComponent<MeshFilter>().sharedMesh = officeMesh;
            of.AddComponent<MeshRenderer>().sharedMaterial = officeMat;
            of.AddComponent<MeshCollider>().sharedMesh = officeMesh;
        }

        // The fitted furniture of the room - the 0.90 m work desk (物件_389) and the low curb
        // behind it (物件_382) - is copied verbatim from the original FBX and never changes.
        if (furnitureMesh != null)
        {
            var fu = new GameObject("Furniture");
            fu.transform.SetParent(root.transform, false);
            fu.AddComponent<MeshFilter>().sharedMesh = furnitureMesh;
            fu.AddComponent<MeshRenderer>().sharedMaterial = wood;
            fu.AddComponent<MeshCollider>().sharedMesh = furnitureMesh;
        }

        // Edging only exists in the glass condition; the wood condition is plain solid walls.
        if (frameMesh != null && frameMat != null)
        {
            var fm = new GameObject("Frame");
            fm.transform.SetParent(root.transform, false);
            fm.AddComponent<MeshFilter>().sharedMesh = frameMesh;
            fm.AddComponent<MeshRenderer>().sharedMaterial = frameMat;
            fm.AddComponent<MeshCollider>().sharedMesh = frameMesh;
        }

        var w = new GameObject("Walls");
        w.transform.SetParent(root.transform, false);
        w.AddComponent<MeshFilter>().sharedMesh = wallMesh;
        w.AddComponent<MeshRenderer>().sharedMaterial = wallMat;
        w.AddComponent<MeshCollider>().sharedMesh = wallMesh;

        string path = PrefabDir + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
        Object.DestroyImmediate(root);
        Debug.Log("[Cockpit] " + (ok ? "saved " : "FAILED ") + path);
    }

    static Mesh LoadMesh(string objPath, string groupName)
    {
        var importer = AssetImporter.GetAtPath(objPath) as ModelImporter;
        if (importer != null && importer.importNormals != ModelImporterNormals.Calculate)
        {
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.SaveAndReimport();
        }

        var all = AssetDatabase.LoadAllAssetsAtPath(objPath);

        // exact group name first (TABLE must not swallow TABLE_GLASS)
        foreach (var o in all)
            if (o is Mesh m && m.name.Trim().ToUpperInvariant() == groupName)
                return m;
        foreach (var o in all)
            if (o is Mesh m && m.name.ToUpperInvariant().Contains(groupName))
                return m;

        // fallback: largest remaining mesh is the table, smallest is the wall shell
        Mesh best = null;
        foreach (var o in all)
        {
            if (!(o is Mesh m)) continue;
            bool bigger = best == null || m.vertexCount > best.vertexCount;
            if (groupName == "WALL" ? (best == null || m.vertexCount < best.vertexCount) : bigger)
                best = m;
        }
        return best;
    }

    static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + child))
            AssetDatabase.CreateFolder(parent, child);
    }
}
