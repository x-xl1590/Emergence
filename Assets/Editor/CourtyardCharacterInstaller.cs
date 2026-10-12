using System;
using System.Linq;
using Perception.Player;
using Perception.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Editor
{
    /// <summary>庭院接入前验证并复用现有角色动画；不导入重复角色、不修改任何角色或物理设置。</summary>
    public static class CourtyardCharacterInstaller
    {
        private const string ExistingSheet = "Assets/Art/Characters/Player/walk_outline_3px.png";
        private const string ExistingController = "Assets/Art/Characters/Player/PlayerOutlined.controller";

        /// <summary>保留原调用入口；当前正式项目已有完整角色动画，因此此方法只验证，不写入场景或资产。</summary>
        public static void Install(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("角色校验需要已加载的场景。");
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("角色接入校验需在编辑模式执行。");
            var appearances = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerAppearance>(true)).ToArray();
            if (appearances.Length != 1) throw new InvalidOperationException("目标场景必须恰有一个正式 PlayerAppearance。");
            var appearance = appearances[0];
            var renderer = appearance.CharacterRenderer;
            if (renderer == null || renderer.sprite == null || !renderer.transform.IsChildOf(appearance.transform))
                throw new InvalidOperationException("已有正式角色图片引用无效；庭院接入不会自动重建或覆盖角色系统。");
            var animator = renderer.GetComponent<Animator>();
            var driver = appearance.GetComponent<FourDirectionAnimator>();
            if (animator == null || !animator.enabled || animator.runtimeAnimatorController == null ||
                driver == null || !driver.enabled || driver.VisualAnimator != animator || appearance.GetComponent<Rigidbody2D>() == null)
                throw new InvalidOperationException("已有角色 Animator / FourDirectionAnimator 接线不完整；请先检查原角色接入。");
            if (AssetDatabase.GetAssetPath(renderer.sprite) != ExistingSheet ||
                AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) != ExistingController)
                throw new InvalidOperationException("角色资源已发生后续变化；庭院接入保持原设置，请先检查当前角色资产。");
            var frames = AssetDatabase.LoadAllAssetsAtPath(ExistingSheet).OfType<Sprite>().ToArray();
            if (frames.Length != 16 || frames.Any(sprite => sprite.rect.width != 1024f || sprite.rect.height != 1408f))
                throw new InvalidOperationException("原角色图集应保留16张1024×1408切片。");
            var controller = animator.runtimeAnimatorController as AnimatorController;
            if (controller == null) throw new InvalidOperationException("已有角色控制器不是预期的 AnimatorController 资产。");
            var parameters = controller.parameters.Select(parameter => parameter.name).ToArray();
            if (!parameters.Contains(FourDirectionAnimator.IsMovingParameter) ||
                !parameters.Contains(FourDirectionAnimator.FacingXParameter) ||
                !parameters.Contains(FourDirectionAnimator.FacingYParameter))
                throw new InvalidOperationException("原角色 Animator 缺少动停或朝向参数。");
            if (controller.animationClips.Distinct().Count() < 8)
                throw new InvalidOperationException("原角色 Animator 的四方向 Idle / Walk 动画不完整。");
        }

        /// <summary>现有角色已可渲染时无需代理；仅在原图片关闭时创建同姿态截图代理，调用者必须在 finally 中销毁。</summary>
        public static GameObject CreateEditorPreview(PlayerAppearance appearance)
        {
            if (appearance == null || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("角色截图仅用于编辑模式中的正式玩家。");
            var original = appearance.CharacterRenderer;
            if (original == null || original.sprite == null)
                throw new InvalidOperationException("现有正式角色缺少 SpriteRenderer 或图片。");
            if (original.enabled && original.gameObject.activeInHierarchy && !original.forceRenderingOff) return null;

            var preview = new GameObject("[Temporary] Existing Character Capture", typeof(SpriteRenderer));
            preview.hideFlags = HideFlags.HideAndDontSave;
            SceneManager.MoveGameObjectToScene(preview, appearance.gameObject.scene);
            preview.transform.SetParent(original.transform.parent, false);
            preview.transform.localPosition = original.transform.localPosition;
            preview.transform.localRotation = original.transform.localRotation;
            preview.transform.localScale = original.transform.localScale;
            var renderer = preview.GetComponent<SpriteRenderer>();
            renderer.sprite = original.sprite;
            renderer.sharedMaterial = original.sharedMaterial;
            renderer.color = original.color;
            renderer.sortingLayerID = original.sortingLayerID;
            renderer.sortingOrder = original.sortingOrder;
            renderer.flipX = original.flipX;
            renderer.flipY = original.flipY;
            return preview;
        }
    }
}
