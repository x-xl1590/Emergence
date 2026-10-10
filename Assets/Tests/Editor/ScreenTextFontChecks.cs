using System;
using System.Reflection;
using Perception.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Perception.EditorTests
{
    public static class ScreenTextFontChecks
    {
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅供隔离工程。");
            const string path = "Assets/Art/fonts/fonts/NotoSansSC-Medium.asset";
            Debug.Log("FONT_MAIN_TYPE: " + AssetDatabase.LoadMainAssetAtPath(path)?.GetType().FullName);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null || font.material == null || font.material.shader == null ||
                font.atlasTextures.Length == 0 || font.atlasTextures[0] == null)
                throw new Exception("中文字体、材质、Shader 或图集缺失。");
            font.ReadFontAssetDefinition();
            EditorSceneManager.OpenScene("Assets/Scenes/PerceptionWatcher.unity");
            foreach (var cue in Object.FindObjectsOfType<ScreenTextCue>(true))
            {
                string text = new SerializedObject(cue).FindProperty("_text").stringValue;
                foreach (char character in text)
                    if (!char.IsWhiteSpace(character) && !font.HasCharacter(character, true))
                        throw new Exception("字体缺少当前文案字符：" + character);
            }
            var label = Object.FindObjectOfType<ScreenTextPresenter>().GetComponentInChildren<TMP_Text>();
            label.font = font;
            label.fontSharedMaterial = font.material;
            label.text = "没有声音，没有方向，仿佛宇宙初开之前的混沌";
            label.ForceMeshUpdate(true);
            if (label.textInfo.characterCount != label.text.Length) throw new Exception("中文文本解析失败。");
            // 即使组件已经禁用，清理入口也不应创建背景子对象。
            var presentation = Object.FindObjectOfType<SenseUnlockPresentation>(true);
            var setter = typeof(SenseUnlockPresentation).GetMethod("SetBackdrop", BindingFlags.Instance | BindingFlags.NonPublic);
            int before = presentation.transform.childCount;
            setter.Invoke(presentation, new object[] { 0f });
            if (presentation.transform.childCount != before) throw new Exception("隐藏操作创建了背景。");
            setter.Invoke(presentation, new object[] { 1f });
            var backdrop = presentation.transform.Find("Unlock Charcoal Backdrop");
            if (backdrop == null || !backdrop.GetComponent<MeshRenderer>().enabled) throw new Exception("背景无法正常显示。");
            setter.Invoke(presentation, new object[] { 0f });
            if (backdrop.GetComponent<MeshRenderer>().enabled) throw new Exception("已有背景未隐藏。");
            Debug.Log("SCREEN_TEXT_FONT_AND_BACKDROP_PASS");
            // 不保存测试用字幕或临时背景。
        }
    }
}
