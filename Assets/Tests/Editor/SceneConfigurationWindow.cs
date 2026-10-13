using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.EditorTests
{
    /// <summary>编辑器配置导航；直接选择原场景组件，不创建第二份配置或运行时依赖。</summary>
    public sealed class SceneConfigurationWindow : EditorWindow
    {
        private Vector2 _scroll;
        private int _section;
        private Component[] _items = new Component[0];
        private static readonly string[] Titles = { "开场与流程", "玩家与感官", "重生与传送", "怪物与NPC", "机关与箱子", "区域与气味", "界面与字幕", "音乐与世界声音", "美术与灯光" };
        private static readonly string[][] Types = {
            new[] { "LevelFlow", "OpeningPrelude", "OpeningSequenceController", "OpeningSuspendedDiamond", "GameSaveController" },
            new[] { "PlayerController", "PlayerInputReader", "ActorMotor2D", "SenseController", "VisionSensor", "Health", "TouchInteractor", "PlayerAppearance", "PlayerWalkAnimator" },
            new[] { "PlayerRespawn", "RespawnHint", "LevelEnd", "RespawnPointTrigger" },
            new[] { "EnemyBrain", "DarknessWatcher", "PatrolRoute", "SingingNpc" },
            new[] { "Door", "PressurePlate", "DualPlateCharge", "PasswordTerminal", "PushableBox" },
            new[] { "HearingNoiseArea", "HearingNoiseLoad", "AmbientProjectileEmitter", "RectangularWrapArea", "ScentMarker", "ScentTrail" },
            new[] { "PauseMenuController", "ScreenTextPresenter", "OpeningTextCues", "ScreenTextCue", "NpcDialogueView", "SaveMenuController", "AudioSettingsPanel" },
            new[] { "GameplayAudioDirector", "MusicManager", "SfxManager", "SoundField", "SoundEmitter" },
            new[] { "WorldVisualGroup", "CourtyardSunlight", "CourtyardSunShafts", "CartoonCourtyardMechanismVisual", "PropAppearance", "WallContactPresenter" }
        };
        [MenuItem("Perception/整理/场景配置导航")]
        public static void ShowWindow()
        {
            var window = GetWindow<SceneConfigurationWindow>("场景配置导航");
            window.minSize = new Vector2(460f, 520f);
        }
        private void OnEnable() { Refresh(); EditorApplication.hierarchyChanged += Refresh; }
        private void OnDisable() => EditorApplication.hierarchyChanged -= Refresh;
        private void Refresh()
        {
            var scene = SceneManager.GetActiveScene();
            _items = scene.IsValid() ? scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(c => c != null).Cast<Component>().OrderBy(c => SceneHierarchyOrganizer.PathOf(c.transform)).ToArray() : new Component[0];
            Repaint();
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("选择分类，再点“定位配置”。Inspector 显示的是原组件；不会复制配置。静态交互保留在 Walls 下以维持刚体归属，常驻区域不受开场 World 启用控制。", MessageType.Info);
            int next = EditorGUILayout.Popup("配置分类", _section, Titles);
            if (next != _section) { _section = next; _scroll = Vector2.zero; }
            if (GUILayout.Button("刷新当前场景")) Refresh();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var item in _items)
            {
                if (item == null || !Types[_section].Contains(item.GetType().Name)) continue;
                if (_section == 1 && item.GetType().Name == "ActorMotor2D" && item.GetComponent<Perception.Player.PlayerController>() == null) continue;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(item.GetType().Name + " — " + item.name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(SceneHierarchyOrganizer.PathOf(item.transform), EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("定位配置")) { Selection.activeObject = item; EditorGUIUtility.PingObject(item.gameObject); }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
