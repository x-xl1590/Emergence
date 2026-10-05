using System;
using System.Collections.Generic;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    /// <summary>增量接入当前场景，不重建房间、机关或现有角色。</summary>
    public static class HearingSetup
    {
        public static void InstallBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离批处理工程使用。");
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            Install();
            EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("Perception/接入听觉与歌唱 NPC")]
        public static void Install()
        {
            if (Application.isPlaying) return;
            var player = Find<PlayerController>();
            var group = Find<WorldVisualGroup>();
            var lineMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Opening/OpeningLine.mat");
            if (player == null || group == null || lineMaterial == null)
                throw new InvalidOperationException("当前场景缺少 PlayerController、WorldVisualGroup 或开场线条材质。");
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("接入听觉与歌唱 NPC");
            var field = Find<SoundField>();
            if (field == null) field = New("Sound Field", null).AddComponent<SoundField>();
            var sensor = Add<HearingSensor>(player.gameObject);
            Set(sensor, "_senses", player.GetComponent<SenseController>());
            Set(sensor, "_field", field);
            var presenter = Add<HearingPresenter>(player.gameObject);
            Set(presenter, "_sensor", sensor);
            Set(presenter, "_viewCamera", Camera.main);
            Set(presenter, "_lineMaterial", lineMaterial);
            var interaction = Add<InteractionController>(player.gameObject);
            Set(interaction, "_senses", player.GetComponent<SenseController>());
            Set(interaction, "_player", player);
            Edit(interaction, d => d.FindProperty("_interactionBlockers").intValue = LayerMask.GetMask("VisionBlocker"));
            Set(player, "_interaction", interaction);

            foreach (var plate in All<PressurePlate>()) WireMechanism(plate, field);
            foreach (var door in All<Door>()) WireMechanism(door, field);
            SensePickup pickup = null;
            foreach (var candidate in All<SensePickup>())
                if (new SerializedObject(candidate).FindProperty("_sense").intValue == (int)SenseKind.Hearing) pickup = candidate;
            if (pickup == null)
            {
                Vector3 point = ChoosePosition(player.transform.position, 1.4f, Vector2.right);
                var item = New("Hearing Pickup", group.transform);
                item.transform.position = point;
                item.AddComponent<CircleCollider2D>().isTrigger = true;
                item.GetComponent<CircleCollider2D>().radius = 0.28f;
                pickup = item.AddComponent<SensePickup>();
                Edit(pickup, d => d.FindProperty("_sense").intValue = (int)SenseKind.Hearing);
                var diamond = item.AddComponent<DiamondVisual>();
                Set(diamond, "_material", lineMaterial);
                Edit(diamond, d =>
                {
                    d.FindProperty("_radius").floatValue = 0.16f;
                    d.FindProperty("_color").colorValue = new Color(0.48f, 0.78f, 0.76f, 0.9f);
                });
            }
            if (Find<SingingNpc>() == null)
            {
                Vector3 point = ChoosePosition(player.transform.position, 3f, Vector2.up);
                var npc = New("Singing NPC", group.transform);
                npc.transform.position = point;
                npc.AddComponent<CircleCollider2D>().radius = 0.25f;
                Set(npc.AddComponent<SoundEmitter>(), "_field", field);
                npc.AddComponent<SingingNpc>();
                var body = New("Body", npc.transform);
                var visual = body.AddComponent<SpriteRenderer>();
                visual.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Tiles/PrototypeRoom/Tile32.png");
                visual.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Tiles/PrototypeRoom/TileUnlit.mat");
                visual.color = new Color(0.42f, 0.66f, 0.64f);
                visual.sortingOrder = 5;
                body.transform.localScale = Vector3.one * (0.4f / visual.sprite.bounds.size.x);
                Edit(group, d =>
                {
                    var list = d.FindProperty("_renderers");
                    int index = list.arraySize++;
                    list.GetArrayElementAtIndex(index).objectReferenceValue = visual;
                });
            }
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Undo.CollapseUndoOperations(undo);
            Debug.Log("HEARING_SETUP：沿用当前房间与机关；听觉拾取物和 NPC 已接线，AudioClip 保持空引用。");
        }

        private static void WireMechanism(Component target, SoundField field)
        {
            var emitter = Add<SoundEmitter>(target.gameObject);
            Set(emitter, "_field", field);
            var visual = new SerializedObject(target).FindProperty("_visual").objectReferenceValue as Component;
            if (visual != null) Set(emitter, "_origin", visual.transform);
            Add<MechanismSoundRelay>(target.gameObject);
        }

        internal static Vector3 ChoosePosition(Vector3 player, float distance, Vector2 direction)
        {
            var maps = All<Tilemap>();
            Physics2D.SyncTransforms();
            var reserved = new List<Vector3> { player };
            foreach (var pickup in All<SensePickup>()) reserved.Add(pickup.transform.position);
            foreach (var motor in All<ActorMotor2D>()) reserved.Add(motor.transform.position);
            foreach (var plate in All<PressurePlate>()) reserved.Add(plate.transform.position);
            foreach (var door in All<Door>()) reserved.Add(door.transform.position);
            float best = float.PositiveInfinity;
            Vector3 result = player;
            // 地板可只作装饰。以玩家为起点搜索连通空位，不要求已铺地板。
            const float step = 0.25f;
            var queue = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            var adjacent = new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            queue.Enqueue(Vector2Int.zero);
            visited.Add(Vector2Int.zero);
            var hits = new Collider2D[16];
            var filter = new ContactFilter2D { useTriggers = false };
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                Vector3 point = player + new Vector3(cell.x * step, cell.y * step);
                bool clear = true;
                int count = Physics2D.OverlapCircle(point, 0.3f, filter, hits);
                for (int i = 0; i < count; i++)
                    if (hits[i].GetComponentInParent<PlayerController>() == null) clear = false;
                for (int x = -1; x <= 1 && clear; x++)
                    for (int y = -1; y <= 1 && clear; y++)
                        foreach (var wall in maps)
                            if (wall.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                wall.HasTile(wall.WorldToCell(point + new Vector3(x * 0.3f, y * 0.3f)))) clear = false;
                if (!clear && cell != Vector2Int.zero) continue;
                foreach (var offset in adjacent)
                {
                    var next = cell + offset;
                    if (next.sqrMagnitude <= 24 * 24 && visited.Add(next)) queue.Enqueue(next);
                }
                foreach (var other in reserved) if (Vector2.Distance(other, point) < 0.85f) clear = false;
                float score = ((Vector2)(point - player) - direction * distance).sqrMagnitude;
                if (clear && score < best) { best = score; result = point; }
            }
            if (float.IsPositiveInfinity(best)) throw new InvalidOperationException("玩家附近未找到连通空位，请检查出生点与墙体的间距。");
            Debug.Log("听觉对象放置于 " + result);
            return result;
        }

        private static GameObject New(string name, Transform parent)
        {
            var item = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(item, "接入听觉");
            item.transform.SetParent(parent, false);
            return item;
        }
        private static T Add<T>(GameObject item) where T : Component => item.GetComponent<T>() ?? Undo.AddComponent<T>(item);
        private static T Find<T>() where T : Component { var all = All<T>(); return all.Count > 0 ? all[0] : null; }
        private static List<T> All<T>() where T : Component
        {
            var result = new List<T>();
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects()) result.AddRange(root.GetComponentsInChildren<T>(true));
            return result;
        }
        private static void Edit(Object target, Action<SerializedObject> edit)
        {
            var data = new SerializedObject(target);
            edit(data);
            data.ApplyModifiedProperties();
        }
        private static void Set(Object target, string field, Object value) => Edit(target, d => d.FindProperty(field).objectReferenceValue = value);
    }
}
