# 庭院预览复用已有角色动画

接入前检查发现，正式工程已拥有用户指定的描边角色 `Assets/Art/Characters/Player/walk_outline_3px.png`、`PlayerOutlined.controller` 和 `FourDirectionAnimator`。庭院美术直接复用这套系统，不再导入第二套角色帧动画，也不修改 `PlayerAppearance`。

原四方向图集为 4096×5632，每格 1024×1408，共16帧；上到下为正面、背面、左侧、右侧。现有控制器保持四方向 Idle / Walk、5 fps和原有传送、死亡、重生处理。`PlayerAppearance.CharacterRenderer` 继续接受原视觉显隐，闭眼显示原菱形。具体角色实现以 [CharacterAnimation.md](CharacterAnimation.md) 为准。

`Assets/Editor/CourtyardCharacterInstaller.cs` 的 `Install(scene)` 保留庭院接入工具使用的稳定入口，但现在仅校验已有接线和资源，不写入场景或资产。它确认单个正式玩家、已有角色 SpriteRenderer / Animator / FourDirectionAnimator 引用、16个原始尺寸切片和四方向动画参数。原 Sprite PPU、`_spriteScale`、`_spriteOffset`、根 Transform、碰撞、刚体、速度、控制器与帧率全部保留。

`CreateEditorPreview(appearance)` 在原角色已经可渲染时返回 null，截图直接使用原 Renderer；原图被关闭时才创建相同 Sprite、材质、颜色、Transform和排序的临时代理。代理带 `HideAndDontSave`，调用者在截图结束的 finally 中销毁。该方法不启动动画、不修改原Renderer的enabled，也不留下场景节点。

当前角色原视觉高度沿用此前占位图设置，整帧高约0.25世界单位；本次瓦片接入不擅自调整角色比例。美术截图使用这一真实比例。
