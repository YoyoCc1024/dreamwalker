using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dreamwalker.EditorTools
{
    /// <summary>
    /// 選單「沉夢行者 > 建立灰盒房間和玩家」：一鍵擺好地板、四面牆、幾個方塊、闇柱測試區和玩家。
    /// 選單「沉夢行者 > 加上闇柱測試區（房間已經建好時用）」：替之前建好的場景補上闇柱。
    /// 這支檔案一定要放在名叫 Editor 的資料夾裡，只在 Unity 編輯器裡用，不會進到遊戲。
    /// 做錯了可以按 Ctrl/Cmd + Z 復原。
    /// </summary>
    public static class GreyboxRoomMenu
    {
        private const string UndoName = "建立灰盒房間和玩家";

        [MenuItem("沉夢行者/建立灰盒房間和玩家")]
        private static void Build()
        {
            if (Object.FindAnyObjectByType<FirstPersonController>() != null)
            {
                bool again = EditorUtility.DisplayDialog("沉夢行者",
                    "場景裡已經有玩家了。還要再建一組嗎？", "再建一組", "取消");
                if (!again) return;
            }

            Undo.SetCurrentGroupName(UndoName);
            int group = Undo.GetCurrentGroup();

            GameObject room = BuildRoom();
            BuildPillarTestArea(room);
            BuildPlayer();

            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        [MenuItem("沉夢行者/加上闇柱測試區（房間已經建好時用）")]
        private static void AddPillarToExistingScene()
        {
            Undo.SetCurrentGroupName(PillarUndoName);
            int group = Undo.GetCurrentGroup();

            // 玩家加上放闇柱的腳本。
            FirstPersonController player = Object.FindAnyObjectByType<FirstPersonController>();
            if (player == null)
            {
                EditorUtility.DisplayDialog("沉夢行者", "場景裡找不到玩家。請先用「建立灰盒房間和玩家」。", "好");
                return;
            }
            if (player.GetComponent<DarkPillarCaster>() == null)
            {
                Undo.AddComponent<DarkPillarCaster>(player.gameObject);
            }

            // 地板標成不能丟錨點；測試區沒有的話補上。
            GameObject room = GameObject.Find("GreyboxRoom");
            if (room != null)
            {
                Transform floor = room.transform.Find("Floor");
                if (floor != null && floor.GetComponent<NotAnchorable>() == null)
                {
                    Undo.AddComponent<NotAnchorable>(floor.gameObject);
                }
                if (room.transform.Find(TestAreaName) == null) BuildPillarTestArea(room);
            }
            else
            {
                EditorUtility.DisplayDialog("沉夢行者",
                    "找不到 GreyboxRoom，只替玩家加上了闇柱。測試區要在灰盒房間裡才擺得進去。", "好");
            }

            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = player.gameObject;
        }

        private const string PillarUndoName = "加上闇柱測試區";
        private const string TestAreaName = "PillarTestArea";

        /// <summary>
        /// 闇柱測試區，在房間北邊：
        /// 一塊錨點方塊（AnchorBlock），往西邊的牆有兩條路線：
        /// z = 6 放一個會被碾碎的測試方塊，z = 8 放一個推得動但不會碎的木箱。
        /// </summary>
        private static void BuildPillarTestArea(GameObject room)
        {
            GameObject area = new GameObject(TestAreaName);
            Undo.RegisterCreatedObjectUndo(area, UndoName);
            Undo.SetTransformParent(area.transform, room.transform, UndoName);
            area.transform.localPosition = Vector3.zero;

            // 錨點方塊：西面（x = 2.5）朝著西牆，從這裡長出闇柱。
            Box(area, "AnchorBlock", new Vector3(3f, 1f, 7f), Vector3.zero, new Vector3(1f, 2f, 4f));

            // 會被碾碎的測試方塊（代替敵人）。
            GameObject cube = Movable(area, "Crushable_TestCube", new Vector3(-4f, 0.4f, 6f), 0.8f, 5f);
            Undo.AddComponent<CrushableTestCube>(cube);

            // 推得動、不會碎的木箱：被夾在牆上時，闇柱會停住。
            Movable(area, "Crate_NotCrushable", new Vector3(-4f, 0.4f, 8f), 0.8f, 20f);
        }

        private static GameObject Movable(GameObject parent, string name, Vector3 pos, float size, float mass)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(go, UndoName);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * size;
            go.isStatic = false;
            Rigidbody rb = Undo.AddComponent<Rigidbody>(go);
            rb.mass = mass;
            return go;
        }

        private static GameObject BuildRoom()
        {
            GameObject room = new GameObject("GreyboxRoom");
            Undo.RegisterCreatedObjectUndo(room, UndoName);

            // 地板：Plane 本身是 10 x 10 公尺，放大 2 倍 = 20 x 20 公尺，表面在 y = 0。
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Setup(floor, room, "Floor", new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(2f, 1f, 2f));
            Undo.AddComponent<NotAnchorable>(floor); // 地板不能丟闇柱錨點

            // 四面牆：高 4 公尺、厚 0.5 公尺。
            Box(room, "Wall_North", new Vector3(0f, 2f, 10.25f), Vector3.zero, new Vector3(21f, 4f, 0.5f));
            Box(room, "Wall_South", new Vector3(0f, 2f, -10.25f), Vector3.zero, new Vector3(21f, 4f, 0.5f));
            Box(room, "Wall_East", new Vector3(10.25f, 2f, 0f), Vector3.zero, new Vector3(0.5f, 4f, 20f));
            Box(room, "Wall_West", new Vector3(-10.25f, 2f, 0f), Vector3.zero, new Vector3(0.5f, 4f, 20f));

            // 幾個試走用的東西：矮箱子（試跳）、柱子（之後試錨點）、斜坡（試上下坡）。
            Box(room, "LowBox", new Vector3(3f, 0.4f, 4f), Vector3.zero, new Vector3(1.5f, 0.8f, 1.5f));
            Box(room, "Pillar", new Vector3(-4f, 2f, 3f), Vector3.zero, new Vector3(1f, 4f, 1f));
            Box(room, "Ramp", new Vector3(5f, 0.5f, -4.65f), new Vector3(20f, 0f, 0f), new Vector3(3f, 0.3f, 5f));
            Box(room, "Platform", new Vector3(5f, 0.75f, -8.5f), Vector3.zero, new Vector3(3f, 1.5f, 3f));
            return room;
        }

        private static void BuildPlayer()
        {
            GameObject player = new GameObject("Player");
            Undo.RegisterCreatedObjectUndo(player, UndoName);
            // 站在房間中間偏南，面向北邊。腳底在 y = 0.1，避免一開始卡進地板。
            player.transform.position = new Vector3(0f, 0.1f, -6f);

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.05f;

            player.AddComponent<PlayerInputReader>();
            MouseLook look = player.AddComponent<MouseLook>();
            player.AddComponent<FirstPersonController>();
            player.AddComponent<DarkPillarCaster>();

            // 用場景原本的 Main Camera；沒有的話新做一個。
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                Undo.RegisterCreatedObjectUndo(camGo, UndoName);
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.tag = "MainCamera";
            }

            Undo.SetTransformParent(cam.transform, player.transform, UndoName);
            Undo.RecordObject(cam.transform, UndoName);
            cam.transform.localPosition = new Vector3(0f, 1.6f, 0f); // 眼睛高度
            cam.transform.localRotation = Quaternion.identity;
            cam.transform.localScale = Vector3.one;
            Undo.RecordObject(cam, UndoName);
            cam.nearClipPlane = 0.05f;

            SerializedObject so = new SerializedObject(look);
            so.FindProperty("cameraTransform").objectReferenceValue = cam.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = player;
        }

        private static void Box(GameObject parent, string name, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            Setup(GameObject.CreatePrimitive(PrimitiveType.Cube), parent, name, pos, euler, scale);
        }

        private static void Setup(GameObject go, GameObject parent, string name, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            Undo.RegisterCreatedObjectUndo(go, UndoName);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.isStatic = true;
        }
    }
}
